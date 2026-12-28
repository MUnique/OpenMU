// <copyright file="AccountWriteOperations.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations;

using System.ComponentModel.DataAnnotations;
using System.Text.Json.Nodes;
using System.Threading;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Web.AdminPanel.API;

/// <summary>Creates accounts and changes offline accounts without exposing credentials.</summary>
/// <param name="persistence">The persistence provider.</param>
/// <param name="configurations">The shared configuration source.</param>
/// <param name="guard">The guard against edits of accounts which are held by a game server.</param>
/// <param name="executor">The authorization and audit service.</param>
public sealed class AccountWriteOperations(IPersistenceContextProvider persistence, IDataSource<GameConfiguration> configurations, OfflineAccountGuard guard, AdminOperationExecutor executor)
{
    /// <summary>Creates a normal account using the public registration API's validation.</summary>
    /// <param name="loginName">The new login name.</param>
    /// <param name="password">The initial password; never recorded in the audit trail.</param>
    /// <param name="email">The optional email address.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Whether the account was created or already exists.</returns>
    [AdminOperation(AdminRole.Operator, ReadOnly = false)]
    public ValueTask<JsonObject> CreateAsync(string loginName, string password, string? email, CancellationToken cancellationToken)
        => executor.ExecuteAsync(
            AdminRoles.Operator,
            "accounts_create",
            new { loginName, email },
            _ => this.CreateAccountAsync(loginName, password, email, cancellationToken),
            cancellationToken);

    /// <summary>Changes an offline account's state with a mandatory audit reason.</summary>
    /// <param name="loginName">The exact login name.</param>
    /// <param name="state">The requested state.</param>
    /// <param name="reason">The audit reason.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The new state.</returns>
    [AdminOperation(AdminRole.Operator, ReadOnly = false)]
    public ValueTask<JsonObject> SetStateAsync(string loginName, AccountState state, string reason, CancellationToken cancellationToken)
        => executor.ExecuteAsync(
            AdminRoles.Operator,
            "accounts_set_state",
            new { loginName, state = state.ToString(), reason },
            async actor =>
            {
                ValidateReason(reason);
                if (!Enum.IsDefined(state))
                {
                    throw new AdminOperationException("Unknown account state.", AdminOperationErrorKind.InvalidInput);
                }

                using var context = persistence.CreateNewPlayerContext(await configurations.GetOwnerAsync(cancellationToken: cancellationToken).ConfigureAwait(false));
                var account = await context.GetAccountByLoginNameAsync(loginName, cancellationToken).ConfigureAwait(false)
                    ?? throw new AdminOperationException("Account not found.", AdminOperationErrorKind.InvalidInput);
                await guard.RequireOfflineAsync(account.LoginName, cancellationToken).ConfigureAwait(false);
                if (IsPrivileged(account.State) || IsPrivileged(state))
                {
                    await executor.RequireAsync(AdminRoles.Administrator, cancellationToken).ConfigureAwait(false);
                }

                AccountBan.Set(account, state, null, reason, actor.Name);
                await SaveAsync(context, cancellationToken).ConfigureAwait(false);
                return AdminReadResult.From(new { loginName = account.LoginName, state = state.ToString() });
            },
            cancellationToken);

    /// <summary>Bans an account, permanently or until a point in time. A player who is online gets disconnected first.</summary>
    /// <param name="loginName">The exact login name.</param>
    /// <param name="until">The end of the ban (UTC); null for a permanent ban.</param>
    /// <param name="reason">The reason, which is shown on the account and in the audit history.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The state and the end of the ban.</returns>
    [AdminOperation(AdminRole.Operator, ReadOnly = false)]
    public ValueTask<JsonObject> BanAsync(string loginName, DateTimeOffset? until, string reason, CancellationToken cancellationToken)
        => executor.ExecuteAsync(
            AdminRoles.Operator,
            "accounts_ban",
            new { loginName, until, reason },
            actor => this.BanAccountAsync(context => context.GetAccountByLoginNameAsync(loginName, cancellationToken), until, reason, actor.Name, cancellationToken),
            cancellationToken);

