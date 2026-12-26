// <copyright file="OfflineCharacterEditor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Characters;

using System.Text.Json.Nodes;
using System.Threading;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.AdminAuth;

/// <summary>Previews, confirms and saves changes of offline characters under an exclusive login-server reservation.</summary>
/// <param name="persistence">The persistence provider.</param>
/// <param name="configurations">The configuration source.</param>
/// <param name="guard">The guard which reserves the offline account.</param>
/// <param name="executor">The audit executor.</param>
/// <param name="confirmations">The preview coordinator.</param>
/// <param name="settings">The write policy.</param>
public sealed class OfflineCharacterEditor(IPersistenceContextProvider persistence, IDataSource<GameConfiguration> configurations, OfflineAccountGuard guard, AdminOperationExecutor executor, AdminChangeConfirmation confirmations, AdminWriteSettings settings)
{
    /// <summary>Runs a change of an offline character.</summary>
    /// <param name="operation">The invariant operation name.</param>
    /// <param name="characterName">The exact character name.</param>
    /// <param name="arguments">The arguments of the operation, to which the confirmation is bound.</param>
    /// <param name="prepare">Validates the change and describes it. It must not change the loaded data.</param>
    /// <param name="apply">Whether to apply the confirmed preview.</param>
    /// <param name="token">The preview token.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The preview or applied result.</returns>
    internal async ValueTask<JsonObject> RunAsync(string operation, string characterName, object arguments, Func<CharacterEdit, CancellationToken, ValueTask<CharacterChange>> prepare, bool apply, string? token, CancellationToken cancellationToken)
    {
        var actor = await AdminChangeExecution.RequireAsync(executor, settings, AdminRoles.Operator, cancellationToken).ConfigureAwait(false);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(1));
        cancellationToken = timeout.Token;
        using var gate = apply ? await confirmations.Gate.LockAsync(cancellationToken).ConfigureAwait(false) : null;
        using var read = new ConfigurationReadScope();
        await read.LoadAsync(persistence, configurations, cancellationToken).ConfigureAwait(false);
        var config = read.Configuration;
        using var context = persistence.CreateNewPlayerContext(config);
        var account = await context.GetAccountByCharacterNameAsync(characterName, cancellationToken).ConfigureAwait(false)
            ?? throw new AdminOperationException("Character not found.", AdminOperationErrorKind.InvalidInput);
        if (IsPrivileged(account))
        {
            await executor.RequireAsync(AdminRoles.Administrator, cancellationToken).ConfigureAwait(false);
        }

        return await guard.RunReservedAsync(account.LoginName, EditAsync, cancellationToken).ConfigureAwait(false);

        async ValueTask<JsonObject> EditAsync()
        {
            // Reload only after the login reservation: an online session may have saved just before it was acquired.
            using var edit = persistence.CreateNewPlayerContext(config);
            account = await edit.GetAccountByCharacterNameAsync(characterName, cancellationToken).ConfigureAwait(false)
                ?? throw new AdminOperationException("Character no longer exists.");
            var character = account.Characters.Single(c => c.Name == characterName);
            if (IsPrivileged(account) || character.CharacterStatus == CharacterStatus.GameMaster)
            {
                await executor.RequireAsync(AdminRoles.Administrator, cancellationToken).ConfigureAwait(false);
            }

            var change = await prepare(new CharacterEdit(edit, config, account, character), cancellationToken).ConfigureAwait(false);
            foreach (var values in new[] { change.Before, change.After })
            {
                values["id"] = character.Id.ToString();
                values["accountState"] = account.State.ToString();
                values["characterStatus"] = character.CharacterStatus.ToString();
            }

            return await AdminChangeExecution.RunAsync(
                executor,
                confirmations,
                actor,
                AdminRoles.Operator,
                operation,
                arguments,
                new JsonObject { ["before"] = change.Before, ["after"] = change.After },
                apply,
                token,
                async () =>
                {
                    await change.ApplyAsync().ConfigureAwait(false);
                    await AdminChangeExecution.SaveAsync(edit, cancellationToken).ConfigureAwait(false);
                },
                cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Applies a change of an offline character which is already authorized, confirmed and audited by the caller.</summary>
    /// <param name="configuration">The game configuration.</param>
    /// <param name="loginName">The exact login name.</param>
    /// <param name="characterId">The identifier of the character.</param>
    /// <param name="prepare">Validates the change. It must not change the loaded data.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    internal async ValueTask ApplyAsync(GameConfiguration configuration, string loginName, Guid characterId, Func<CharacterEdit, ValueTask<CharacterChange>> prepare, CancellationToken cancellationToken)
        => await guard.RunReservedAsync(
            loginName,
            async () =>
            {
                using var context = persistence.CreateNewPlayerContext(configuration);
                var account = await context.GetAccountByLoginNameAsync(loginName, cancellationToken).ConfigureAwait(false);
                if (account?.Characters.FirstOrDefault(c => c.Id == characterId) is not { } character)
                {
                    throw new AdminOperationException("Character no longer exists.");
                }

                var change = await prepare(new CharacterEdit(context, configuration, account, character)).ConfigureAwait(false);
                await change.ApplyAsync().ConfigureAwait(false);
                await AdminChangeExecution.SaveAsync(context, cancellationToken).ConfigureAwait(false);
                return true;
            },
            cancellationToken).ConfigureAwait(false);

    private static bool IsPrivileged(Account account)
        => account.State is not (AccountState.Normal or AccountState.Banned or AccountState.TemporarilyBanned);
}
