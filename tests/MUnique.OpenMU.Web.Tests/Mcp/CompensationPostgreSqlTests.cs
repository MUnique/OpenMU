// <copyright file="CompensationPostgreSqlTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Mcp;

using Microsoft.EntityFrameworkCore;
using Moq;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Persistence.EntityFramework;
using MUnique.OpenMU.Persistence.EntityFramework.AdminAuth;

/// <summary>Verifies with a real database that overlapping campaigns can't pay twice or mix their gifts.</summary>
/// <remarks>Run alone with OPENMU_TEST_MCP_POSTGRES pointing to an empty disposable PostgreSQL database.</remarks>
[TestFixture]
[Explicit("Requires an empty disposable PostgreSQL database and a separate test process.")]
[NonParallelizable]
public sealed class CompensationPostgreSqlTests
{
    private CompensationRepository _repository = null!;

    /// <summary>Creates the tables.</summary>
    [OneTimeSetUp]
    public async Task CreateTablesAsync()
    {
        var connection = Environment.GetEnvironmentVariable("OPENMU_TEST_MCP_POSTGRES");
        Assert.That(connection, Is.Not.Null.And.Not.Empty, "Set OPENMU_TEST_MCP_POSTGRES to an empty disposable database.");
        ConnectionConfigurator.Initialize(new PostgreSqlTestDatabaseSettings(connection!));
        await using var context = new AdminPanelContext();
        await context.Database.MigrateAsync().ConfigureAwait(false);
        var users = new Mock<IAdminUserRepository>();
        users.Setup(u => u.EnsureStorageAsync(It.IsAny<System.Threading.CancellationToken>())).ReturnsAsync(true);
        this._repository = new CompensationRepository(users.Object);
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