    /// <summary>Lifts the ban of an account and removes its end time and reason.</summary>
    /// <param name="loginName">The exact login name.</param>
    /// <param name="reason">The audit reason.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The new state.</returns>
    [AdminOperation(AdminRole.Operator, ReadOnly = false)]
    public ValueTask<JsonObject> UnbanAsync(string loginName, string reason, CancellationToken cancellationToken)
        => executor.ExecuteAsync(
            AdminRoles.Operator,
            "accounts_unban",
            new { loginName, reason },
            async _ =>
            {
                ValidateReason(reason);
                using var context = persistence.CreateNewPlayerContext(await configurations.GetOwnerAsync(cancellationToken: cancellationToken).ConfigureAwait(false));
                var account = await context.GetAccountByLoginNameAsync(loginName, cancellationToken).ConfigureAwait(false)
                    ?? throw new AdminOperationException("Account not found.", AdminOperationErrorKind.InvalidInput);
                if (!AccountBan.IsBan(account.State))
                {
                    throw new AdminOperationException("The account isn't banned.");
                }

                await guard.RequireOfflineAsync(account.LoginName, cancellationToken).ConfigureAwait(false);
                AccountBan.Set(account, AccountState.Normal, null, null, null);
                await SaveAsync(context, cancellationToken).ConfigureAwait(false);
                return AdminReadResult.From(new { loginName = account.LoginName, state = account.State.ToString() });
            },
            cancellationToken);

    /// <summary>Resets an offline account's password without returning or auditing the secret.</summary>
    /// <param name="loginName">The exact login name.</param>
    /// <param name="password">The new password.</param>
    /// <param name="reason">The audit reason.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A success status with no credentials.</returns>
    [AdminOperation(AdminRole.Operator, ReadOnly = false)]
    public ValueTask<JsonObject> ResetPasswordAsync(string loginName, string password, string reason, CancellationToken cancellationToken)
        => executor.ExecuteAsync(
            AdminRoles.Operator,
            "accounts_reset_password",
            new { loginName, reason },
            async _ =>
            {
                ValidateReason(reason);
                if (password.Length is < 3 or > 20 || password.Any(c => c is < ' ' or > '~'))
                {
                    throw new AdminOperationException($"The {nameof(password)} must contain 3-20 printable ASCII characters.", AdminOperationErrorKind.InvalidInput);
                }

                using var context = persistence.CreateNewPlayerContext(await configurations.GetOwnerAsync(cancellationToken: cancellationToken).ConfigureAwait(false));
                var account = await context.GetAccountByLoginNameAsync(loginName, cancellationToken).ConfigureAwait(false)
                    ?? throw new AdminOperationException("Account not found.", AdminOperationErrorKind.InvalidInput);
                await guard.RequireOfflineAsync(account.LoginName, cancellationToken).ConfigureAwait(false);
                if (IsPrivileged(account.State))
                {
                    await executor.RequireAsync(AdminRoles.Administrator, cancellationToken).ConfigureAwait(false);
                }

                account.PasswordHash = BCrypt.Net.BCrypt.HashPassword(password);
                await SaveAsync(context, cancellationToken).ConfigureAwait(false);
                return AdminReadResult.From(new { loginName = account.LoginName, status = "password_reset" });
            },
            cancellationToken);

    /// <summary>Deletes an offline account with all its characters and items.</summary>
    /// <param name="loginName">The exact login name.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The deleted login name and the number of deleted characters.</returns>
    /// <remarks>
    /// Like the deletion of a character in the game, it refuses characters which are members of a guild,
    /// so that no guild loses its master or members without the guild server knowing it.
    /// </remarks>
    [AdminOperation(AdminRole.Operator, ReadOnly = false)]
    [NotExposedToAgents("The deletion can't be undone, so it's kept to a person in the admin panel.")]
    public ValueTask<JsonObject> DeleteAsync(string loginName, CancellationToken cancellationToken)
        => executor.ExecuteAsync(
            AdminRoles.Operator,
            "accounts_delete",
            new { loginName },
            async _ =>
            {
                string savedName;
                using (var context = persistence.CreateNewPlayerContext(await configurations.GetOwnerAsync(cancellationToken: cancellationToken).ConfigureAwait(false)))
                {
                    savedName = (await context.GetAccountByLoginNameAsync(loginName, cancellationToken).ConfigureAwait(false))?.LoginName
                        ?? throw new AdminOperationException("Account not found.", AdminOperationErrorKind.InvalidInput);
                }

                return await guard.RunReservedAsync(savedName, () => this.DeleteReservedAsync(savedName, cancellationToken), cancellationToken).ConfigureAwait(false);
            },
            cancellationToken);

