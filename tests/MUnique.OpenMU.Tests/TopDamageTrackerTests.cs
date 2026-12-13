// <copyright file="TopDamageTrackerTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.Pathfinding;

/// <summary>
/// Tests the <see cref="TopDamageTracker"/>: who dealt the most damage to a monster.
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
        this._target = this.CreateTarget();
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

        var untracked = this.CreateTarget();
        this._tracker.AddHit(untracked, b, 1000);
        Assert.That(this._tracker.GetTopDamagePlayer(untracked), Is.Null);
        Assert.That(this._tracker.GetDamage(untracked, b), Is.Zero);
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
    /// Tests that the damage of a pet or another player surrogate is credited to its owner.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task SurrogateDamageIsCreditedToItsOwnerAsync()
    {
        var owner = await this.CreatePlayerAsync(100, 101).ConfigureAwait(false);
        var surrogate = new Mock<IAttacker>();
        surrogate.As<IPlayerSurrogate>().Setup(s => s.Owner).Returns(owner);

        this._tracker.AddHit(this._target, surrogate.Object, 100);

        Assert.That(this._tracker.GetTopDamagePlayer(this._target), Is.SameAs(owner));
        Assert.That(this._tracker.GetDamage(this._target, owner), Is.EqualTo(100));
    }

    /// <summary>
    /// Tests that the damage of a summoned monster is credited to its summoner, together with the summoner's own damage.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task SummonDamageIsCreditedToItsSummonerAsync()
    {
        var summoner = await this.CreatePlayerAsync(100, 101).ConfigureAwait(false);
        var other = await this.CreatePlayerAsync(101, 100).ConfigureAwait(false);
        var summon = new Mock<IAttacker>();
        summon.As<ISummonable>().Setup(s => s.SummonedBy).Returns(summoner);

        this._tracker.AddHit(this._target, other, 150);
        this._tracker.AddHit(this._target, summoner, 100);
        this._tracker.AddHit(this._target, summon.Object, 100);

        Assert.That(this._tracker.GetTopDamagePlayer(this._target), Is.SameAs(summoner));
        Assert.That(this._tracker.GetDamage(this._target, summoner), Is.EqualTo(200));
    }

    /// <summary>
    /// Tests that tracking a target which is already tracked starts it fresh, e.g. for a monster which respawned.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task TrackAgainStartsFreshAsync()
    {
        var before = await this.CreatePlayerAsync(100, 101).ConfigureAwait(false);
        var after = await this.CreatePlayerAsync(101, 100).ConfigureAwait(false);
        this._tracker.AddHit(this._target, before, 1000);

        this._tracker.Track(this._target);
        this._tracker.AddHit(this._target, after, 10);

        Assert.That(this._tracker.GetDamage(this._target, before), Is.Zero);
        Assert.That(this._tracker.GetTopDamagePlayer(this._target), Is.SameAs(after));
    }

    /// <summary>
    /// Tests that <see cref="TopDamageTracker.TryTrack"/> keeps the damage of a target which is already tracked.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task TryTrackKeepsATrackedTargetAsync()
    {
        var a = await this.CreatePlayerAsync(100, 101).ConfigureAwait(false);
        this._tracker.AddHit(this._target, a, 100);

        Assert.That(this._tracker.TryTrack(this._target), Is.False);
        Assert.That(this._tracker.GetDamage(this._target, a), Is.EqualTo(100));

        var other = this.CreateTarget();
        Assert.That(this._tracker.TryTrack(other), Is.True);
        this._tracker.AddHit(other, a, 5);
        Assert.That(this._tracker.GetDamage(other, a), Is.EqualTo(5));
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
        await CreatePartyAsync(member1, member2).ConfigureAwait(false);

        this._tracker.AddHit(this._target, solo, 500);
        this._tracker.AddHit(this._target, member1, 200);
        this._tracker.AddHit(this._target, member2, 400);

        Assert.That(this._tracker.GetTopDamagePlayer(this._target), Is.SameAs(member2), "600 of the party beat 500");

        this._tracker.Settings = new TopDamageSettings { IsPartyPooled = false };
        Assert.That(this._tracker.GetTopDamagePlayer(this._target), Is.SameAs(solo), "without pooling, 500 beat 400");
    }

    /// <summary>
    /// Tests that a party member whose entry doesn't count is left out of the party's sum.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task PartyMemberWhoDoesNotCountIsLeftOutOfThePoolAsync()
    {
        var solo = await this.CreatePlayerAsync(100, 101).ConfigureAwait(false);
        var member1 = await this.CreatePlayerAsync(101, 100).ConfigureAwait(false);
        var member2 = await this.CreatePlayerAsync(101, 101).ConfigureAwait(false);
        await CreatePartyAsync(member1, member2).ConfigureAwait(false);

        this._tracker.AddHit(this._target, solo, 500);
        this._tracker.AddHit(this._target, member1, 200);
        this._tracker.AddHit(this._target, member2, 400);
        member1.Position = new Point(130, 130);

        Assert.That(this._tracker.GetTopDamagePlayer(this._target), Is.SameAs(solo), "400 of the counting member don't beat 500");
    }

    /// <summary>
    /// Tests that a player who left the party is scored alone, and the party without them.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task PlayerWhoLeftThePartyIsScoredAloneAsync()
    {
        var solo = await this.CreatePlayerAsync(100, 101).ConfigureAwait(false);
        var member1 = await this.CreatePlayerAsync(101, 100).ConfigureAwait(false);
        var member2 = await this.CreatePlayerAsync(101, 101).ConfigureAwait(false);
        var leaver = await this.CreatePlayerAsync(99, 100).ConfigureAwait(false);
        var party = await CreatePartyAsync(member1, member2, leaver).ConfigureAwait(false);

        this._tracker.AddHit(this._target, solo, 500);
        this._tracker.AddHit(this._target, member1, 200);
        this._tracker.AddHit(this._target, member2, 100);
        this._tracker.AddHit(this._target, leaver, 400);
        Assert.That(this._tracker.GetTopDamagePlayer(this._target), Is.SameAs(leaver), "700 of the party, represented by 400");

        await party.KickMySelfAsync(leaver).ConfigureAwait(false);
        Assert.That(leaver.Party, Is.Null);
        Assert.That(this._tracker.GetTopDamagePlayer(this._target), Is.SameAs(solo), "500 beat 400 alone and 300 of the party");
    }

    /// <summary>
    /// Tests that the distance is the euclidean distance rounded down: a circle of 20 cells, not a square.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task AttackerBeyondTwentyCellsDoesNotCountAsync()
    {
        var near = await this.CreatePlayerAsync(100, 101).ConfigureAwait(false);
        var edge = await this.CreatePlayerAsync(113, 116).ConfigureAwait(false); // 20.6 -> 20
        var corner = await this.CreatePlayerAsync(115, 115).ConfigureAwait(false); // 21.2 -> 21, inside a square of 20

        this._tracker.AddHit(this._target, near, 100);
        this._tracker.AddHit(this._target, corner, 1000);
        Assert.That(this._tracker.GetTopDamagePlayer(this._target), Is.SameAs(near));

        this._tracker.AddHit(this._target, edge, 500);
        Assert.That(this._tracker.GetTopDamagePlayer(this._target), Is.SameAs(edge), "20.6 cells are rounded down to 20");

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
    /// Tests the 40 entries: a 41st attacker is only recorded when an entry no longer counts, which is then freed for good,
    /// even if it would count again later.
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

        this._tracker.AddHit(this._target, players[0], 1000);
        for (var i = 1; i < 40; i++)
        {
            this._tracker.AddHit(this._target, players[i], 10);
        }

        this._tracker.AddHit(this._target, players[40], 500);
        Assert.That(this._tracker.GetDamage(this._target, players[40]), Is.Zero, "the 41st isn't recorded while all 40 count");

        players[0].Position = new Point(130, 130);
        this._tracker.AddHit(this._target, players[40], 500);
        players[0].Position = new Point(100, 101);

        Assert.That(this._tracker.GetDamage(this._target, players[0]), Is.Zero, "the entry which didn't count was freed");
        Assert.That(this._tracker.GetDamage(this._target, players[1]), Is.EqualTo(10), "the counting entries are kept");
        Assert.That(this._tracker.GetDamage(this._target, players[40]), Is.EqualTo(500));
        Assert.That(this._tracker.GetTopDamagePlayer(this._target), Is.SameAs(players[40]));
    }

    /// <summary>
    /// Tests that the total of an entry, including the killing blow, is capped at the maximum health of the target.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task TotalIsCappedAtTheMaximumHealthAsync()
    {
        var a = await this.CreatePlayerAsync(100, 101).ConfigureAwait(false);
        var b = await this.CreatePlayerAsync(101, 100).ConfigureAwait(false);

        this._tracker.AddHit(this._target, a, 9_990);
        this._tracker.AddHit(this._target, b, 50_000);

        Assert.That(this._tracker.GetDamage(this._target, b), Is.EqualTo(10_000));
        Assert.That(this._tracker.GetTopDamagePlayer(this._target), Is.SameAs(b), "10,000 beat 9,990");
    }

    /// <summary>
    /// Tests that hits which arrive in parallel from many players are all added, and capped.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task ParallelHitsAreAllAddedAsync()
    {
        const int playerCount = 20;
        const int hitsPerPlayer = 200;
        var players = new List<Player>();
        for (var i = 0; i < playerCount; i++)
        {
            players.Add(await this.CreatePlayerAsync(100, 101).ConfigureAwait(false));
        }

        // The first player hits harder, so its total reaches the cap of 10,000.
        Parallel.For(0, playerCount * hitsPerPlayer, i =>
        {
            var player = players[i % playerCount];
            this._tracker.AddHit(this._target, player, player == players[0] ? 100u : 1u);
        });

        Assert.That(this._tracker.GetDamage(this._target, players[0]), Is.EqualTo(10_000));
        for (var i = 1; i < playerCount; i++)
        {
            Assert.That(this._tracker.GetDamage(this._target, players[i]), Is.EqualTo(hitsPerPlayer), $"player {i}");
        }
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
        Assert.That(this._tracker.GetTopDamagePlayer(this._target), Is.SameAs(a));

        this._tracker.Untrack(this._target);
        Assert.That(this._tracker.GetTopDamagePlayer(this._target), Is.Null);
        this._tracker.AddHit(this._target, a, 100);
        Assert.That(this._tracker.GetDamage(this._target, a), Is.Zero);

        this._tracker.Track(this._target);
        this._tracker.AddHit(this._target, a, 100);
        this._tracker.Clear();
        Assert.That(this._tracker.GetTopDamagePlayer(this._target), Is.Null);
    }

    private static async ValueTask<Party> CreatePartyAsync(params Player[] members)
    {
        var party = new Party(new PartyManager(5, new NullLogger<Party>()), 5, new NullLogger<Party>());
        foreach (var member in members)
        {
            await party.AddAsync(member).ConfigureAwait(false);
        }

        return party;
    }

    private IAttackable CreateTarget()
    {
        var attributes = new Mock<IAttributeSystem>();
        attributes.Setup(a => a[Stats.MaximumHealth]).Returns(10_000);
        var target = new Mock<IAttackable>();
        target.Setup(t => t.CurrentMap).Returns(() => this._map);
        target.Setup(t => t.Position).Returns(new Point(100, 100));
        target.Setup(t => t.Attributes).Returns(attributes.Object);
        return target.Object;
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
