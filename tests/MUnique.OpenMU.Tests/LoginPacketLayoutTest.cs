// <copyright file="LoginPacketLayoutTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.Text;
using System.Threading;
using Moq;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameServer;
using MUnique.OpenMU.GameServer.MessageHandler.Login;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Network.Packets.ClientToServer;
using MUnique.OpenMU.Network.PlugIns;
using MUnique.OpenMU.Network.Xor;
using MUnique.OpenMU.Persistence;

/// <summary>
/// Tests that the <see cref="LogInHandlerPlugIn"/> reads the credentials of every layout of the login packet.
/// The layouts of the old clients have a shorter password, so the data after it must not be taken as a part of it.
/// </summary>
[TestFixture]
public class LoginPacketLayoutTest
{
    private const string LoginName = "longname10";

    /// <summary>
    /// Tests that the server checks exactly the name and password which the client sent.
    /// </summary>
    /// <param name="layout">The name of the packet.</param>
    /// <param name="password">The password.</param>
    /// <returns>The task.</returns>
    [TestCase(nameof(Login075), "short")]
    [TestCase(nameof(Login075), "0123456789")]
    [TestCase(nameof(LoginShortPassword), "short")]
    [TestCase(nameof(LoginShortPassword), "0123456789")]
    [TestCase(nameof(LoginLongPassword), "0123456789")]
    [TestCase(nameof(LoginLongPassword), "0123456789abcdefghij")]
    public async Task CredentialsAreReadAsync(string layout, string password)
    {
        var playerContext = new Mock<IPlayerContext> { DefaultValue = DefaultValue.Mock };
        await using var gameServer = LoginTestSetup.CreateGameServerContext(LoginTestSetup.CreatePersistence(playerContext.Object), Mock.Of<ILoginServer>());
        var player = new LoginTestPlayer(gameServer);
        await player.PlayerState.TryAdvanceToAsync(PlayerState.LoginScreen).ConfigureAwait(false);

        await new LogInHandlerPlugIn().HandlePacketAsync(player, CreatePacket(layout, password)).ConfigureAwait(false);

        playerContext.Verify(c => c.AuthenticateAsync(LoginName, password, It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// Tests that the three version bytes which version 0.75 sends are resolved to the registered version.
    /// </summary>
    [Test]
    public void ShortVersionIsResolved()
    {
        var version = new ClientVersion(0, 75, ClientLanguage.Invariant);
        ClientVersionResolver.Register("07500"u8.ToArray(), version);

        Assert.That(ClientVersionResolver.Resolve("075"u8.ToArray()), Is.EqualTo(version));
        Assert.That(ClientVersionResolver.Resolve("999"u8.ToArray()), Is.EqualTo(ClientVersionResolver.DefaultVersion));
    }

    private static byte[] CreatePacket(string layout, string password)
    {
        const uint tickCount = 0x12345678;
        switch (layout)
        {
            case nameof(Login075):
                var packet075 = new byte[Login075.Length];
                var login075 = new Login075(packet075) { TickCount = tickCount };
                "075"u8.CopyTo(login075.ClientVersion);
                Encrypt(LoginName, login075.Username);
                Encrypt(password, login075.Password);
                return packet075;
            case nameof(LoginShortPassword):
                var shortPacket = new byte[LoginShortPassword.Length];
                var loginShort = new LoginShortPassword(shortPacket) { TickCount = tickCount };
                "09711"u8.CopyTo(loginShort.ClientVersion);
                Encrypt(LoginName, loginShort.Username);
                Encrypt(password, loginShort.Password);
                return shortPacket;
            default:
                var longPacket = new byte[LoginLongPassword.Length];
                var loginLong = new LoginLongPassword(longPacket) { TickCount = tickCount };
                "10404"u8.CopyTo(loginLong.ClientVersion);
                Encrypt(LoginName, loginLong.Username);
                Encrypt(password, loginLong.Password);
                return longPacket;
        }
    }

    private static void Encrypt(string text, Span<byte> target)
    {
        Encoding.ASCII.GetBytes(text, target);
        new Xor3Encryptor(0).Encrypt(target);
    }
}
