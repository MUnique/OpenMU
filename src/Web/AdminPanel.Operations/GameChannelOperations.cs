// <copyright file="GameChannelOperations.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations;

using System.Text.Json.Nodes;
using System.Threading;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.AdminAuth;

/// <summary>Stops, restarts and reloads single game servers, while the other ones continue to run.</summary>
/// <param name="servers">The server registry.</param>
/// <param name="executor">The authorization and audit service.</param>
/// <param name="confirmations">The preview coordinator.</param>
/// <param name="settings">The MCP write policy.</param>
/// <param name="instanceManager">The manager which replaces game servers.</param>
public sealed class GameChannelOperations(IServerProvider servers, AdminOperationExecutor executor, AdminChangeConfirmation confirmations, AdminWriteSettings settings, IGameServerInstanceManager? instanceManager = null)
{
    /// <summary>Reads who would be affected by stopping a game server, and whether it accepts logins.</summary>
    /// <param name="serverId">The identifier of the game server.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The current state.</returns>
    [AdminOperation(AdminRole.Viewer)]
    public async ValueTask<JsonObject> GetStateAsync(int serverId, CancellationToken cancellationToken)
    {
        await executor.RequireAsync(AdminRoles.Viewer, cancellationToken).ConfigureAwait(false);
        var state = await this.ReadStateAsync(serverId, cancellationToken).ConfigureAwait(false);
        return AdminReadResult.From(new { serverId, state = state.State.ToString(), loginsPaused = state.AreLoginsPaused, state.OnlinePlayers, state.OfflineCharacters });
    }

    /// <summary>Previews or pauses new logins, or allows them again. Players who are logged in can continue to play.</summary>
    /// <param name="serverId">The identifier of the game server.</param>
    /// <param name="paused">Whether new logins should be refused.</param>
    /// <param name="apply">Whether to apply a confirmed preview.</param>
    /// <param name="confirmationToken">The preview token.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The preview or applied result.</returns>
    [AdminOperation(AdminRole.Operator, ReadOnly = false)]
    public ValueTask<JsonObject> SetLoginsPausedAsync(int serverId, bool paused, bool apply, string? confirmationToken, CancellationToken cancellationToken)
        => this.RunAsync(
            "channel_pause_logins",
            serverId,
            new { serverId, paused },
            false,
            apply,
            confirmationToken,
            state =>
            {
                RequireStarted(state);
                return new Change(
                    new JsonObject { ["loginsPaused"] = state.AreLoginsPaused },
                    new JsonObject { ["loginsPaused"] = paused },
                    server => server.SetLoginsPausedAsync(state.InstanceId, paused, cancellationToken));
            },
            cancellationToken);

    /// <summary>Previews or stops a game server.</summary>
    /// <param name="serverId">The identifier of the game server.</param>
    /// <param name="disconnectPlayers">Whether everyone may be disconnected. Otherwise, the game server has to be empty.</param>
    /// <param name="apply">Whether to apply a confirmed preview.</param>
    /// <param name="confirmationToken">The preview token.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The preview or applied result.</returns>
    [AdminOperation(AdminRole.Operator, ReadOnly = false)]
    public ValueTask<JsonObject> StopAsync(int serverId, bool disconnectPlayers, bool apply, string? confirmationToken, CancellationToken cancellationToken)
        => this.RunAsync(
            "channel_stop",
            serverId,
            new { serverId, disconnectPlayers },
            disconnectPlayers,
            apply,
            confirmationToken,
            state =>
            {
                RequireStarted(state);
                RequireApproval(state, disconnectPlayers);
                return new Change(
                    new JsonObject { ["state"] = nameof(ServerState.Started) },
                    new JsonObject { ["state"] = nameof(ServerState.Stopped) },
                    server => server.CloseAsync(state.InstanceId, disconnectPlayers, false, cancellationToken));
            },
            cancellationToken);

    /// <summary>Previews or restarts a game server with the configuration which it has already loaded.</summary>
    /// <param name="serverId">The identifier of the game server.</param>
    /// <param name="disconnectPlayers">Whether everyone may be disconnected. Otherwise, the game server has to be empty.</param>
    /// <param name="apply">Whether to apply a confirmed preview.</param>
    /// <param name="confirmationToken">The preview token.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The preview or applied result.</returns>
    [AdminOperation(AdminRole.Operator, ReadOnly = false)]
    public ValueTask<JsonObject> RestartAsync(int serverId, bool disconnectPlayers, bool apply, string? confirmationToken, CancellationToken cancellationToken)
        => this.RunAsync(
            "channel_restart",
            serverId,
            new { serverId, disconnectPlayers },
            disconnectPlayers,
            apply,
            confirmationToken,
            state =>
            {
                RequireStarted(state);
                RequireApproval(state, disconnectPlayers);
                return new Change(
                    new JsonObject { ["state"] = nameof(ServerState.Started) },
                    new JsonObject { ["state"] = $"{nameof(ServerState.Stopped)}, {nameof(ServerState.Started)}" },
                    server => server.CloseAsync(state.InstanceId, disconnectPlayers, true, cancellationToken));
            },
            cancellationToken);

