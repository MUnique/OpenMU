// <copyright file="EconomySampler.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Services;

using System.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.AdminPanel.Operations.Economy;

/// <summary>
/// Counts the money and jewels of all players once a day, so that the economy page can show how they develop.
/// </summary>
/// <param name="scopeFactory">The factory of the service scopes.</param>
/// <param name="timeProvider">The time provider.</param>
/// <param name="logger">The logger.</param>
public sealed class EconomySampler(IServiceScopeFactory scopeFactory, TimeProvider timeProvider, ILogger<EconomySampler> logger) : BackgroundService
{
    /// <summary>
    /// The delay after the start, so that the start of the server isn't slowed down.
    /// </summary>
    private static readonly TimeSpan StartDelay = TimeSpan.FromMinutes(2);

    /// <summary>
    /// The interval in which it's checked if the sample of the day is missing.
    /// </summary>
    private static readonly TimeSpan CheckInterval = TimeSpan.FromHours(1);

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(StartDelay, timeProvider, stoppingToken).ConfigureAwait(false);
        using var timer = new PeriodicTimer(CheckInterval, timeProvider);
        do
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<EconomyCounter>().TakeDailySampleAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (AdminOperationException ex) when (ex.Kind == AdminOperationErrorKind.Unavailable)
            {
                logger.LogDebug(ex, "There are no samples of the economy without a database.");
                return;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // An exception must not end the sampling, or even stop the host.
                logger.LogWarning(ex, "Couldn't take the daily sample of the economy.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }
}
