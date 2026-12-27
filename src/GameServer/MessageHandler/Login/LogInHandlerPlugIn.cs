// <copyright file="LogInHandlerPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameServer.MessageHandler.Login;

using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.ClientSerialCheck;
using MUnique.OpenMU.GameLogic.PlayerActions;
using MUnique.OpenMU.GameLogic.Views.Login;
using MUnique.OpenMU.GameServer.RemoteView;
using MUnique.OpenMU.Network;
using MUnique.OpenMU.Network.Packets;
using MUnique.OpenMU.Network.Packets.ClientToServer;
using MUnique.OpenMU.Network.PlugIns;
using MUnique.OpenMU.Network.Xor;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Packet handler for login packets.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.LogInHandlerPlugIn_Name), Description = nameof(PlugInResources.LogInHandlerPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("4A816FE5-809B-4D42-AF9F-1929FABD3295")]
[BelongsToGroup(LogInOutGroup.GroupKey)]
public class LogInHandlerPlugIn : ISubPacketHandlerPlugIn
{
    private const int ClientSerialLength = 16;
    private const int LongPasswordSerialOffset = 43;
    private const int ShortPasswordSerialOffset = 33;
    private const int Login075SerialOffset = 31;
    private const int MinimumLongPasswordLength = 42;

    /// <summary>
    /// The serial offsets of the login packets, from the longest layout to the shortest.
    /// </summary>
    private static readonly int[] SerialOffsets = [LongPasswordSerialOffset, ShortPasswordSerialOffset, Login075SerialOffset];

    private readonly ISpanDecryptor _decryptor = new Xor3Decryptor(0);

    private readonly LoginAction _loginAction = new();

    /// <inheritdoc/>
    public bool IsEncryptionExpected => true;

    /// <inheritdoc/>
    public byte Key => LoginLongPassword.SubCode;

    /// <inheritdoc/>
    public async ValueTask HandlePacketAsync(Player player, Memory<byte> packet)
    {
        if (!ClientSerialCheckFeaturePlugIn.IsAccepted(player, GetClientSerial(packet)))
        {
            player.Logger.LogInformation("Login refused, because the client serial isn't the required one.");
            await player.InvokeViewPlugInAsync<IShowLoginResultPlugIn>(p => p.ShowLoginResultAsync(LoginResult.WrongVersion)).ConfigureAwait(false);
            return;
        }

        if (IsLogin075(packet.Length))
        {
            // we have some version like 0.75 which just uses three bytes as version identifier
            Login075 message = packet;
            await this.HandleLoginAsync(player, this.Decrypt(message.Username), this.Decrypt(message.Password), message.TickCount, ClientVersionResolver.Resolve(message.ClientVersion)).ConfigureAwait(false);
        }
        else if (IsLoginShortPassword(packet.Length))
        {
            LoginShortPassword message = packet;
            await this.HandleLoginAsync(player, this.Decrypt(message.Username), this.Decrypt(message.Password), message.TickCount, ClientVersionResolver.Resolve(message.ClientVersion)).ConfigureAwait(false);
        }
        else
        {
            LoginLongPassword message = packet;
            await this.HandleLoginAsync(player, this.Decrypt(message.Username), this.Decrypt(message.Password), message.TickCount, ClientVersionResolver.Resolve(message.ClientVersion)).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Determines whether a login packet has the layout of <see cref="Login075"/>. It may end before or after its serial.
    /// </summary>
    private static bool IsLogin075(int length)
        => length is <= Login075SerialOffset or (>= Login075SerialOffset + ClientSerialLength and < ShortPasswordSerialOffset + ClientSerialLength);

    /// <summary>
    /// Determines whether a login packet has the layout of <see cref="LoginShortPassword"/>. It may end before or after its serial.
    /// </summary>
    private static bool IsLoginShortPassword(int length)
        => length is (> Login075SerialOffset and < MinimumLongPasswordLength)
           || (length >= ShortPasswordSerialOffset + ClientSerialLength && length <= LoginShortPassword.Length);

    /// <summary>
    /// Gets the client serial of the login packet, or an empty span if the packet is too short to contain one.
    /// </summary>
    /// <remarks>
    /// The layout is chosen by the end of its serial field: a <see cref="LoginLongPassword"/> (60 bytes) has its serial up to byte 59,
    /// a <see cref="LoginShortPassword"/> (50 bytes) up to byte 49 and a <see cref="Login075"/> (48 bytes) up to byte 47.
    /// Only the bytes up to the end of the serial are required, because some clients send the packets without the trailing bytes.
    /// </remarks>
    private static Span<byte> GetClientSerial(Memory<byte> packet)
    {
        foreach (var serialOffset in SerialOffsets)
        {
            if (packet.Length >= serialOffset + ClientSerialLength)
            {
                return packet.Span.Slice(serialOffset, ClientSerialLength);
            }
        }

        return default;
    }

    private string Decrypt(Span<byte> stringSpan)
    {
        this._decryptor.Decrypt(stringSpan);
        return stringSpan.ExtractString(0, stringSpan.Length, Encoding.UTF8);
    }

    private async ValueTask HandleLoginAsync(Player player, string username, string password, uint tickCount, ClientVersion version)
    {
        if (player.Logger.IsEnabled(LogLevel.Debug))
        {
            player.Logger.LogDebug($"User tries to log in. username:{username}, version:{version}, tickCount:{tickCount} ");
        }

        await this._loginAction.LoginAsync(player, username, password).ConfigureAwait(false);
        if (player is RemotePlayer remotePlayer)
        {
            // Set Version in RemotePlayer so that the right plugins will be selected
            remotePlayer.ClientVersion = version;
        }
    }
}