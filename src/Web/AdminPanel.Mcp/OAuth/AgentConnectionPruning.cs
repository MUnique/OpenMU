// <copyright file="AgentConnectionPruning.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Mcp.OAuth;

using System.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenIddict.Abstractions;

/// <summary>
/// Removes the expired and revoked tokens and connections of hosted agents once a day.
/// </summary>
/// <remarks>
/// Every token refresh stores a new refresh token, so without pruning the tables would grow forever.
/// </remarks>
public sealed class AgentConnectionPruning : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromDays(1);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TimeProvider _time;
    private readonly ILogger<AgentConnectionPruning> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="AgentConnectionPruning"/> class.
    /// </summary>
    /// <param name="scopeFactory">The scope factory, which provides the scoped OpenIddict managers.</param>
    /// <param name="time">The time provider.</param>
    /// <param name="logger">The logger.</param>
    public AgentConnectionPruning(IServiceScopeFactory scopeFactory, TimeProvider time, ILogger<AgentConnectionPruning> logger)
    {
        this._scopeFactory = scopeFactory;
        this._time = time;
        this._logger = logger;
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, this._time);
        while (await WaitForNextTickAsync(timer, stoppingToken).ConfigureAwait(false))
        {
            try
            {
                await using var scope = this._scopeFactory.CreateAsyncScope();

                // Keeps what ended within the last two weeks, which helps to find out what happened.
                var now = this._time.GetUtcNow();
                var threshold = now - TimeSpan.FromDays(14);
                var authorizations = scope.ServiceProvider.GetRequiredService<IOpenIddictAuthorizationManager>();
                var all = new List<object>();
                await foreach (var authorization in authorizations.ListAsync(count: null, offset: null, stoppingToken).ConfigureAwait(false))
                {
                    all.Add(authorization);
                }

                foreach (var authorization in all)
                {
                    // OpenIddict doesn't know the maximum lifetime of a connection, so it's revoked here.
                    var properties = await authorizations.GetPropertiesAsync(authorization, stoppingToken).ConfigureAwait(false);
                    if (properties.TryGetValue(AdminOAuthDefaults.ExpiresAtProperty, out var expiresAt)
                        && expiresAt.TryGetDateTimeOffset(out var expiration)
                        && expiration <= now)
                    {
                        await authorizations.TryRevokeAsync(authorization, stoppingToken).ConfigureAwait(false);
                    }
                }

                await scope.ServiceProvider.GetRequiredService<IOpenIddictTokenManager>().PruneAsync(threshold, stoppingToken).ConfigureAwait(false);
                await authorizations.PruneAsync(threshold, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                this._logger.LogWarning(ex, "The expired tokens of the agent connections couldn't be pruned.");
            }
        }
    }

    private static async ValueTask<bool> WaitForNextTickAsync(PeriodicTimer timer, CancellationToken stoppingToken)
    {
        try
        {
            return await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }
}
