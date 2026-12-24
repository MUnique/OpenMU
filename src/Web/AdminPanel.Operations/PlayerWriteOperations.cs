// <copyright file="PlayerWriteOperations.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations;

using System.Text.Json.Nodes;
using System.Threading;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.AdminAuth;

/// <summary>Routes player operations to the game server which owns the live account.</summary>
/// <param name="servers">The server registry.</param>
/// <param name="guard">The guard which knows the game server of an account.</param>
/// <param name="accounts">The account operations.</param>
/// <param name="executor">The authorization and audit service.</param>
public sealed class PlayerWriteOperations(IServerProvider servers, OfflineAccountGuard guard, AccountWriteOperations accounts, AdminOperationExecutor executor)
{
    /// <summary>Disconnects an online account without changing its persisted state.</summary>
    /// <param name="loginName">The exact account login name.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Whether a live account was disconnected.</returns>
    [AdminOperation(AdminRole.Operator, ReadOnly = false)]
    public ValueTask<JsonObject> DisconnectAsync(string loginName, CancellationToken cancellationToken)
        => executor.ExecuteAsync(
            AdminRoles.Operator,
            "players_disconnect",
            new { loginName },
            async _ =>
            {
                var server = await this.ResolveAsync(loginName, cancellationToken).ConfigureAwait(false);
                var disconnected = server is not null && await server.DisconnectAccountAsync(loginName).ConfigureAwait(false);
                return AdminReadResult.From(new { loginName, disconnected });
            },
            cancellationToken);

    /// <summary>Bans the account of a character, and disconnects it if it's online.</summary>
    /// <param name="characterName">The exact character name.</param>
    /// <param name="until">The end of the ban (UTC); null for a permanent ban.</param>
    /// <param name="reason">The mandatory audit reason.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The state and the end of the ban.</returns>
    [AdminOperation(AdminRole.Operator, ReadOnly = false)]
    public ValueTask<JsonObject> BanAsync(string characterName, DateTimeOffset? until, string reason, CancellationToken cancellationToken)
        => executor.ExecuteAsync(
            AdminRoles.Operator,
            "players_ban",
            new { characterName, until, reason },
            actor => accounts.BanAccountAsync(context => context.GetAccountByCharacterNameAsync(characterName, cancellationToken), until, reason, actor.Name, cancellationToken),
            cancellationToken);

    private async ValueTask<IGameServer?> ResolveAsync(string loginName, CancellationToken cancellationToken)
    {
        // The login server doesn't know offline leveling accounts, so the guard also asks the game servers.
        var (presence, serverId) = await guard.GetHolderAsync(loginName, cancellationToken).ConfigureAwait(false);
        if (presence == AccountPresence.Offline)
        {
            return null;
        }

        return servers.Servers.OfType<IGameServer>().SingleOrDefault(s => s.Id == serverId)
            ?? throw new AdminOperationException("The owning game server is unavailable; no player operation was executed.", AdminOperationErrorKind.Unavailable);
    }
}
