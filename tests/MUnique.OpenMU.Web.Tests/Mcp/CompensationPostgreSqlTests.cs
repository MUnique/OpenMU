// <copyright file="CompensationPostgreSqlTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Mcp;

using Moq;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Persistence.EntityFramework;
using MUnique.OpenMU.Persistence.EntityFramework.AdminAuth;
using MUnique.OpenMU.Tests.PostgreSql;

/// <summary>Verifies with a real database that overlapping campaigns can't pay twice or mix their gifts.</summary>
[TestFixture]
[NonParallelizable]
public sealed class CompensationPostgreSqlTests
{
    private PostgreSqlTestDatabase? _database;
    private CompensationRepository _repository = null!;

    /// <summary>Creates the tables.</summary>
    [OneTimeSetUp]
    public async Task CreateTablesAsync()
    {
        this._database = await PostgreSqlTestDatabase.CreateAsync().ConfigureAwait(false);
        var users = new Mock<IAdminUserRepository>();
        users.Setup(u => u.EnsureStorageAsync(It.IsAny<System.Threading.CancellationToken>())).ReturnsAsync(true);
        this._repository = new CompensationRepository(users.Object);
    }

    /// <summary>Drops the database.</summary>
    [OneTimeTearDown]
    public async Task DropDatabaseAsync()
    {
        if (this._database is { } database)
        {
            await database.DisposeAsync().ConfigureAwait(false);
        }
    }

    /// <summary>When two campaigns with the same name and different gifts overlap, only one of them gets reservations.</summary>
    [Test]
    public async Task OverlappingCampaignsKeepOneGiftAsync()
    {
        for (var round = 0; round < 10; round++)
        {
            var campaign = $"overlap {round}";
            await Task.WhenAll(Enumerable.Range(0, 20).Select(i => Task.Run(async () => await this._repository.TryReserveAsync(Create(campaign, Guid.NewGuid(), $"{i % 2}")).ConfigureAwait(false)))).ConfigureAwait(false);
            var stored = await this._repository.GetDeliveriesAsync(campaign).ConfigureAwait(false);
            Assert.That(stored, Has.Count.EqualTo(10));
            Assert.That(stored.Select(delivery => delivery.GiftJson).Distinct().ToList(), Has.Count.EqualTo(1));
        }
    }

    /// <summary>A recipient is only reserved once, until the delivery failed.</summary>
    [Test]
    public async Task RecipientIsReservedOnceAsync()
    {
        var recipient = Guid.NewGuid();
        var results = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => Task.Run(async () => await this._repository.TryReserveAsync(Create("once", recipient, "gift")).ConfigureAwait(false)))).ConfigureAwait(false);
        var id = results.Single(result => result.DeliveryId is not null).DeliveryId!.Value;

        await this._repository.CompleteAsync(id, CompensationOutcome.Failed, "refused").ConfigureAwait(false);
        Assert.That((await this._repository.TryReserveAsync(Create("once", recipient, "other gift")).ConfigureAwait(false)).HasOtherGift, Is.True);
        Assert.That((await this._repository.TryReserveAsync(Create("once", recipient, "gift")).ConfigureAwait(false)).DeliveryId, Is.EqualTo(id));
        Assert.That((await this._repository.TryReserveAsync(Create("once", recipient, "gift")).ConfigureAwait(false)).DeliveryId, Is.Null);
    }

    private static CompensationDelivery Create(string campaign, Guid recipient, string gift) => new()
    {
        Id = Guid.NewGuid(),
        Campaign = campaign,
        CampaignKey = CompensationDelivery.GetCampaignKey(campaign),
        RecipientId = recipient,
        RecipientName = "Hero",
        GiftJson = gift,
        SentBy = "test-admin",
        StartedAt = DateTime.UtcNow,
    };
}
