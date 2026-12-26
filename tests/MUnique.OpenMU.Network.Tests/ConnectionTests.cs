// <copyright file="ConnectionTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Network.Tests;

using System.IO.Pipelines;
using Microsoft.Extensions.Logging.Abstractions;

/// <summary>
/// Tests for <see cref="Connection"/>.
/// </summary>
[TestFixture]
public class ConnectionTests
{
    /// <summary>
    /// Tests if the connection is disconnected after a malformed packet was received.
    /// </summary>
    /// <returns>The async task.</returns>
    [Test]
    public async Task DisconnectedByMalformedPacketReceivedAsync()
    {
        var malformedData = new byte[] { 0xDE, 0xAD, 0xBE, 0xEF };
        var duplexPipe = new DuplexPipe();
        using var connection = new Connection(duplexPipe, null, null, new NullLogger<Connection>());
        var disconnected = false;
        connection.Disconnected += async () => disconnected = true;
        _ = connection.BeginReceiveAsync();
        try
        {
            await duplexPipe.ReceivePipe.Writer.WriteAsync(malformedData).ConfigureAwait(false);
        }
        catch
        {
            // we need to swallow the exception for this test, so we can check the connected flag afterwards.
        }

        for (int i = 0; i < 10 && !disconnected; i++)
        {
            await Task.Delay(10).ConfigureAwait(false);
        }

        Assert.That(connection.Connected, Is.False);
    }

    /// <summary>
    /// Tests if the reader (e.g. SocketConnection) gets an exception when it reads a malformed packet which leads to an exception.
    /// The consumer (e.g. SocketConnection) will take care to call <see cref="PipeReader.Complete"/> or <see cref="PipeReader.CompleteAsync"/>.
    /// </summary>
    /// <returns>The async task.</returns>
    [Test]
    public async Task ExceptionWhenFailingToEncryptSentPacketAsync()
    {
        var malformedData = new byte[] { 0xDE, 0xAD, 0xBE, 0xEF };
        var duplexPipe = new DuplexPipe();
        using var connection = new Connection(duplexPipe, null, new Xor.PipelinedXor32Encryptor(duplexPipe.Output), new NullLogger<Connection>());

        _ = connection.BeginReceiveAsync();
        await connection.Output.WriteAsync(malformedData).ConfigureAwait(false);

        Assert.That(
            async () => await duplexPipe.SendPipe.Reader.ReadAsync().ConfigureAwait(false),
            Throws.TypeOf<InvalidPacketHeaderException>());
    }

    /// <summary>
    /// Tests if a connection gets disconnected when the client doesn't take the sent data anymore,
    /// instead of blocking the sender (and everybody waiting for the output lock) until the
    /// operating system gives up on the connection.
    /// </summary>
    /// <returns>The async task.</returns>
    [Test]
    public async Task DisconnectedWhenSendingTimesOutAsync()
    {
        var previousTimeout = ConnectionExtensions.SendTimeout;
        ConnectionExtensions.SendTimeout = TimeSpan.FromMilliseconds(100);
        try
        {
            // Nobody reads from the send pipe, like a client which went away without closing the connection.
            var duplexPipe = new DuplexPipe(new PipeOptions(pauseWriterThreshold: 10, resumeWriterThreshold: 5));
            using var connection = new Connection(duplexPipe, null, null, new NullLogger<Connection>());
            var disconnected = new TaskCompletionSource();
            connection.Disconnected += async () => disconnected.TrySetResult();

            var sendTask = SendPacketsAsync(connection, 3).AsTask();

            Assert.That(await Task.WhenAny(sendTask, Task.Delay(TimeSpan.FromSeconds(5))).ConfigureAwait(false), Is.SameAs(sendTask), "The send didn't complete.");
            Assert.That(await Task.WhenAny(disconnected.Task, Task.Delay(TimeSpan.FromSeconds(5))).ConfigureAwait(false), Is.SameAs(disconnected.Task), "The connection wasn't disconnected.");
            Assert.That(connection.Connected, Is.False);
        }
        finally
        {
            ConnectionExtensions.SendTimeout = previousTimeout;
        }
    }

    /// <summary>
    /// Tests if a connection stays connected when the client takes the sent data.
    /// </summary>
    /// <returns>The async task.</returns>
    [Test]
    public async Task StaysConnectedWhenSentDataIsReadAsync()
    {
        var duplexPipe = new DuplexPipe(new PipeOptions(pauseWriterThreshold: 10, resumeWriterThreshold: 5));
        using var connection = new Connection(duplexPipe, null, null, new NullLogger<Connection>());
        var readTask = Task.Run(async () =>
        {
            while (true)
            {
                var result = await duplexPipe.SendPipe.Reader.ReadAsync().ConfigureAwait(false);
                duplexPipe.SendPipe.Reader.AdvanceTo(result.Buffer.End);
                if (result.IsCompleted)
                {
                    return;
                }
            }
        });

        await SendPacketsAsync(connection, 10).ConfigureAwait(false);

        Assert.That(connection.Connected, Is.True);
        await connection.DisconnectAsync().ConfigureAwait(false);
        await readTask.ConfigureAwait(false);
    }

    /// <summary>
    /// Tests if the connection is initially connected.
    /// </summary>
    [Test]
    public void InitiallyConnected()
    {
        var duplexPipe = new DuplexPipe();
        using var connection = new Connection(duplexPipe, null, null, new NullLogger<Connection>());
        Assert.That(connection.Connected, Is.True);
    }

    private static async ValueTask SendPacketsAsync(Connection connection, int count)
    {
        for (var i = 0; i < count; i++)
        {
            await connection.SendAsync(() =>
            {
                var span = connection.Output.GetSpan(8);
                span[0] = 0xC1;
                span[1] = 8;
                span[2..8].Clear();
                return 8;
            }).ConfigureAwait(false);
        }
    }
}