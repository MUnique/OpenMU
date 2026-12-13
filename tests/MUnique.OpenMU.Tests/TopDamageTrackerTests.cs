// <copyright file="TopDamageTrackerTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Pathfinding;

/// <summary>
/// Tests the <see cref="TopDamageTracker"/>: who gets the credit for a kill by damage.
/// </summary>
[TestFixture]
public class TopDamageTrackerTests
{
    private ManualTimeProvider _clock = null!;
    private TopDamageTracker _tracker = null!;
    private IAttackable _target = null!;
    private GameMap _map = null!;
    private IGameContext _gameContext = null!;

    /// <summary>
    /// Creates a tracked target at 100/100 of a map.
    /// </summary>
    /// <returns>The task.</returns>
    [SetUp]
    public async Task SetUpAsync()
    {
        var first = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        this._gameContext = first.GameContext;
        this._map = first.CurrentMap!;
        this._clock = new ManualTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        this._tracker = new TopDamageTracker(new TopDamageSettings(), this._clock);
        var attributes = new Mock<IAttributeSystem>();
        attributes.Setup(a => a[Stats.MaximumHealth]).Returns(10_000);
        var target = new Mock<IAttackable>();
        target.Setup(t => t.CurrentMap).Returns(() => this._map);
        target.Setup(t => t.Position).Returns(new Point(100, 100));
        target.Setup(t => t.Attributes).Returns(attributes.Object);
        this._target = target.Object;
        this._tracker.Track(this._target);
    }

    /// <summary>
    /// Tests that the highest total damage wins, not the last hit, and that an untracked target remembers nothing.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task HighestTotalWinsNotLastHitAsync()
    {
        var a = await this.CreatePlayerAsync(100, 101).ConfigureAwait(false);
        var b = await this.CreatePlayerAsync(101, 100).ConfigureAwait(false);

        this._tracker.AddHit(this._target, a, 300);
        this._tracker.AddHit(this._target, b, 200);
        this._tracker.AddHit(this._target, b, 50);

        Assert.That(this._tracker.GetTopDamagePlayer(this._target), Is.SameAs(a));

        var untracked = new Mock<IAttackable>().Object;
        this._tracker.AddHit(untracked, b, 1000);
        Assert.That(this._tracker.GetTopDamagePlayer(untracked), Is.Null);
    }

    /// <summary>
    /// Tests that on a tie the attacker who was recorded first stays the winner.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task TieKeepsTheFirstAsync()
    {
        var a = await this.CreatePlayerAsync(100, 101).ConfigureAwait(false);
        var b = await this.CreatePlayerAsync(101, 100).ConfigureAwait(false);

        this._tracker.AddHit(this._target, a, 100);
        this._tracker.AddHit(this._target, b, 100);

        Assert.That(this._tracker.GetTopDamagePlayer(this._target), Is.SameAs(a));
    }

    /// <summary>
    /// Tests that a party counts with the sum of its members' damage and is represented by its own top damager.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task PartyIsPooledAndRepresentedByItsTopDamagerAsync()
    {
        var solo = await this.CreatePlayerAsync(100, 101).ConfigureAwait(false);
        var member1 = await this.CreatePlayerAsync(101, 100).ConfigureAwait(false);
        var member2 = await this.CreatePlayerAsync(101, 101).ConfigureAwait(false);
        var party = new Party(new PartyManager(5, new NullLogger<Party>()), 5, new NullLogger<Party>());
        await party.AddAsync(member1).ConfigureAwait(false);
        await party.AddAsync(member2).ConfigureAwait(false);

        this._tracker.AddHit(this._target, solo, 500);
        this._tracker.AddHit(this._target, member1, 200);
        this._tracker.AddHit(this._target, member2, 400);

        Assert.That(this._tracker.GetTopDamagePlayer(this._target), Is.SameAs(member2), "600 of the party beat 500");

        this._tracker.Settings = new TopDamageSettings { IsPartyPooled = false };
        Assert.That(this._tracker.GetTopDamagePlayer(this._target), Is.SameAs(solo), "without pooling, 500 beat 400");
    }

    /// <summary>
    /// Tests that an attacker farther than 20 cells (truncated euclidean distance) or on another map doesn't count.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task AttackerBeyondTwentyCellsDoesNotCountAsync()
    {
        var near = await this.CreatePlayerAsync(100, 101).ConfigureAwait(false);
        var edge = await this.CreatePlayerAsync(114, 114).ConfigureAwait(false); // 19.8 -> 19
        var far = await this.CreatePlayerAsync(115, 115).ConfigureAwait(false); // 21.2 -> 21

        this._tracker.AddHit(this._target, near, 100);
        this._tracker.AddHit(this._target, far, 1000);
        Assert.That(this._tracker.GetTopDamagePlayer(this._target), Is.SameAs(near));

        this._tracker.AddHit(this._target, edge, 500);
        Assert.That(this._tracker.GetTopDamagePlayer(this._target), Is.SameAs(edge));

        this._gameContext.Configuration.Maps.Add(new MUnique.OpenMU.Persistence.BasicModel.GameMapDefinition { Number = 1, TerrainData = new byte[ushort.MaxValue + 3] });
        var otherMap = (await this._gameContext.GetMapAsync(1).ConfigureAwait(false))!;
        edge.SetCurrentMapSilently(otherMap);
        Assert.That(this._tracker.GetTopDamagePlayer(this._target), Is.SameAs(near), "on another map");
    }

