// <copyright file="OfflineAccountGuard.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations;

using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using System.Threading;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.Interfaces;

/// <summary>Makes sure that saved account data is only edited while no game server holds the account in memory.</summary>
/// <param name="login">The login coordinator.</param>
/// <param name="servers">The server registry.</param>
/// <param name="logger">The logger.</param>
/// <remarks>
/// A game server keeps the account of a player in memory and saves it as a whole, so it silently overwrites every
/// edit of the saved data which happened in the meantime. A login reservation keeps the player from logging in during
/// the edit. An offline leveling character is logged off from the login server, that's why the reservation alone
/// doesn't protect it and the game servers are asked as well.
/// </remarks>
public sealed class OfflineAccountGuard(ILoginServer login, IServerProvider servers, ILogger<OfflineAccountGuard> logger)
{
    /// <summary>Determines who currently holds the state of an account.</summary>
    /// <param name="loginName">The exact login name.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The presence, and the identifier of the game server which is known to hold the account.</returns>
    /// <remarks>
    /// The login server can't be asked for a reservation, so it's probed with a short own reservation.
    /// </remarks>
    public async ValueTask<(AccountPresence Presence, int? ServerId)> GetPresenceAsync(string loginName, CancellationToken cancellationToken)
    {
        var (presence, serverId) = await this.GetHolderAsync(loginName, cancellationToken).ConfigureAwait(false);
        if (presence != AccountPresence.Offline)
        {
            return (presence, serverId);
        }

        var reservationId = CreateReservationId();
        try
        {
            return (await login.TryReserveAccountAsync(loginName, reservationId).ConfigureAwait(false) ? AccountPresence.Offline : AccountPresence.Unavailable, null);
        }
        finally
        {
            await login.ReleaseAccountReservationAsync(loginName, reservationId).ConfigureAwait(false);
        }
    }

    /// <summary>Disconnects the account and waits until its game server saved it.</summary>
    /// <param name="loginName">The exact login name.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c>, if a game server held the account.</returns>
    internal async ValueTask<bool> DisconnectAsync(string loginName, CancellationToken cancellationToken)
    {
        const int maximumAttempts = 40;
        for (var attempt = 0; attempt < maximumAttempts; attempt++)
        {
            var (presence, serverId) = await this.GetHolderAsync(loginName, cancellationToken).ConfigureAwait(false);
            if (presence == AccountPresence.Offline)
            {
                return attempt > 0;
            }

            if (presence == AccountPresence.Unavailable)
            {
                throw new AdminOperationException("A game server didn't answer whether it holds the account, so nothing was changed. Check server_overview and retry.", AdminOperationErrorKind.Unavailable);
            }

            if (attempt == 0)
            {
                var server = servers.Servers.OfType<IGameServer>().FirstOrDefault(s => s.Id == serverId)
                    ?? throw new AdminOperationException("The owning game server is unavailable; no player operation was executed.", AdminOperationErrorKind.Unavailable);
                await server.DisconnectAccountAsync(loginName).ConfigureAwait(false);
            }

            await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken).ConfigureAwait(false);
        }