    /// <summary>Validates that an operational audit reason is bounded and nonempty.</summary>
    /// <param name="reason">The reason.</param>
    internal static void ValidateReason(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Length > 1000)
        {
            throw new AdminOperationException($"An audit {nameof(reason)} of 1-1000 characters is required.", AdminOperationErrorKind.InvalidInput);
        }
    }

    /// <summary>Determines whether only administrators may change accounts of the state, or set it.</summary>
    /// <param name="state">The state.</param>
    /// <returns><c>true</c>, if the state is privileged.</returns>
    internal static bool IsPrivileged(AccountState state) => state is not (AccountState.Normal or AccountState.Banned or AccountState.TemporarilyBanned);

    /// <summary>Bans an account within an already audited operation.</summary>
    /// <param name="loadAccount">The function which loads the account.</param>
    /// <param name="until">The end of the ban; null for a permanent ban.</param>
    /// <param name="reason">The reason.</param>
    /// <param name="issuer">The name of who bans the account.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The state and the end of the ban.</returns>
    /// <remarks>
    /// The ban is always written to the saved data, after the game server let go of the account. So it works the same way for
    /// online, offline leveling and offline accounts, and the reason and the end can't get lost on the way to a game server.
    /// </remarks>
    internal async ValueTask<JsonObject> BanAccountAsync(Func<IPlayerContext, ValueTask<Account?>> loadAccount, DateTimeOffset? until, string reason, string issuer, CancellationToken cancellationToken)
    {
        ValidateReason(reason);
        var untilUtc = until?.UtcDateTime;
        if (untilUtc <= DateTime.UtcNow)
        {
            throw new AdminOperationException("The end of the ban must be in the future.", AdminOperationErrorKind.InvalidInput);
        }

        var config = await configurations.GetOwnerAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        string loginName;
        using (var context = persistence.CreateNewPlayerContext(config))
        {
            var account = await loadAccount(context).ConfigureAwait(false)
                ?? throw new AdminOperationException("Account not found.", AdminOperationErrorKind.InvalidInput);
            if (IsPrivileged(account.State))
            {
                await executor.RequireAsync(AdminRoles.Administrator, cancellationToken).ConfigureAwait(false);
            }

            loginName = account.LoginName;
        }

        var state = untilUtc is null ? AccountState.Banned : AccountState.TemporarilyBanned;
        var wasOnline = await guard.RunDisconnectedAsync(loginName, SaveBanAsync, cancellationToken).ConfigureAwait(false);
        try
        {
            // A login which was checked before the ban but registered after it can play until it's disconnected.
            // It loaded the account after the ban was saved, so it can't overwrite it.
            wasOnline |= await guard.DisconnectAsync(loginName, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            throw new AdminOperationException("The ban was saved, but it couldn't be checked if the player logged in at the same moment. Check players_list and disconnect the player if necessary.", AdminOperationErrorKind.Uncertain, exception);
        }

        return AdminReadResult.From(new { loginName, state = state.ToString(), banUntil = untilUtc, reason, wasOnline });

        async ValueTask SaveBanAsync()
        {
            // Load it again, because the game server saved the progress of the player in the meantime.
            using var edit = persistence.CreateNewPlayerContext(config);
            var banned = await edit.GetAccountByLoginNameAsync(loginName, cancellationToken).ConfigureAwait(false)
                ?? throw new AdminOperationException("The account no longer exists.");
            AccountBan.Set(banned, state, untilUtc, reason, issuer);
            await SaveAsync(edit, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Creates a normal account, without checking the caller.</summary>
    /// <param name="loginName">The new login name.</param>
    /// <param name="password">The initial password.</param>
    /// <param name="email">The optional email address.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Whether the account was created or already exists.</returns>
    /// <remarks>
    /// The callers run it through the <see cref="AdminOperationExecutor"/> with their own role and operation name,
    /// e.g. the registration of a website.
    /// </remarks>
    internal async ValueTask<JsonObject> CreateAccountAsync(string loginName, string password, string? email, CancellationToken cancellationToken)
    {
        var registration = new AccountRegistration { LoginName = loginName, Password = password, EMail = email };
        var validation = new List<ValidationResult>();
        if (!await Validator.TryValidateObjectAsync(registration, new ValidationContext(registration), validation, true, cancellationToken).ConfigureAwait(false))
        {
            throw new AdminOperationException($"Use a printable ASCII login of 3-10 characters, a printable ASCII {nameof(password)} of 3-20 characters and a valid optional email address.", AdminOperationErrorKind.InvalidInput);
        }

        var config = await configurations.GetOwnerAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        using var context = persistence.CreateNewPlayerContext(config);
        if (await context.GetAccountByLoginNameAsync(loginName, cancellationToken).ConfigureAwait(false) is not null)
        {
            return AdminReadResult.From(new { status = "already_exists", loginName });
        }

        var account = context.CreateNew<Account>();
        account.LoginName = loginName;
        account.EMail = email ?? string.Empty;
        account.PasswordHash = BCrypt.Net.BCrypt.HashPassword(password);
        account.State = AccountState.Normal;
        account.RegistrationDate = DateTime.UtcNow;
        try
        {
            await SaveAsync(context, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            using var check = persistence.CreateNewPlayerContext(config);
            if (await check.GetAccountByLoginNameAsync(loginName, cancellationToken).ConfigureAwait(false) is not null)
            {
                return AdminReadResult.From(new { status = "already_exists", loginName });
            }

            throw;
        }

        return AdminReadResult.From(new { status = "created", loginName });
    }

    private static async ValueTask SaveAsync(IContext context, CancellationToken cancellationToken)
    {
        if (!await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false))
        {
            throw new AdminOperationException("The account change could not be saved.");
        }
    }

    private async ValueTask<JsonObject> DeleteReservedAsync(string loginName, CancellationToken cancellationToken)
    {
        using var context = persistence.CreateNewPlayerContext(await configurations.GetOwnerAsync(cancellationToken: cancellationToken).ConfigureAwait(false));
        var account = await context.GetAccountByLoginNameAsync(loginName, cancellationToken).ConfigureAwait(false)
            ?? throw new AdminOperationException("Account not found.", AdminOperationErrorKind.InvalidInput);
        if (IsPrivileged(account.State))
        {
            await executor.RequireAsync(AdminRoles.Administrator, cancellationToken).ConfigureAwait(false);
        }

        var guildMembers = new List<string>();
        using (var guildContext = persistence.CreateNewGuildContext())
        {
            foreach (var character in account.Characters)
            {
                if (await guildContext.GetGuildMembershipAsync(character.Name).ConfigureAwait(false) is not null)
                {
                    guildMembers.Add(character.Name);
                }
            }
        }

        if (guildMembers.Count > 0)
        {
            throw new AdminOperationException(
                $"The account can't be deleted while its characters are guild members: {string.Join(", ", guildMembers)}. Remove them from their guilds first.",
                AdminOperationErrorKind.InvalidInput);
        }

        // The bodies of the letters are no part of the loaded account, but their foreign key would prevent the deletion of the headers.
        foreach (var letter in account.Characters.SelectMany(character => character.Letters).ToList())
        {
            if (await context.GetLetterBodyByHeaderIdAsync(letter.Id, cancellationToken).ConfigureAwait(false) is { } letterBody)
            {
                await context.DeleteAsync(letterBody).ConfigureAwait(false);
            }
        }

        // The same goes for the inboxes, whose items would be left behind without an owner.
        foreach (var character in account.Characters)
        {
            foreach (var entry in await context.GetUnclaimedInboxEntriesAsync(character.Id, cancellationToken).ConfigureAwait(false))
            {
                await context.DeleteAsync(entry).ConfigureAwait(false);
            }
        }

        var characterCount = account.Characters.Count;
        await context.DeleteAsync(account).ConfigureAwait(false);
        await SaveAsync(context, cancellationToken).ConfigureAwait(false);
        return AdminReadResult.From(new { loginName = account.LoginName, status = "deleted", deletedCharacters = characterCount });
    }
}
