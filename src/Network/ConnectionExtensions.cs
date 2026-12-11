// <copyright file="ConnectionExtensions.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Network;

using System.IO.Pipelines;
using System.Threading;

/// <summary>
/// Extension methods for <see cref="IConnection"/>.
/// </summary>
public static class ConnectionExtensions
{
    /// <summary>
    /// Gets or sets the time which the sending of a packet may take, until the connection
    /// is considered as dead and gets disconnected.
    /// </summary>
    /// <remarks>
    /// A flush only waits when the client doesn't take the data anymore, e.g. when its device
    /// went away without closing the connection. Without a limit, the flush would wait until
    /// the operating system gives up on the connection, which takes about 15 minutes. All this
    /// time, the <see cref="IConnection.OutputLock"/> is held, and the game logic which sends
    /// to this client (e.g. a broadcast to all observers of an area, which holds their observer
    /// lock) waits as well, so the game appears to be frozen for everybody nearby.
    /// </remarks>
    public static TimeSpan SendTimeout { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Sends a message asynchronously.
    /// </summary>
    /// <param name="connection">The connection.</param>
    /// <param name="packetBuilder">The packet builder which writes to the <see cref="IConnection.Output"/> and returns the length of the packet in bytes.</param>
    /// <remarks>
    /// When the flush doesn't complete within the <see cref="SendTimeout"/>, the connection gets disconnected.
    /// </remarks>
    public static async ValueTask SendAsync(this IConnection connection, Func<int> packetBuilder)
    {
        if (!connection.Connected)
        {
            return;
        }

        bool flushed;
        using (await connection.OutputLock.LockAsync().ConfigureAwait(false))
        {
            // The connection may have been disconnected while we were waiting for the lock,
            // e.g. because the previous send timed out.
            if (!connection.Connected)
            {
                return;
            }

            var length = packetBuilder();
            connection.Output.Advance(length);
            flushed = await TryFlushAsync(connection.Output).ConfigureAwait(false);
        }

        if (!flushed)
        {
            // Not awaited: the caller may hold locks (e.g. the observer lock of a map area)
            // which the disconnect handlers (e.g. the removal of the player from the map) need.
            _ = DisconnectAsync(connection);
        }
    }

    /// <summary>
    /// Flushes the writer, but cancels the flush when it takes longer than the <see cref="SendTimeout"/>.
    /// </summary>
    /// <param name="output">The output writer.</param>
    /// <returns><see langword="true"/>, if the flush completed; <see langword="false"/>, if it timed out.</returns>
    private static async ValueTask<bool> TryFlushAsync(PipeWriter output)
    {
        var flushTask = output.FlushAsync();
        if (flushTask.IsCompleted)
        {
            // The usual case. We don't want to allocate a timer for every packet.
            await flushTask.ConfigureAwait(false);
            return true;
        }

        using var timeout = new CancellationTokenSource(SendTimeout);
        await using var registration = timeout.Token.Register(static writer => ((PipeWriter)writer!).CancelPendingFlush(), output).ConfigureAwait(false);
        var result = await flushTask.ConfigureAwait(false);
        return !(result.IsCanceled && timeout.IsCancellationRequested);
    }

    private static async Task DisconnectAsync(IConnection connection)
    {
        try
        {
            await connection.DisconnectAsync().ConfigureAwait(false);
        }
        catch
        {
            // The connection is dead anyway; there is nobody who could handle this.
        }
    }
}
