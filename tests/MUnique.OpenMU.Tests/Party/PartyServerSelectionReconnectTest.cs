// <copyright file="PartyServerSelectionReconnectTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.PlayerActions;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameLogic.Views;
using MUnique.OpenMU.GameLogic.Views.Login;
using MUnique.OpenMU.GameLogic.Views.Party;
using MUnique.OpenMU.GameLogic.Views.World;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Tests a party member which goes back to the server selection and enters the game again.
/// </summary>
[TestFixture]
public class PartyServerSelectionReconnectTest
{
    /// <summary>
    /// The member gets its old party back when it logs in again.
    /// </summary>
    [Test]
    public async ValueTask RejoinAfterServerSelectionAsync()
    {
        var gameContext = this.CreateGameContextWithAutoRejoin();
        var (party, character) = await this.CreatePartyWithOfflineMemberAsync(gameContext).ConfigureAwait(false);

        var reconnected = await this.EnterWorldAsync(gameContext, character).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(reconnected.Party, Is.SameAs(party), "The member is in its old party.");
            Assert.That(party.PartyList[1], Is.SameAs(reconnected));
            Assert.That(party.PartyList[1].IsConnected, Is.True);
        });
    }

    /// <summary>
    /// The party list also arrives after the client got its own character. Only then the client can show it.
    /// </summary>
    [Test]
    public async ValueTask PartyListIsSentAgainAfterThePlayerIsOnTheMapAsync()
    {
        var gameContext = this.CreateGameContextWithAutoRejoin();
        var (_, character) = await this.CreatePartyWithOfflineMemberAsync(gameContext).ConfigureAwait(false);

        var reconnected = await this.EnterWorldAsync(gameContext, character).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(reconnected.Calls, Does.Contain(ViewCall.SelfInScope), "The client got its own character.");
            Assert.That(
                reconnected.Calls.LastIndexOf(ViewCall.PartyList),
                Is.GreaterThan(reconnected.Calls.IndexOf(ViewCall.SelfInScope)),
                "The last party list comes after it.");
        });
    }

    /// <summary>
    /// A map change is no entry into the game, so it must keep the offline slot.
    /// </summary>
    [Test]
    public async ValueTask MapChangeKeepsTheOfflineSlotAsync()
    {
        var gameContext = this.CreateGameContextWithAutoRejoin();
        var member = await this.EnterWorldAsync(gameContext, PlayerTestHelper.CreateCharacter(gameContext)).ConfigureAwait(false);
        var party = gameContext.PartyManager.CreateParty();
        await party.AddAsync(member).ConfigureAwait(false);
        await party.LeaveTemporarilyAsync(member).ConfigureAwait(false);

        await new PartyAutoRejoinPlugIn()
            .PlayerStateChangedAsync(member, PlayerState.ChangingMap, PlayerState.EnteredWorld)
            .ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(member.Party, Is.Null, "A map change doesn't rejoin the member.");
            Assert.That(party.PartyList[0], Is.InstanceOf<OfflinePartyMember>());
        });
    }

    /// <summary>
    /// When the plugin is disabled, leaving the game removes the member instead of keeping
    /// an offline slot which could never be restored.
    /// </summary>
    [Test]
    public async ValueTask DisabledPlugInRemovesMemberInsteadOfKeepingOfflineSlotAsync()
    {
        var gameContext = this.CreateGameContextWithAutoRejoinDisabled();
        var master = await this.EnterWorldAsync(gameContext, PlayerTestHelper.CreateCharacter(gameContext)).ConfigureAwait(false);
        master.SelectedCharacter!.Name = "Master";
        var member = await this.EnterWorldAsync(gameContext, PlayerTestHelper.CreateCharacter(gameContext)).ConfigureAwait(false);
        member.SelectedCharacter!.Name = "Member";
        var other = await this.EnterWorldAsync(gameContext, PlayerTestHelper.CreateCharacter(gameContext)).ConfigureAwait(false);
        other.SelectedCharacter!.Name = "Other";
        var character = member.SelectedCharacter;

        var party = gameContext.PartyManager.CreateParty();
        await party.AddAsync(master).ConfigureAwait(false);
        await party.AddAsync(member).ConfigureAwait(false);
        await party.AddAsync(other).ConfigureAwait(false);

        await new LogoutAction().LogoutAsync(member, LogoutType.BackToServerSelection).ConfigureAwait(false);
        Assert.That(party.PartyList, Is.Not.Contains(member), "The member is removed on logout.");

        await member.DisconnectAsync().ConfigureAwait(false);
        var reconnected = await this.EnterWorldAsync(gameContext, character).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(party.PartyList, Has.Count.EqualTo(2));
            Assert.That(party.PartyList, Is.Not.Contains(member));
            Assert.That(party.PartyList, Is.Not.Contains(reconnected));
            Assert.That(party.PartyList.Any(m => m is OfflinePartyMember), Is.False);
            Assert.That(reconnected.Party, Is.Null);
        });
    }

    private async ValueTask<TestPlayer> EnterWorldAsync(IGameContext gameContext, Character character)
    {
        var player = new TestPlayer(gameContext);
        await PlayerTestHelper.EnterWorldAsync(player, character).ConfigureAwait(false);
        return player;
    }

    private IGameContext CreateGameContextWithAutoRejoin()
    {
        var gameContext = GameContextTestHelper.CreateGameContext();
        gameContext.PlugInManager.RegisterPlugInAtPlugInPoint<IPlayerStateChangedPlugIn>(new PartyAutoRejoinPlugIn());
        return gameContext;
    }

    private IGameContext CreateGameContextWithAutoRejoinDisabled()
    {
        return GameContextTestHelper.CreateGameContext(
            [
                new PlugInConfiguration
                {
                    TypeId = typeof(PartyAutoRejoinPlugIn).GUID,
                    IsActive = false,
                },
            ]);
    }

    /// <summary>
    /// Creates a party of a master and a member which logged out to the server selection and lost its connection.
    /// </summary>
    /// <param name="gameContext">The game context.</param>
    /// <returns>The party with the offline slot, and the character of the member.</returns>
    private async ValueTask<(Party Party, Character Character)> CreatePartyWithOfflineMemberAsync(IGameContext gameContext)
    {
        var master = await this.EnterWorldAsync(gameContext, PlayerTestHelper.CreateCharacter(gameContext)).ConfigureAwait(false);
        master.SelectedCharacter!.Name = "Master";

        var member = await this.EnterWorldAsync(gameContext, PlayerTestHelper.CreateCharacter(gameContext)).ConfigureAwait(false);
        member.SelectedCharacter!.Name = "Member";
        var character = member.SelectedCharacter;

        var party = gameContext.PartyManager.CreateParty();
        await party.AddAsync(master).ConfigureAwait(false);
        await party.AddAsync(member).ConfigureAwait(false);

        await new LogoutAction().LogoutAsync(member, LogoutType.BackToServerSelection).ConfigureAwait(false);
        Assert.That(party.PartyList[1], Is.InstanceOf<OfflinePartyMember>(), "The slot is kept after the logout.");
        await member.DisconnectAsync().ConfigureAwait(false);

        return (party, character);
    }

    private enum ViewCall
    {
        PartyList,
        SelfInScope,
    }

    /// <summary>
    /// A player which writes the view calls of its "client" into <see cref="Calls"/>.
    /// </summary>
    private sealed class TestPlayer : Player
    {
        public TestPlayer(IGameContext gameContext)
            : base(gameContext)
        {
        }

        public List<ViewCall> Calls { get; } = new();

        protected override ICustomPlugInContainer<IViewPlugIn> CreateViewPlugInContainer()
            => new RecordingContainer(this);

        private sealed class RecordingContainer : ICustomPlugInContainer<IViewPlugIn>, IUpdatePartyListPlugIn, INewPlayersInScopePlugIn
        {
            private readonly TestPlayer _player;
            private readonly MockViewPlugInContainer _fallback = new();

            public RecordingContainer(TestPlayer player) => this._player = player;

            public T? GetPlugIn<T>()
                where T : class, IViewPlugIn
                => this as T ?? this._fallback.GetPlugIn<T>();

            public ValueTask UpdatePartyListAsync()
            {
                this._player.Calls.Add(ViewCall.PartyList);
                return ValueTask.CompletedTask;
            }

            public ValueTask NewPlayersInScopeAsync(IEnumerable<Player> newObjects, bool isSpawned = true)
            {
                if (newObjects.Contains(this._player))
                {
                    this._player.Calls.Add(ViewCall.SelfInScope);
                }

                return ValueTask.CompletedTask;
            }
        }
    }
}
