// <copyright file="AgentConnectionService.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Mcp.OAuth;

using System.Text.Json;
using System.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.Web.AdminPanel.Auth;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

/// <summary>
/// Lists and revokes the connections of hosted agents, which are the authorizations of the OAuth server.
/// </summary>
public sealed class AgentConnectionService : IAgentConnectionService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TimeProvider _time;
    private readonly ILogger<AgentConnectionService> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="AgentConnectionService"/> class.
    /// </summary>
    /// <param name="scopeFactory">The scope factory, which provides the scoped OpenIddict managers.</param>
    /// <param name="time">The time provider.</param>
    /// <param name="logger">The logger.</param>
    public AgentConnectionService(IServiceScopeFactory scopeFactory, TimeProvider time, ILogger<AgentConnectionService> logger)
    {
        this._scopeFactory = scopeFactory;
        this._time = time;
        this._logger = logger;
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<AgentConnection>> GetConnectionsAsync(Guid? userId, CancellationToken cancellationToken = default)
    {
        await using var scope = this._scopeFactory.CreateAsyncScope();
        var authorizations = scope.ServiceProvider.GetRequiredService<IOpenIddictAuthorizationManager>();
        var applications = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        var source = userId is { } id
            ? authorizations.FindBySubjectAsync(id.ToString(), cancellationToken)
            : authorizations.ListAsync(count: null, offset: null, cancellationToken);
        var now = this._time.GetUtcNow();
        var all = new List<object>();
        await foreach (var authorization in source.ConfigureAwait(false))
        {
            all.Add(authorization);
        }

        var result = new List<AgentConnection>();
        foreach (var authorization in all)
        {
            if (await authorizations.GetStatusAsync(authorization, cancellationToken).ConfigureAwait(false) != Statuses.Valid
                || await authorizations.GetTypeAsync(authorization, cancellationToken).ConfigureAwait(false) != AuthorizationTypes.Permanent)
            {
                continue;
            }

            var properties = await authorizations.GetPropertiesAsync(authorization, cancellationToken).ConfigureAwait(false);
            var expiresAt = GetProperty<DateTimeOffset?>(properties, AdminOAuthDefaults.ExpiresAtProperty);
            if (expiresAt <= now
                || !Guid.TryParse(await authorizations.GetSubjectAsync(authorization, cancellationToken).ConfigureAwait(false), out var subject))
            {
                continue;
            }

            var clientId = string.Empty;
            if (await authorizations.GetApplicationIdAsync(authorization, cancellationToken).ConfigureAwait(false) is { } applicationId
                && await applications.FindByIdAsync(applicationId, cancellationToken).ConfigureAwait(false) is { } application)
            {
                clientId = await applications.GetClientIdAsync(application, cancellationToken).ConfigureAwait(false) ?? string.Empty;
            }

            result.Add(new AgentConnection(
                await authorizations.GetIdAsync(authorization, cancellationToken).ConfigureAwait(false) ?? string.Empty,
                subject,
                clientId,
                GetProperty<string>(properties, AdminOAuthDefaults.ClientNameProperty) ?? clientId,
                GetProperty<string>(properties, AdminOAuthDefaults.RoleProperty) ?? string.Empty,
                GetProperty<string>(properties, AdminOAuthDefaults.ToolGroupsProperty) ?? string.Empty,
                await authorizations.GetCreationDateAsync(authorization, cancellationToken).ConfigureAwait(false),
                expiresAt));
        }

        return result.OrderByDescending(c => c.CreatedAt).ToList();
    }

    /// <inheritdoc />
    public async ValueTask<bool> RevokeAsync(string connectionId, Guid? userId, CancellationToken cancellationToken = default)
    {
        await using var scope = this._scopeFactory.CreateAsyncScope();
        var authorizations = scope.ServiceProvider.GetRequiredService<IOpenIddictAuthorizationManager>();
        var authorization = await authorizations.FindByIdAsync(connectionId, cancellationToken).ConfigureAwait(false);
        if (authorization is null
            || (userId is { } id && await authorizations.GetSubjectAsync(authorization, cancellationToken).ConfigureAwait(false) != id.ToString()))
        {
            return false;
        }

        // Revoking the authorization makes all its tokens invalid, because OpenIddict checks the
        // authorization of each token. The tokens are revoked, too, so they can be pruned.
        var revoked = await authorizations.TryRevokeAsync(authorization, cancellationToken).ConfigureAwait(false);
        var tokens = scope.ServiceProvider.GetRequiredService<IOpenIddictTokenManager>();
        await tokens.RevokeByAuthorizationIdAsync(connectionId, cancellationToken).ConfigureAwait(false);
        this._logger.LogInformation("The agent connection {ConnectionId} was revoked.", connectionId);
        return revoked;
    }

    private static T? GetProperty<T>(IReadOnlyDictionary<string, JsonElement> properties, string name)
    {
        try
        {
            return properties.TryGetValue(name, out var value) ? value.Deserialize<T>() : default;
        }
        catch (JsonException)
        {
            return default;
        }
    }
}