    /// <summary>
    /// Tests that an attacker whose last hit is older than 30 seconds doesn't count, and counts again after a new hit.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task LastHitOlderThanThirtySecondsDoesNotCountAsync()
    {
        var early = await this.CreatePlayerAsync(100, 101).ConfigureAwait(false);
        var late = await this.CreatePlayerAsync(101, 100).ConfigureAwait(false);

        this._tracker.AddHit(this._target, early, 1000);
        this._clock.Advance(TimeSpan.FromSeconds(30));
        this._tracker.AddHit(this._target, late, 10);
        Assert.That(this._tracker.GetTopDamagePlayer(this._target), Is.SameAs(early), "exactly 30 s still counts");

        this._clock.Advance(TimeSpan.FromMilliseconds(1));
        Assert.That(this._tracker.GetTopDamagePlayer(this._target), Is.SameAs(late));

        this._tracker.AddHit(this._target, early, 1);
        Assert.That(this._tracker.GetTopDamagePlayer(this._target), Is.SameAs(early), "the total stays, the last hit is new");
    }

    /// <summary>
    /// Tests that an attacker who went offline doesn't count.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task OfflineAttackerDoesNotCountAsync()
    {
        var offline = await this.CreatePlayerAsync(100, 101).ConfigureAwait(false);
        var online = await this.CreatePlayerAsync(101, 100).ConfigureAwait(false);

        this._tracker.AddHit(this._target, offline, 1000);
        this._tracker.AddHit(this._target, online, 10);
        await offline.PlayerState.TryAdvanceToAsync(PlayerState.Disconnected).ConfigureAwait(false);

        Assert.That(this._tracker.GetTopDamagePlayer(this._target), Is.SameAs(online));
    }

    /// <summary>
    /// Tests the 40 entries: a 41st attacker is only recorded when an entry no longer counts, which is then freed.
    /// The damage of an entry is capped at the maximum health of the target.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task FullListFreesEntriesWhichNoLongerCountAsync()
    {
        var players = new List<Player>();
        for (var i = 0; i < 41; i++)
        {
            players.Add(await this.CreatePlayerAsync(100, 101).ConfigureAwait(false));
        }

        for (var i = 0; i < 40; i++)
        {
            this._tracker.AddHit(this._target, players[i], 10);
        }

        this._tracker.AddHit(this._target, players[40], 50_000);
        Assert.That(this._tracker.GetTopDamagePlayer(this._target), Is.SameAs(players[0]), "the 41st isn't recorded while all 40 count");

        await players[5].PlayerState.TryAdvanceToAsync(PlayerState.Disconnected).ConfigureAwait(false);
        this._tracker.AddHit(this._target, players[40], 50_000);
        this._tracker.AddHit(this._target, players[0], 9_980);
        Assert.That(this._tracker.GetTopDamagePlayer(this._target), Is.SameAs(players[40]), "50,000 is capped at 10,000, which beats 9,990");
    }

    /// <summary>
    /// Tests that an untracked or cleared target forgets its attackers.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task UntrackAndClearForgetAsync()
    {
        var a = await this.CreatePlayerAsync(100, 101).ConfigureAwait(false);
        this._tracker.AddHit(this._target, a, 100);
        Assert.That(this._tracker.IsEmpty, Is.False);

        this._tracker.Untrack(this._target);
        Assert.That(this._tracker.GetTopDamagePlayer(this._target), Is.Null);
        Assert.That(this._tracker.IsEmpty, Is.True);

        this._tracker.Track(this._target);
        this._tracker.AddHit(this._target, a, 100);
        this._tracker.Clear();
        Assert.That(this._tracker.IsEmpty, Is.True);
    }

    private async ValueTask<Player> CreatePlayerAsync(byte x, byte y)
    {
        var player = await PlayerTestHelper.CreatePlayerAsync(this._gameContext).ConfigureAwait(false);
        player.Position = new Point(x, y);
        player.SetCurrentMapSilently(this._map);
        return player;
    }

    private sealed class ManualTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        private DateTimeOffset _utcNow = utcNow;

        public override DateTimeOffset GetUtcNow() => this._utcNow;

        public void Advance(TimeSpan timeSpan) => this._utcNow += timeSpan;
    }
}
