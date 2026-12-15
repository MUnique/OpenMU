// <copyright file="ClientSerialCheckTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.ComponentModel.DataAnnotations;
using System.Text;
using Moq;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.ClientSerialCheck;
using MUnique.OpenMU.GameLogic.Views.Login;
using MUnique.OpenMU.GameServer;
using MUnique.OpenMU.GameServer.MessageHandler.Login;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Network.Packets.ClientToServer;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests the <see cref="ClientSerialCheckFeaturePlugIn"/>, which refuses the login of clients with another serial.
/// </summary>
[TestFixture]
public class ClientSerialCheckTest
{
    private const string RequiredSerial = "R2026121400000AB";

    private const string OldSerial = "k1Pk2jcET48mxL3b";

    private const string Serial075 = "sudv(*40ds7lkN2n";

    private readonly List<GameServerContext> _contexts = new();

    private Mock<ILoginServer> _loginServer = null!;

    /// <summary>
    /// Sets up the login server mock.
    /// </summary>
    [SetUp]
    public void SetUp()
    {
        this._loginServer = new Mock<ILoginServer>();
    }

    /// <summary>
    /// Disposes the game server contexts of the test.
    /// </summary>
    /// <returns>The task.</returns>
    [TearDown]
    public async Task TearDownAsync()
    {
        foreach (var context in this._contexts)
        {
            await context.DisposeAsync().ConfigureAwait(false);
        }

        this._contexts.Clear();
    }

    /// <summary>
    /// Without a required serial, every serial is accepted, so activating the plugin alone locks nobody out.
    /// </summary>
    [Test]
    public void EmptyRequiredSerialAcceptsEverySerial()
    {
        var configuration = new ClientSerialCheckConfiguration();

        Assert.That(configuration.Accepts(Encoding.ASCII.GetBytes(OldSerial)), Is.True);
    }

    /// <summary>
    /// Only the exact required serial is accepted.
    /// </summary>
    /// <param name="clientSerial">The serial which the client sends.</param>
    /// <param name="expected">The expected result.</param>
    [TestCase(RequiredSerial, true)]
    [TestCase(OldSerial, false)]
    [TestCase("R2026121400000A", false)]
    public void RequiredSerialIsCompared(string clientSerial, bool expected)
    {
        var configuration = new ClientSerialCheckConfiguration { RequiredSerial = RequiredSerial };

        Assert.That(configuration.Accepts(Encoding.ASCII.GetBytes(clientSerial)), Is.EqualTo(expected));
    }

    /// <summary>
    /// The required serial may be empty or 16 printable ASCII characters, including the punctuation
    /// of the 0.75 client's serial, so the admin panel can save it.
    /// </summary>
    /// <param name="requiredSerial">The required serial.</param>
    /// <param name="expected">Whether the configuration is expected to be valid.</param>
    [TestCase("", true)]
    [TestCase(RequiredSerial, true)]
    [TestCase(Serial075, true)]
    [TestCase("R2026121400000A", false)]
    [TestCase("R2026121400000ABC", false)]
    [TestCase("R2026121400000\tA", false)]
    public void RequiredSerialIsValidated(string requiredSerial, bool expected)
    {
        var configuration = new ClientSerialCheckConfiguration { RequiredSerial = requiredSerial };

        var isValid = Validator.TryValidateObject(configuration, new ValidationContext(configuration), new List<ValidationResult>(), validateAllProperties: true);

        Assert.That(isValid, Is.EqualTo(expected));
    }

    /// <summary>
    /// The deactivated plugin accepts every serial, so existing servers behave as before.
    /// </summary>
    [Test]
    public void DeactivatedCheckAcceptsEverySerial()
    {
        var gameServer = this.CreateGameServer(activateCheck: false);

        Assert.That(ClientSerialCheckFeaturePlugIn.IsAccepted(gameServer, Encoding.ASCII.GetBytes(OldSerial)), Is.True);
    }

    /// <summary>
    /// A login with a password from a client with another serial gets the result for a wrong version,
    /// and the login server is never asked.
    /// </summary>
    [Test]
    public async ValueTask LoginOfOutdatedClientIsRefusedAsync()
    {
        var gameServer = this.CreateGameServer(activateCheck: true);
        var player = new LoginTestPlayer(gameServer);
        await player.PlayerState.TryAdvanceToAsync(PlayerState.LoginScreen).ConfigureAwait(false);
        var packet = new byte[LoginLongPassword.Length];
        _ = new LoginLongPassword(packet);
        Encoding.ASCII.GetBytes(OldSerial).CopyTo(new LoginLongPassword(packet).ClientSerial);

        await new LogInHandlerPlugIn().HandlePacketAsync(player, packet).ConfigureAwait(false);

        Assert.That(player.Account, Is.Null);
        VerifyLoginResult(player, LoginResult.WrongVersion);
        this._loginServer.Verify(l => l.TryLoginAsync(It.IsAny<string>(), It.IsAny<byte>()), Times.Never);
    }

