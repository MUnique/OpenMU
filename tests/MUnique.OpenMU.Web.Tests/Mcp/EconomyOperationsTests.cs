// <copyright file="EconomyOperationsTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Mcp;

using System.Threading;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.Economy;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.Web.AdminPanel.Mcp;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.AdminPanel.Operations.Economy;

/// <summary>Verifies how the reports about the money and items of all players evaluate the stored items.</summary>
[TestFixture]
public sealed class EconomyOperationsTests
{
    private static readonly UnreadableItems NoUnreadable = new(0, 0, 0);

    private InMemoryPersistenceContextProvider _persistence = null!;
    private GameConfiguration _configuration = null!;
    private Mock<IEconomyRepository> _repository = null!;
    private List<EconomySample> _samples = null!;
    private EconomyCounter _counter = null!;
    private EconomyOperations _operations = null!;
    private DateTimeOffset _now;

    /// <summary>Creates the configuration once.</summary>
    [OneTimeSetUp]
    public async Task CreateDataAsync()
    {
        this._persistence = new InMemoryPersistenceContextProvider();
        await new MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix.DataInitialization(this._persistence, NullLoggerFactory.Instance).CreateInitialDataAsync(1, false).ConfigureAwait(false);
        using var context = this._persistence.CreateNewContext();
        this._configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();
    }

    /// <summary>Creates the operations.</summary>
    [SetUp]
    public void SetUp()
    {
        this._now = new DateTimeOffset(2026, 5, 20, 23, 30, 0, TimeSpan.Zero);
        this._samples = [];
        this._repository = new Mock<IEconomyRepository>();
        this._repository.Setup(r => r.SaveSampleAsync(It.IsAny<EconomySample>(), It.IsAny<CancellationToken>()))
            .Returns((EconomySample sample, CancellationToken _) =>
            {
                this._samples.Add(sample);
                return ValueTask.CompletedTask;
            });
        this._repository.Setup(r => r.GetSamplesAsync(It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .Returns((DateOnly from, CancellationToken _) => ValueTask.FromResult<IReadOnlyList<EconomySample>>(this._samples.Where(sample => sample.Date >= from).ToList()));
        var source = new Mock<IDataSource<GameConfiguration>>();
        source.Setup(s => s.GetOwnerAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(this._configuration);
        var time = new Mock<TimeProvider>();
        time.Setup(t => t.GetUtcNow()).Returns(() => this._now);
        this._counter = new EconomyCounter(source.Object, this._persistence, this._repository.Object, new EconomyCensusCache(), time.Object);
        this._operations = new EconomyOperations(this._counter, this._repository.Object, source.Object, this._persistence, new DuplicateScanCache(time.Object), AdminOperationTestServices.CreateExecutor(), time.Object);
    }

    /// <summary>Packed jewels count with the number of their pieces, and jewels which nobody has are listed as well.</summary>
    [Test]
    public async Task PackedJewelsCountAsPiecesAsync()
    {
        this.SetupCount(new ItemAmount(this.GetItem(14, 13).GetId(), 0, 7, 7), new ItemAmount(this.GetItem(12, 30).GetId(), 0, 2, 2), new ItemAmount(this.GetItem(12, 30).GetId(), 2, 1, 1));
        var census = await this._operations.GetCensusAsync(false, default).ConfigureAwait(false);
        Assert.That(census.Jewels[0], Is.EqualTo(new JewelAmount(14, 13, "Jewel of Bless", 7 + (2 * 10) + 30)));
        Assert.That(census.Jewels.Single(jewel => (jewel.Group, jewel.Number) == (12, 15)).Pieces, Is.Zero);
        Assert.That((census.InventoryZen, census.VaultZen), Is.EqualTo((3_000_000_000L, 5L)));
    }

    /// <summary>A count is returned for an hour, unless a new one is requested. Simultaneous requests share one count.</summary>
    [Test]
    public async Task CountIsKeptForAnHourAsync()
    {
        this.SetupCount();
        var first = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => this._operations.GetCensusAsync(false, default).AsTask())).ConfigureAwait(false);
        Assert.That(first.Distinct().Count(), Is.EqualTo(1));
        this._now = this._now.AddMinutes(59);
        Assert.That(await this._operations.GetCensusAsync(false, default).ConfigureAwait(false), Is.SameAs(first[0]));
        Assert.That((await this._operations.GetCensusAsync(true, default).ConfigureAwait(false)).CountedAt, Is.EqualTo(this._now.UtcDateTime));
        this._now = this._now.AddMinutes(61);
        Assert.That((await this._operations.GetCensusAsync(false, default).ConfigureAwait(false)).CountedAt, Is.EqualTo(this._now.UtcDateTime));
        this._repository.Verify(r => r.CountAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()), Times.Exactly(3));
    }

