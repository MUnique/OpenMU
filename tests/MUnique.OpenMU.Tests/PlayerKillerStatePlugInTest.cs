// <copyright file="PlayerKillerStatePlugInTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.GuildWar;
using MUnique.OpenMU.GameLogic.MiniGames;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameServer;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.PlugIns;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// Tests the escalation of the player killer state by the <see cref="PlayerKillerStatePlugIn"/>.
/// </summary>
[TestFixture]
public class PlayerKillerStatePlugInTest
{
    private const int StateDurationSeconds = 3 * 60 * 60;

    private readonly PlayerKillerStatePlugIn _plugIn = new();

    /// <summary>
    /// Verifies that the first kill of a normal player starts with the kill warning.
    /// </summary>
    [Test]
    public async ValueTask FirstKillStartsWithTheKillWarningAsync()
    {
        var (killer, victim) = await CreatePlayersAsync().ConfigureAwait(false);

        await this._plugIn.AttackableGotKilledAsync(victim, killer).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(killer.SelectedCharacter!.State, Is.EqualTo(HeroState.PlayerKillWarning));
            Assert.That(killer.SelectedCharacter.PlayerKillCount, Is.EqualTo(1));
            Assert.That(killer.SelectedCharacter.StateRemainingSeconds, Is.EqualTo(StateDurationSeconds));
        });
    }

    /// <summary>
    /// Verifies that the configured duration is used.
    /// </summary>
    [Test]
    public async ValueTask ConfiguredDurationIsUsedAsync()
    {
        var (killer, victim) = await CreatePlayersAsync().ConfigureAwait(false);
        killer.GameContext.Configuration.PlayerKillerStateDuration = TimeSpan.FromMinutes(5);

        await this._plugIn.AttackableGotKilledAsync(victim, killer).ConfigureAwait(false);

        Assert.That(killer.SelectedCharacter!.StateRemainingSeconds, Is.EqualTo(300));
    }

    /// <summary>
    /// Verifies that each further kill escalates the state by one step, up to the second stage.
    /// </summary>
    [Test]
    public async ValueTask FurtherKillsEscalateTheStateAsync()
    {
        var (killer, victim) = await CreatePlayersAsync().ConfigureAwait(false);

        await this._plugIn.AttackableGotKilledAsync(victim, killer).ConfigureAwait(false);
        await this._plugIn.AttackableGotKilledAsync(victim, killer).ConfigureAwait(false);
        Assert.That(killer.SelectedCharacter!.State, Is.EqualTo(HeroState.PlayerKiller1stStage));

        await this._plugIn.AttackableGotKilledAsync(victim, killer).ConfigureAwait(false);
        Assert.Multiple(() =>
        {
            Assert.That(killer.SelectedCharacter.State, Is.EqualTo(HeroState.PlayerKiller2ndStage));
            Assert.That(killer.SelectedCharacter.PlayerKillCount, Is.EqualTo(3));
        });
    }

    /// <summary>
    /// Verifies that kills which can't escalate the state anymore stack their duration on top of the
    /// remaining time of a second stage outlaw.
    /// </summary>
    [Test]
    public async ValueTask KillsAsSecondStageOutlawStackTheRemainingTimeAsync()
    {
        var (killer, victim) = await CreatePlayersAsync().ConfigureAwait(false);
        var character = killer.SelectedCharacter!;
        character.State = HeroState.PlayerKiller2ndStage;
        character.PlayerKillCount = 3;
        character.StateRemainingSeconds = 60;

        await this._plugIn.AttackableGotKilledAsync(victim, killer).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(character.State, Is.EqualTo(HeroState.PlayerKiller2ndStage));
            Assert.That(character.PlayerKillCount, Is.EqualTo(4));
            Assert.That(character.StateRemainingSeconds, Is.EqualTo(60 + StateDurationSeconds));
        });
    }

    /// <summary>
    /// Verifies that killing self doesn't change the state.
    /// </summary>
    [Test]
    public async ValueTask KillingSelfDoesNotChangeTheStateAsync()
    {
        var (killer, _) = await CreatePlayersAsync().ConfigureAwait(false);

        await KillAsync(killer, killer).ConfigureAwait(false);

        AssertUnchanged(killer);
    }

    /// <summary>
    /// Verifies that killing an outlaw doesn't change the state.
    /// </summary>
    [Test]
    public async ValueTask KillingAnOutlawDoesNotChangeTheStateAsync()
    {
        var (killer, victim) = await CreatePlayersAsync().ConfigureAwait(false);
        victim.SelectedCharacter!.State = HeroState.PlayerKiller1stStage;

        await KillAsync(killer, victim).ConfigureAwait(false);

        AssertUnchanged(killer);
    }

    /// <summary>
    /// Verifies that a kill during a duel doesn't change the state.
    /// </summary>
    [Test]
    public async ValueTask KillingDuringADuelDoesNotChangeTheStateAsync()
    {
        var (killer, victim) = await CreatePlayersAsync().ConfigureAwait(false);
        killer.DuelRoom = new DuelRoom(new BasicModel.DuelArea { Index = 0 }, killer, victim)
        {
            State = DuelState.DuelStarted,
        };

        await KillAsync(killer, victim).ConfigureAwait(false);

        AssertUnchanged(killer);
    }

    /// <summary>
    /// Verifies that killing a player who already left the game doesn't change the state.
    /// </summary>
    [Test]
    public async ValueTask KillingAPlayerWhoLeftTheGameDoesNotChangeTheStateAsync()
    {
        var (killer, victim) = await CreatePlayersAsync().ConfigureAwait(false);
        await victim.SetSelectedCharacterAsync(null).ConfigureAwait(false);

        await KillAsync(killer, victim).ConfigureAwait(false);

        AssertUnchanged(killer);
    }

    /// <summary>
    /// Verifies that a kill in self-defense doesn't change the state.
    /// </summary>
    [Test]
    public async ValueTask KillingInSelfDefenseDoesNotChangeTheStateAsync()
    {
        var (killer, victim) = await CreatePlayersAsync().ConfigureAwait(false);
        killer.GameContext.SelfDefenseState[(victim, killer)] = DateTime.UtcNow.AddMinutes(1);

        await KillAsync(killer, victim).ConfigureAwait(false);

        AssertUnchanged(killer);
    }

    /// <summary>
    /// Verifies that a kill which another plug-in exempts from the penalty doesn't change the state.
    /// </summary>
    [Test]
    public async ValueTask KillingAnExemptedPlayerDoesNotChangeTheStateAsync()
    {
        var (killer, victim) = await CreatePlayersAsync().ConfigureAwait(false);
        killer.GameContext.PlugInManager.RegisterPlugInAtPlugInPoint<IPlayerKillPenaltyExemptionPlugIn>(new AlwaysExemptPlugIn());

        await KillAsync(killer, victim).ConfigureAwait(false);

        AssertUnchanged(killer);
    }

    /// <summary>
    /// Verifies that killing a member of a rival guild doesn't change the state.
    /// </summary>
    [Test]
    public async ValueTask KillingARivalGuildMemberDoesNotChangeTheStateAsync()
    {
        const uint killerGuildId = 10;
        const uint victimGuildId = 20;
        var persistenceProvider = new InMemoryPersistenceContextProvider();
        var gameConfiguration = new BasicModel.GameConfiguration();
        gameConfiguration.Maps.Add(new BasicModel.GameMapDefinition());
        var mapInitializer = new MapInitializer(gameConfiguration, new NullLogger<MapInitializer>(), NullDropGenerator.Instance, null);
        var serverContext = new GameServerContext(
            new BasicModel.GameServerDefinition
            {
                GameConfiguration = gameConfiguration,
                ServerConfiguration = new BasicModel.GameServerConfiguration(),
            },
            new Mock<IGuildServer>().Object,
            new Mock<IEventPublisher>().Object,
            new Mock<ILoginServer>().Object,
            new Mock<IFriendServer>().Object,
            persistenceProvider,
            mapInitializer,
            new NullLoggerFactory(),
            new PlugInManager([], new NullLoggerFactory(), null, null),
            NullDropGenerator.Instance,
            new ConfigurationChangeMediator());
        mapInitializer.PlugInManager = serverContext.PlugInManager;
        mapInitializer.PathFinderPool = serverContext.PathFinderPool;
        var killer = await PlayerTestHelper.CreatePlayerAsync(serverContext).ConfigureAwait(false);
        var victim = await PlayerTestHelper.CreatePlayerAsync(serverContext).ConfigureAwait(false);
        killer.GuildStatus = new GuildMemberStatus(killerGuildId, GuildPosition.GuildMaster);
        victim.GuildStatus = new GuildMemberStatus(victimGuildId, GuildPosition.GuildMaster);
        serverContext.UpdateGuildHostility(killerGuildId, [killerGuildId], victimGuildId, [victimGuildId], true);

        await KillAsync(killer, victim).ConfigureAwait(false);

        AssertUnchanged(killer);
    }

    /// <summary>
    /// Verifies that a kill in a mini game which allows player killing doesn't change the state.
    /// </summary>
    [Test]
    public async ValueTask KillingInAPlayerKillingMiniGameDoesNotChangeTheStateAsync()
    {
        var (killer, victim) = await CreatePlayersAsync().ConfigureAwait(false);
        await using var miniGame = CreatePlayerKillingMiniGame(victim);
        victim.CurrentMiniGame = miniGame;

        await KillAsync(killer, victim).ConfigureAwait(false);

        AssertUnchanged(killer);
    }

    /// <summary>
    /// Verifies that a kill in a guild war doesn't change the state.
    /// </summary>
    [Test]
    public async ValueTask KillingInAGuildWarDoesNotChangeTheStateAsync()
    {
        var (killer, victim) = await CreatePlayersAsync().ConfigureAwait(false);
        var score = new GuildWarScore();
        killer.GuildWarContext = new GuildWarContext(GuildWarType.Normal, score, GuildWarTeam.First, killer)
        {
            State = GuildWarState.Started,
        };
        victim.GuildWarContext = new GuildWarContext(GuildWarType.Normal, score, GuildWarTeam.Second, null)
        {
            State = GuildWarState.Started,
        };

        await KillAsync(killer, victim).ConfigureAwait(false);

        AssertUnchanged(killer);
    }

    private static async ValueTask<(Player Killer, Player Victim)> CreatePlayersAsync()
    {
        var killer = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var victim = await PlayerTestHelper.CreatePlayerAsync(killer.GameContext).ConfigureAwait(false);
        return (killer, victim);
    }

    private static MiniGameContext CreatePlayerKillingMiniGame(Player player)
    {
        var definition = new BasicModel.MiniGameDefinition
        {
            Entrance = new BasicModel.ExitGate { Map = player.CurrentMap!.Definition },
            EnterDuration = TimeSpan.FromHours(1),
        };
        var initializer = new Mock<IMapInitializer>();
        initializer.Setup(value => value.CreateGameMap(It.IsAny<GameMapDefinition>()))
            .Returns<GameMapDefinition>(map => new GameMap(map, TimeSpan.FromMinutes(1), 16));
        return new PlayerKillingMiniGameContext(new MiniGameMapKey(0, 0, string.Empty), definition, player.GameContext, initializer.Object);
    }

    private static void AssertUnchanged(Player killer)
    {
        Assert.Multiple(() =>
        {
            Assert.That(killer.SelectedCharacter!.State, Is.EqualTo(HeroState.New));
            Assert.That(killer.SelectedCharacter.PlayerKillCount, Is.Zero);
        });
    }

    private async ValueTask KillAsync(Player killer, Player victim)
    {
        await this._plugIn.AttackableGotKilledAsync(victim, killer).ConfigureAwait(false);
    }

    /// <summary>
    /// A mini game which allows player killing.
    /// </summary>
    private sealed class PlayerKillingMiniGameContext : MiniGameContext
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="PlayerKillingMiniGameContext"/> class.
        /// </summary>
        /// <param name="key">The key of this context.</param>
        /// <param name="definition">The definition of the mini game.</param>
        /// <param name="gameContext">The game context to which this game belongs.</param>
        /// <param name="mapInitializer">The map initializer, which is used when the event starts.</param>
        public PlayerKillingMiniGameContext(MiniGameMapKey key, MiniGameDefinition definition, IGameContext gameContext, IMapInitializer mapInitializer)
            : base(key, definition, gameContext, mapInitializer)
        {
        }

        /// <inheritdoc />
        public override bool AllowPlayerKilling => true;
    }

    /// <summary>
    /// A plug-in which exempts every attack from the player killer penalty.
    /// </summary>
    [Guid("6FF72E2D-8529-4C8A-891C-11B3F5D90633")]
    private sealed class AlwaysExemptPlugIn : IPlayerKillPenaltyExemptionPlugIn
    {
        /// <inheritdoc />
        public void CheckExemption(Player attacker, Player defender, PlayerKillPenaltyExemptionArgs eventArgs)
        {
            eventArgs.IsExempted = true;
        }
    }
}