    /// <summary>
    /// A long password login packet which ends right after the serial is still checked by its serial,
    /// so the current client gets past the check to the account login.
    /// </summary>
    [Test]
    public async ValueTask LoginPacketEndingAfterSerialIsAcceptedAsync()
    {
        var gameServer = this.CreateGameServer(activateCheck: true);
        var player = new LoginTestPlayer(gameServer);
        await player.PlayerState.TryAdvanceToAsync(PlayerState.LoginScreen).ConfigureAwait(false);
        var fullPacket = new byte[LoginLongPassword.Length];
        Encoding.ASCII.GetBytes(RequiredSerial).CopyTo(new LoginLongPassword(fullPacket).ClientSerial);
        var packet = fullPacket.AsMemory(0, LoginLongPassword.Length - 1);

        await new LogInHandlerPlugIn().HandlePacketAsync(player, packet).ConfigureAwait(false);

        var loginResultPlugIn = Mock.Get(player.ViewPlugIns.GetPlugIn<IShowLoginResultPlugIn>()!);
        loginResultPlugIn.Verify(p => p.ShowLoginResultAsync(LoginResult.WrongVersion), Times.Never);
        loginResultPlugIn.Verify(p => p.ShowLoginResultAsync(It.IsAny<LoginResult>()), Times.Once);
    }

    /// <summary>
    /// The serial of a short password and of a 0.75 login packet is read from its own layout,
    /// so a matching serial gets past the check and another one gets the result for a wrong version.
    /// </summary>
    /// <param name="layout">The login packet layout.</param>
    /// <param name="clientSerial">The serial which the client sends.</param>
    /// <param name="refused">Whether the login is expected to be refused as a wrong version.</param>
    /// <returns>The task.</returns>
    [TestCase(nameof(LoginShortPassword), RequiredSerial, false)]
    [TestCase(nameof(LoginShortPassword), OldSerial, true)]
    [TestCase(nameof(Login075), RequiredSerial, false)]
    [TestCase(nameof(Login075), OldSerial, true)]
    public async ValueTask SerialOfShortLoginLayoutsIsCheckedAsync(string layout, string clientSerial, bool refused)
    {
        var gameServer = this.CreateGameServer(activateCheck: true);
        var player = new LoginTestPlayer(gameServer);
        await player.PlayerState.TryAdvanceToAsync(PlayerState.LoginScreen).ConfigureAwait(false);
        var packet = CreateLoginPacket(layout, clientSerial);

        await new LogInHandlerPlugIn().HandlePacketAsync(player, packet).ConfigureAwait(false);

        var loginResultPlugIn = Mock.Get(player.ViewPlugIns.GetPlugIn<IShowLoginResultPlugIn>()!);
        loginResultPlugIn.Verify(p => p.ShowLoginResultAsync(LoginResult.WrongVersion), refused ? Times.Once() : Times.Never());
    }

    /// <summary>
    /// A login packet which is too short to contain a serial is refused, without failing on the missing field.
    /// </summary>
    [Test]
    public async ValueTask LoginWithoutSerialIsRefusedAsync()
    {
        var gameServer = this.CreateGameServer(activateCheck: true);
        var player = new LoginTestPlayer(gameServer);
        await player.PlayerState.TryAdvanceToAsync(PlayerState.LoginScreen).ConfigureAwait(false);
        var packet = new byte[31];

        await new LogInHandlerPlugIn().HandlePacketAsync(player, packet).ConfigureAwait(false);

        Assert.That(player.Account, Is.Null);
        VerifyLoginResult(player, LoginResult.WrongVersion);
    }

    /// <summary>
    /// A login with a ticket from a client with another serial gets the result for a wrong version,
    /// while the current client gets past the check to the ticket.
    /// </summary>
    /// <param name="clientSerial">The serial which the client sends.</param>
    /// <param name="expectedResult">The expected login result.</param>
    [TestCase(OldSerial, LoginResult.WrongVersion)]
    [TestCase(RequiredSerial, LoginResult.AccountInvalid)]
    public async ValueTask LoginWithTicketChecksSerialAsync(string clientSerial, LoginResult expectedResult)
    {
        var gameServer = this.CreateGameServer(activateCheck: true);
        var player = new LoginTestPlayer(gameServer);
        await player.PlayerState.TryAdvanceToAsync(PlayerState.LoginScreen).ConfigureAwait(false);
        var packet = new byte[LoginWithTicket.Length];
        var message = new LoginWithTicket(packet) { Token = "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" };
        Encoding.ASCII.GetBytes(clientSerial).CopyTo(message.ClientSerial);

        await new LoginWithTicketHandlerPlugIn().HandlePacketAsync(player, packet).ConfigureAwait(false);

        Assert.That(player.Account, Is.Null);
        VerifyLoginResult(player, expectedResult);
    }

    private static byte[] CreateLoginPacket(string layout, string clientSerial)
    {
        var serial = Encoding.ASCII.GetBytes(clientSerial);
        if (layout == nameof(LoginShortPassword))
        {
            var shortPacket = new byte[LoginShortPassword.Length];
            serial.CopyTo(new LoginShortPassword(shortPacket).ClientSerial);
            return shortPacket;
        }

        var packet075 = new byte[Login075.Length];
        serial.CopyTo(new Login075(packet075).ClientSerial);
        return packet075;
    }

    private static void VerifyLoginResult(Player player, LoginResult result)
    {
        Mock.Get(player.ViewPlugIns.GetPlugIn<IShowLoginResultPlugIn>()!)
            .Verify(p => p.ShowLoginResultAsync(result), Times.Once);
    }

    private GameServerContext CreateGameServer(bool activateCheck)
    {
        var gameServer = LoginTestSetup.CreateGameServerContext(new InMemoryPersistenceContextProvider(), this._loginServer.Object);
        this._contexts.Add(gameServer);
        if (activateCheck)
        {
            gameServer.PlugInManager.ActivatePlugIn<ClientSerialCheckFeaturePlugIn>();
            gameServer.FeaturePlugIns.GetPlugIn<ClientSerialCheckFeaturePlugIn>()!.Configuration = new ClientSerialCheckConfiguration { RequiredSerial = RequiredSerial };
        }

        return gameServer;
    }
}