    /// <summary>Requesting new counts again and again doesn't keep the database busy.</summary>
    [Test]
    public async Task RefreshIsLimitedAsync()
    {
        this.SetupCount();
        var first = await this._operations.GetCensusAsync(true, default).ConfigureAwait(false);
        this._now = this._now.AddMinutes(4);
        Assert.That(await this._operations.GetCensusAsync(true, default).ConfigureAwait(false), Is.SameAs(first));
        this._now = this._now.AddMinutes(2);
        Assert.That(await this._operations.GetCensusAsync(true, default).ConfigureAwait(false), Is.Not.SameAs(first));
    }

    /// <summary>The pages of the duplicates come from one search, which is kept for a few minutes.</summary>
    [Test]
    public async Task PagesOfDuplicatesShareOneSearchAsync()
    {
        var sword = this.GetItem(0, 3).GetId();
        var groups = Enumerable.Range(1, 5)
            .Select(level => new IdenticalItems([new StoredItem(Guid.NewGuid(), sword, "test1", "Hero", ItemPlace.Inventory, 12, (byte)level, 20, false, 0, [], [])], 2))
            .ToList();
        this._repository.Setup(r => r.FindDuplicatesAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DuplicateScan([], 0, groups, 5, NoUnreadable));

        var first = await this._operations.FindDuplicatesAsync(4, 0, 2, default).ConfigureAwait(false);
        this._now = this._now.AddMinutes(4);
        var last = await this._operations.FindDuplicatesAsync(4, 4, 2, default).ConfigureAwait(false);
        Assert.That((first.Identical.Count, last.Identical.Count, last.IdenticalTotal), Is.EqualTo((2, 1, 5)));
        Assert.That(last.Identical[0].Items[0].Description.Name, Is.EqualTo("Katache+5"));
        this._repository.Verify(r => r.FindDuplicatesAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<Guid>(), 4, 0, 500, It.IsAny<CancellationToken>()), Times.Once);

