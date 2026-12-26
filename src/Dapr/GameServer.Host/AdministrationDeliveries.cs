// <copyright file="AdministrationDeliveries.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameServer.Host;

using System.Text.Json;
using MUnique.OpenMU.Dapr.Common;
using MUnique.OpenMU.Interfaces;
using Nito.AsyncEx;

/// <summary>Prevents service-invocation retries from repeating a live write in this process.</summary>
/// <remarks>Results, including failures, survive client cancellation. An uncertain response must never be retried as a new operation.</remarks>
public sealed class AdministrationDeliveries
{
    private readonly object _sync = new();
    private readonly Dictionary<Guid, Delivery> _requests = new();

    /// <summary>Gets the maximum number of remembered deliveries. A gift for all players of a server has to fit several times.</summary>
    public static int Capacity => 10000;

    /// <summary>Executes one delivery or returns its original result.</summary>
    /// <param name="operation">The internal method name.</param>
    /// <param name="request">The request with its stable delivery identifier.</param>
    /// <param name="action">The live write.</param>
    /// <returns>The original confirmed result; or a refusal, if the server handled too many requests, so that the caller knows that nothing was changed.</returns>
    public async ValueTask<GameServerAdminResult> RunAsync(string operation, GameServerAdministrationRequest request, Func<ValueTask<GameServerAdminResult>> action)
        => this.GetOrAdd(operation, request, action) is { } delivery
            ? (GameServerAdminResult)(await delivery.Result.ConfigureAwait(false))!
            : new GameServerAdminResult(false, "The game server got too many requests within a few minutes, so nothing was changed. Try again later.");

    /// <summary>Executes one delivery or returns its original result.</summary>
    /// <typeparam name="T">The safe result type.</typeparam>
    /// <param name="operation">The internal method name.</param>
    /// <param name="request">The request with its stable delivery identifier.</param>
    /// <param name="action">The live write.</param>
    /// <returns>The original confirmed result.</returns>
    public async ValueTask<T> RunAsync<T>(string operation, GameServerAdministrationRequest request, Func<ValueTask<T>> action)
        => this.GetOrAdd(operation, request, action) is { } delivery
            ? (T)(await delivery.Result.ConfigureAwait(false))!
            : throw new InvalidOperationException("The live delivery cache is full. Wait before submitting new operations.");

    private Delivery? GetOrAdd<T>(string operation, GameServerAdministrationRequest request, Func<ValueTask<T>> action)
    {
        if (request.RequestId == Guid.Empty)
        {
            throw new ArgumentException("A delivery identifier is required.", nameof(request));
        }

        var fingerprint = operation + JsonSerializer.Serialize(request);
        lock (this._sync)
        {
            // Retain pending deliveries; evict completed results only after the transport retry window.
            foreach (var key in this._requests.Where(p => p.Value.CreatedAt < DateTime.UtcNow.AddMinutes(-10) && p.Value.Result.IsStarted && p.Value.Result.Task.IsCompleted).Select(p => p.Key).ToArray())
            {
                this._requests.Remove(key);
            }

            if (this._requests.TryGetValue(request.RequestId, out var existing))
            {
                return existing.Fingerprint == fingerprint
                    ? existing
                    : throw new ArgumentException("A delivery identifier cannot be reused with different arguments.", nameof(request));
            }

            if (this._requests.Count >= Capacity)
            {
                return null;
            }

            var delivery = new Delivery(fingerprint, DateTime.UtcNow, new AsyncLazy<object?>(async () => await action().ConfigureAwait(false)));
            this._requests.Add(request.RequestId, delivery);
            return delivery;
        }
    }

    private sealed record Delivery(string Fingerprint, DateTime CreatedAt, AsyncLazy<object?> Result);
}
