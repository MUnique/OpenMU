// <copyright file="AccountEditOperations.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations;

using System.Threading;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.AdminAuth;

/// <summary>Protects the graphical account editor against sessions of the game which save the same account.</summary>
/// <param name="persistence">The persistence provider.</param>
/// <param name="configurations">The configuration source.</param>
/// <param name="guard">The guard which reserves the offline account.</param>
/// <param name="executor">The authorization and audit service.</param>
public sealed class AccountEditOperations(IPersistenceContextProvider persistence, IDataSource<GameConfiguration> configurations, OfflineAccountGuard guard, AdminOperationExecutor executor)
{
    /// <summary>Reads who holds the account and the version of its saved data. Call it before loading the edited data.</summary>
    /// <param name="accountId">The account identifier.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The state of the account.</returns>
    [AdminOperation(AdminRole.Operator)]
    [NotExposedToAgents("Supports the graphical editor; agents use accounts_get and characters_update.")]
    public async ValueTask<AccountEditState> GetStateAsync(Guid accountId, CancellationToken cancellationToken)
    {
        await executor.RequireAsync(AdminRoles.Operator, cancellationToken).ConfigureAwait(false);
        using var context = persistence.CreateNewPlayerContext(await configurations.GetOwnerAsync(cancellationToken: cancellationToken).ConfigureAwait(false));
        var account = await LoadAsync(context, accountId, cancellationToken).ConfigureAwait(false);
        var version = await AccountFingerprint.CreateAsync(account, cancellationToken).ConfigureAwait(false);
        var (presence, serverId) = await guard.GetPresenceAsync(account.LoginName, cancellationToken).ConfigureAwait(false);
        return new(account.LoginName, presence, serverId, version);
    }

    /// <summary>Saves the pending changes of an editor while the account can't log in.</summary>
    /// <param name="account">The edited account.</param>
    /// <param name="editContext">The context of the editor, which contains only changes of this account.</param>
    /// <param name="version">The version which was read before the edited data was loaded.</param>
    /// <param name="editedObject">A description of the edited object for the audit history.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The status, and the version for the next save.</returns>
    [AdminOperation(AdminRole.Operator, ReadOnly = false)]
    [NotExposedToAgents("Saves the unit of work of the graphical editor; agents use characters_update and characters_add_item.")]
    public ValueTask<(AccountSaveStatus Status, string Version)> SaveAsync(Account account, IContext editContext, string version, string editedObject, CancellationToken cancellationToken)
        => executor.ExecuteAsync(
            AdminRoles.Operator,
            "accounts_edit",
            new { accountId = account.GetId(), account.LoginName, editedObject },
            async _ =>
            {
                using var context = persistence.CreateNewPlayerContext(await configurations.GetOwnerAsync(cancellationToken: cancellationToken).ConfigureAwait(false));
                var savedName = (await context.GetAccountLoginStateAsync(account.GetId(), cancellationToken).ConfigureAwait(false))?.LoginName
                    ?? throw new AdminOperationException("The account no longer exists.");
                return await guard.RunReservedAsync(savedName, () => this.SaveReservedAsync(account, editContext, version, cancellationToken), cancellationToken).ConfigureAwait(false);
            },
            cancellationToken,
            result => result.Status != AccountSaveStatus.ChangedMeanwhile);

    private static bool IsPrivileged(Account account)
        => AccountWriteOperations.IsPrivileged(account.State) || account.Characters.Any(c => c.CharacterStatus == CharacterStatus.GameMaster);

    private static async ValueTask<Account> LoadAsync(IPlayerContext context, Guid accountId, CancellationToken cancellationToken)
        => await context.GetByIdAsync<Account>(accountId, cancellationToken).ConfigureAwait(false)
            ?? throw new AdminOperationException("The account no longer exists.");

    private async ValueTask<(AccountSaveStatus Status, string Version)> SaveReservedAsync(Account account, IContext editContext, string version, CancellationToken cancellationToken)
    {
        // A session which ended since the editor was opened has saved newer data than the editor knows.
        var (current, isShared, wasPrivileged) = await this.ReadVersionAsync(account, cancellationToken).ConfigureAwait(false);
        if (wasPrivileged || IsPrivileged(account))
        {
            await executor.RequireAsync(AdminRoles.Administrator, cancellationToken).ConfigureAwait(false);
        }

        if (!isShared && current != version)
        {
            return (AccountSaveStatus.ChangedMeanwhile, version);
        }

        if (!isShared && !editContext.HasChanges)
        {
            return (AccountSaveStatus.NoChanges, version);
        }

        await AdminChangeExecution.SaveAsync(editContext, cancellationToken).ConfigureAwait(false);
        return (AccountSaveStatus.Saved, (await this.ReadVersionAsync(account, cancellationToken).ConfigureAwait(false)).Version);
    }

    private async ValueTask<(string Version, bool IsShared, bool IsPrivileged)> ReadVersionAsync(Account account, CancellationToken cancellationToken)
    {
        using var context = persistence.CreateNewPlayerContext(await configurations.GetOwnerAsync(cancellationToken: cancellationToken).ConfigureAwait(false));
        var saved = await LoadAsync(context, account.GetId(), cancellationToken).ConfigureAwait(false);

        // The in-memory persistence of the demo mode has no separate saved state which could be compared.
        return (await AccountFingerprint.CreateAsync(saved, cancellationToken).ConfigureAwait(false), ReferenceEquals(saved, account), IsPrivileged(saved));
    }
}