        this._now = this._now.AddMinutes(2);
        await this._operations.FindDuplicatesAsync(4, 0, 2, default).ConfigureAwait(false);
        this._repository.Verify(r => r.FindDuplicatesAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<Guid>(), 4, 0, 500, It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    /// <summary>The tools never return more than 100 items at once, but all groups are reachable.</summary>
    [Test]
    public async Task ToolLimitsItemsOfDuplicatesAsync()
    {
        var sword = this.GetItem(0, 3).GetId();
        List<StoredItem> CreateItems(int count) => Enumerable.Range(0, count).Select(_ => new StoredItem(Guid.NewGuid(), sword, "test1", "Hero", ItemPlace.Inventory, 12, 1, 20, false, 0, [], [])).ToList();
        var groups = Enumerable.Range(0, 7).Select(_ => new IdenticalItems(CreateItems(20), 30)).ToList();
        this._repository.Setup(r => r.FindDuplicatesAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DuplicateScan(CreateItems(100), 120, groups, 7, NoUnreadable));

        var found = 0;
        int? offset = 0;
        while (offset is { } current)
        {
            var result = await EconomyReadTools.EconomyDuplicatesAsync(this._operations, default, 1, current, 100).ConfigureAwait(false);
            var page = result["items"]!.AsArray();
            Assert.That(page.Sum(group => group!["items"]!.AsArray().Count) + result["inSeveralPlaces"]!.AsArray().Count, Is.LessThanOrEqualTo(100));
            Assert.That((int)result["inSeveralPlacesTotal"]!, Is.EqualTo(120));
            found += page.Count;
            offset = (int?)result["nextOffset"];
        }

        Assert.That(found, Is.EqualTo(7));
    }

    /// <summary>The tool returns the samples in pages.</summary>
    [Test]
    public async Task ToolPagesTrendAsync()
    {
        var today = DateOnly.FromDateTime(this._now.UtcDateTime);
        this._samples.AddRange(Enumerable.Range(0, 150).Select(day => new EconomySample { Date = today.AddDays(day - 149), JewelsJson = "{}" }));
        var first = await EconomyReadTools.EconomyTrendAsync(this._operations, default, 366).ConfigureAwait(false);
        var second = await EconomyReadTools.EconomyTrendAsync(this._operations, default, 366, 100).ConfigureAwait(false);
        Assert.That((first["items"]!.AsArray().Count, second["items"]!.AsArray().Count, (int)first["total"]!), Is.EqualTo((100, 50, 150)));
    }

    /// <summary>There is one sample a day, which is used for the trend.</summary>
    [Test]
    public async Task OneSampleIsTakenEachDayAsync()
    {
        this.SetupCount(new ItemAmount(this.GetItem(14, 13).GetId(), 0, 7, 7));
        Assert.That(await this._counter.TakeDailySampleAsync(default).ConfigureAwait(false), Is.True);
        Assert.That(await this._counter.TakeDailySampleAsync(default).ConfigureAwait(false), Is.False);
        this._now = this._now.AddHours(1);
        Assert.That(await this._counter.TakeDailySampleAsync(default).ConfigureAwait(false), Is.True);

        var trend = await this._operations.GetTrendAsync(2, default).ConfigureAwait(false);
        Assert.That(trend.Select(point => (point.Date, point.InventoryZen, point.Jewels["14-13"])), Is.EqualTo(new[]
        {
            (new DateOnly(2026, 5, 20), 3_000_000_000L, 7L),
            (new DateOnly(2026, 5, 21), 3_000_000_000L, 7L),
        }));
        Assert.That(await this._operations.GetTrendAsync(1, default).ConfigureAwait(false), Has.Count.EqualTo(1));
        Assert.That(async () => await this._operations.GetTrendAsync(0, default).ConfigureAwait(false), Throws.InstanceOf<AdminOperationException>());
    }

    /// <summary>The options of an item are described with the names of the configuration. Unknown ones are left out.</summary>
    [Test]
    public async Task ItemsAreDescribedAsync()
    {
        var sword = this.GetItem(0, 3);
        var luck = sword.PossibleItemOptions.SelectMany(options => options.PossibleOptions).First(option => option.OptionType == ItemOptionTypes.Luck);
        var stored = new StoredItem(Guid.NewGuid(), sword.GetId(), "test1", "Hero", ItemPlace.Inventory, 12, 9, 20, true, 0, [new StoredItemOption(luck.GetId(), 0, 0), new StoredItemOption(Guid.NewGuid(), 0, 0)], []);
        this._repository.Setup(r => r.FindItemsAsync(sword.GetId(), 5, 0, 50, It.IsAny<CancellationToken>())).ReturnsAsync(new StoredItemPage([stored], 1, 20));
        var holders = await this._operations.FindHoldersAsync(0, 3, 5, 0, 50, default).ConfigureAwait(false);
        var item = holders.Items.Single();
        Assert.That(item.Description.Name, Is.EqualTo("Katache+9"));
        Assert.That(item.Description.Options, Has.Some.Contains("Luck"));
        Assert.That((item.CharacterName, item.Pieces, holders.Pieces), Is.EqualTo(("Hero", (int?)null, (long?)null)));
        Assert.That(async () => await this._operations.FindHoldersAsync(0, 999, 0, 0, 50, default).ConfigureAwait(false), Throws.InstanceOf<AdminOperationException>());
    }

    /// <summary>The pieces of stackable items are counted.</summary>
    [Test]
    public async Task PiecesOfStackableItemsAreCountedAsync()
    {
        var potion = this.GetItem(14, 3);
        var stored = new StoredItem(Guid.NewGuid(), potion.GetId(), "test1", null, ItemPlace.Vault, 0, 0, 3, false, 0, [], []);
        this._repository.Setup(r => r.FindItemsAsync(potion.GetId(), 0, 0, 50, It.IsAny<CancellationToken>())).ReturnsAsync(new StoredItemPage([stored], 80, 200));
        var holders = await this._operations.FindHoldersAsync(14, 3, 0, 0, 50, default).ConfigureAwait(false);
        Assert.That((holders.Items.Single().Pieces, holders.Total, holders.Pieces), Is.EqualTo(((int?)3, 80, (long?)200)));
    }

    private ItemDefinition GetItem(byte group, short number) => this._configuration.Items.Single(item => item.Group == group && item.Number == number);

    private void SetupCount(params ItemAmount[] amounts)
        => this._repository.Setup(r => r.CountAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyCollection<Guid> ids, CancellationToken _) => new EconomyCount(3_000_000_000, 5, 1, 1, amounts.Where(amount => ids.Contains(amount.DefinitionId)).ToList(), NoUnreadable));
}