    /// <summary>Previews or replaces a game server by a new one which uses the saved configuration.</summary>
    /// <param name="serverId">The identifier of the game server.</param>
    /// <param name="disconnectPlayers">Whether everyone may be disconnected. Otherwise, the game server has to be empty.</param>
    /// <param name="apply">Whether to apply a confirmed preview.</param>
    /// <param name="confirmationToken">The preview token.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The preview or applied result.</returns>
    [AdminOperation(AdminRole.Operator, ReadOnly = false)]
    public ValueTask<JsonObject> ReloadConfigurationAsync(int serverId, bool disconnectPlayers, bool apply, string? confirmationToken, CancellationToken cancellationToken)
        => this.RunAsync(
            "channel_reload_configuration",
            serverId,
            new { serverId, disconnectPlayers },
            disconnectPlayers,
            apply,
            confirmationToken,
            state =>
            {
                RequireApproval(state, disconnectPlayers);
                if (instanceManager is null)
                {
                    throw new AdminOperationException("This installation can't replace single game servers.", AdminOperationErrorKind.Unavailable);
                }

                return new Change(
                    new JsonObject { ["configuration"] = "loaded" },
                    new JsonObject { ["configuration"] = "saved" },
                    _ => instanceManager.ReloadGameServerAsync((byte)serverId, state.InstanceId, disconnectPlayers, cancellationToken));
            },
            cancellationToken);

    /// <summary>Previews or applies the saved drop rules to a running game server, without disconnecting anyone.</summary>
    /// <param name="serverId">The identifier of the game server.</param>
    /// <param name="apply">Whether to apply a confirmed preview.</param>
    /// <param name="confirmationToken">The preview token.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The preview or applied result.</returns>
    [AdminOperation(AdminRole.Operator, ReadOnly = false)]
    public ValueTask<JsonObject> ReloadDropRulesAsync(int serverId, bool apply, string? confirmationToken, CancellationToken cancellationToken)
        => this.RunAsync(
            "channel_reload_drops",
            serverId,
            new { serverId },
            false,
            apply,
            confirmationToken,
            state =>
            {
                RequireStarted(state);
                return new Change(
                    new JsonObject { ["dropRules"] = "loaded" },
                    new JsonObject { ["dropRules"] = "saved" },
                    server => server.ReloadDropRulesAsync(state.InstanceId, cancellationToken));
            },
            cancellationToken);

    private static void RequireStarted(GameServerLifecycleState state)
    {
        if (state.State != ServerState.Started)
        {
            throw new AdminOperationException("The game server is not running.");
        }
    }

    private static void RequireApproval(GameServerLifecycleState state, bool disconnectPlayers)
    {
        if (!disconnectPlayers && !state.IsEmpty)
        {
            throw new AdminOperationException($"The game server is not empty: {state.OnlinePlayers} players are online and {state.OfflineCharacters} characters are leveling offline. Pause the logins and wait until it's empty, or approve to disconnect everyone.");
        }
    }

    private async ValueTask<JsonObject> RunAsync(string operation, int serverId, object arguments, bool disconnectPlayers, bool apply, string? token, Func<GameServerLifecycleState, Change> prepare, CancellationToken cancellationToken)
    {
        var actor = await AdminChangeExecution.RequireAsync(executor, settings, AdminRoles.Operator, cancellationToken).ConfigureAwait(false);
        using var gate = apply ? await confirmations.Gate.LockAsync(cancellationToken).ConfigureAwait(false) : null;
        var server = this.Resolve(serverId);
        var state = await this.ReadStateAsync(serverId, cancellationToken).ConfigureAwait(false);
        var change = prepare(state);
        change.Before["server"] = server.Description;
        change.After["server"] = server.Description;

        // The instance is part of the confirmed change, so that a preview for a replaced server is refused.
        var values = new JsonObject { ["instanceId"] = state.InstanceId.ToString(), ["before"] = change.Before, ["after"] = change.After };
        var result = await AdminChangeExecution.RunAsync(executor, confirmations, actor, AdminRoles.Operator, operation, arguments, values, apply, token, ApplyAsync, cancellationToken).ConfigureAwait(false);
        if (!apply)
        {
            result["restartRequired"] = false;
            result["restartGuidance"] = null;
            if (disconnectPlayers)
            {
                // Players come and go, so the numbers are shown, but they aren't part of the confirmed change.
                AddCounts(result["change"]!["before"]!, state.OnlinePlayers, state.OfflineCharacters);
                AddCounts(result["change"]!["after"]!, 0, 0);
            }
        }

        return result;

        static void AddCounts(JsonNode values, int onlinePlayers, int offlineCharacters)
        {
            values["onlinePlayers"] = onlinePlayers;
            values["offlineCharacters"] = offlineCharacters;
        }

        async ValueTask ApplyAsync()
        {
            GameServerAdminResult applied;
            try
            {
                applied = await change.ApplyAsync((IGameServerLifecycle)server).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                throw new AdminOperationException("The outcome is unknown. Check the state of the game server before retrying.", AdminOperationErrorKind.Uncertain, exception);
            }

            if (!applied.Succeeded)
            {
                throw new AdminOperationException(applied.Error ?? "The game server refused the change.");
            }
        }
    }

    private async ValueTask<GameServerLifecycleState> ReadStateAsync(int serverId, CancellationToken cancellationToken)
    {
        var server = (IGameServerLifecycle)this.Resolve(serverId);
        try
        {
            return await server.GetLifecycleStateAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            throw new AdminOperationException("The game server doesn't respond.", AdminOperationErrorKind.Unavailable, exception);
        }
    }

    private IManageableServer Resolve(int serverId)
        => servers.Servers.SingleOrDefault(s => s.Type == ServerType.GameServer && s.Id == serverId) is { } server and IGameServerLifecycle
            ? server
            : throw new AdminOperationException("Game server not found. Use server_overview to select its identifier.", AdminOperationErrorKind.InvalidInput);

    private sealed record Change(JsonObject Before, JsonObject After, Func<IGameServerLifecycle, ValueTask<GameServerAdminResult>> ApplyAsync);
}