        throw new AdminOperationException("The player could not be disconnected in time. Refresh players_list and retry.");
    }

    /// <summary>Disconnects the account and runs an edit of its saved data before it can log in again.</summary>
    /// <param name="loginName">The exact login name.</param>
    /// <param name="action">The edit. It has to load the data itself.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c>, if a game server held the account.</returns>
    internal async ValueTask<bool> RunDisconnectedAsync(string loginName, Func<ValueTask> action, CancellationToken cancellationToken)
    {
        const int maximumAttempts = 3;
        var wasHeld = false;
        for (var attempt = 1; ; attempt++)
        {
            wasHeld |= await this.DisconnectAsync(loginName, cancellationToken).ConfigureAwait(false);
            var isRunning = false;
            try
            {
                return await this.RunReservedAsync(loginName, RunAsync, cancellationToken).ConfigureAwait(false);
            }
            catch (AdminOperationException) when (!isRunning && attempt < maximumAttempts)
            {
                // The player logged in again between the disconnect and the reservation.
            }

            async ValueTask<bool> RunAsync()
            {
                isRunning = true;
                await action().ConfigureAwait(false);
                return wasHeld;
            }
        }
    }

    /// <summary>Requires that no game server holds the account, without reserving it.</summary>
    /// <param name="loginName">The exact login name.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    internal async ValueTask RequireOfflineAsync(string loginName, CancellationToken cancellationToken)
        => ThrowIfHeld((await this.GetHolderAsync(loginName, cancellationToken).ConfigureAwait(false)).Presence);

    /// <summary>Runs an edit of saved data while the account can't log in.</summary>
    /// <typeparam name="T">The type of the result.</typeparam>
    /// <param name="loginName">The exact login name.</param>
    /// <param name="action">The edit. It has to load the data itself: a session may have saved it just before the reservation.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The result of the edit.</returns>
    internal async ValueTask<T> RunReservedAsync<T>(string loginName, Func<ValueTask<T>> action, CancellationToken cancellationToken)
    {
        var reservationId = CreateReservationId();
        T? result = default;
        Exception? failure = null;
        try
        {
            if (!await login.TryReserveAccountAsync(loginName, reservationId).ConfigureAwait(false))
            {
                ThrowIfHeld(AccountPresence.Unavailable);
            }

            // It has to be checked after the reservation, because starting the offline leveling logs the account off.
            ThrowIfHeld((await this.GetOfflineLevelingPresenceAsync(loginName, cancellationToken).ConfigureAwait(false)).Presence);
            result = await action().ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            failure = exception;
        }

        try
        {
            // Also release after a lost reserve response; ownership checking makes this safe for online accounts.
            await login.ReleaseAccountReservationAsync(loginName, reservationId).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            throw new AdminOperationException(
                "The offline edit or preview finished, but releasing its login reservation could not be confirmed. Check the current state and login coordination before retrying.",
                AdminOperationErrorKind.Uncertain,
                failure is null ? exception : new AggregateException(failure, exception));
        }

        if (failure is not null)
        {
            ExceptionDispatchInfo.Capture(failure).Throw();
        }

        return result!;
    }

    /// <summary>Determines which game server holds the account, without checking for reservations.</summary>
    /// <param name="loginName">The exact login name.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The presence, and the identifier of the game server which holds the account.</returns>
    internal async ValueTask<(AccountPresence Presence, int? ServerId)> GetHolderAsync(string loginName, CancellationToken cancellationToken)
    {
        var snapshot = await login.GetSnapshotAsync().ConfigureAwait(false);
        var entry = snapshot.FirstOrDefault(e => string.Equals(e.Key, loginName, StringComparison.OrdinalIgnoreCase));
        return entry.Key is not null
            ? (AccountPresence.Online, entry.Value)
            : await this.GetOfflineLevelingPresenceAsync(loginName, cancellationToken).ConfigureAwait(false);
    }

    private static int CreateReservationId() => RandomNumberGenerator.GetInt32(byte.MaxValue + 1, int.MaxValue);

    private static void ThrowIfHeld(AccountPresence presence)
    {
        switch (presence)
        {
            case AccountPresence.Offline:
                return;
            case AccountPresence.Online:
                throw new AdminOperationException("The account is online. Use players_disconnect first, or players_ban to ban a live character.");
            case AccountPresence.OfflineLeveling:
                throw new AdminOperationException("A character of the account is offline leveling, so its game server would overwrite the change. Use players_disconnect first.");
            default:
                throw new AdminOperationException("The account is online, reserved, or its login state is unavailable. Disconnect it first; in distributed deployments, log in and out once to initialize a new account's login state.");
        }
    }

    private async ValueTask<(AccountPresence Presence, int? ServerId)> GetOfflineLevelingPresenceAsync(string loginName, CancellationToken cancellationToken)
    {
        var isUnknown = false;
        foreach (var server in servers.Servers.OfType<IGameServer>().Where(s => s.ServerState == ServerState.Started))
        {
            try
            {
                if (server is IGameServerAdministration administration
                    && await administration.IsOfflineLevelingAsync(loginName, cancellationToken).ConfigureAwait(false))
                {
                    return (AccountPresence.OfflineLeveling, server.Id);
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // Fail closed: if a character is offline leveling there, its game server would overwrite the edit.
                logger.LogWarning(exception, "Could not check the offline leveling of an account on game server {ServerId}.", server.Id);
                isUnknown = true;
            }
        }

        return (isUnknown ? AccountPresence.Unavailable : AccountPresence.Offline, null);
    }
}
