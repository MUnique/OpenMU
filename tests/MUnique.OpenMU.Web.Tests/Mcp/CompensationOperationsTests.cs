// <copyright file="CompensationOperationsTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Mcp;

using System.Threading;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic.Inbox;
using MUnique.OpenMU.GameLogic.PlugIns.ChatCommands;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.PlugIns;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.AdminPanel.Operations.Characters;
using MUnique.OpenMU.Web.AdminPanel.Operations.Compensation;
using MUnique.OpenMU.Web.AdminPanel.Services;

/// <summary>Verifies that every recipient of a campaign gets its gift exactly once.</summary>
[TestFixture]
[NonParallelizable]
public sealed class CompensationOperationsTests
{
    private static readonly CompensationGift Zen = new(CompensationGiftType.Zen, 1000);

    private InMemoryPersistenceContextProvider _persistence = null!;
    private GameConfiguration _configuration = null!;
    private MUnique.OpenMU.LoginServer.LoginServer _login = null!;
    private Mock<IGameServerAdministration> _live = null!;
    private InMemoryCompensationRepository _deliveries = null!;
    private CompensationOperations _operations = null!;
    private IPersistenceContextProvider _editorPersistence = null!;
    private PlugInConfiguration _claimCommand = null!;
    private Mock<IFriendServer> _friends = null!;
    private DateTimeOffset _now;

    /// <summary>Creates the data of the server once.</summary>
    [OneTimeSetUp]
    public async Task CreateDataAsync()
    {
        this._persistence = new InMemoryPersistenceContextProvider();
        await new MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix.DataInitialization(this._persistence, NullLoggerFactory.Instance).CreateInitialDataAsync(1, true).ConfigureAwait(false);
        using var context = this._persistence.CreateNewContext();
        this._configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();
        this._claimCommand = this._configuration.PlugInConfigurations.Single(plugIn => plugIn.TypeId == typeof(ClaimChatCommandPlugIn).GUID);
    }

    /// <summary>Creates the operations with an empty delivery store and a started game server.</summary>
    [SetUp]
    public void SetUp()
    {
        this._login = new MUnique.OpenMU.LoginServer.LoginServer();
        this._deliveries = new InMemoryCompensationRepository();
        this._editorPersistence = this._persistence;
        this._claimCommand.IsActive = true;
        this._friends = new Mock<IFriendServer>();
        this._now = DateTimeOffset.UtcNow;
        var server = new Mock<IGameServer>();
        server.SetupGet(s => s.Id).Returns(1);
        server.SetupGet(s => s.ServerState).Returns(ServerState.Started);
        this._live = server.As<IGameServerAdministration>();
        this._live.Setup(s => s.ChangeMoneyAsync(It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync(GameServerAdminResult.Success);
        this._operations = this.CreateOperations(server.Object, AdminRoles.Administrator);
    }

    /// <summary>Names are matched regardless of their case and only once, and the invalid ones are reported.</summary>
    [Test]
    public async Task NamesAreResolvedOnceAsync()
    {
        var preview = await this._operations.SendAsync(CreateRequest("names", Zen, "test1Dk", "TEST1DK", " test2Dk ", "nobody", "Nobody", string.Empty, new string('x', 50)), false, null, default).ConfigureAwait(false);
        Assert.That(preview.Recipients.Select(r => (r.Name, r.Status)), Is.EqualTo(new[]
        {
            ("test1Dk", CompensationStatus.Ready),
            ("test2Dk", CompensationStatus.Ready),
            ("nobody", CompensationStatus.NotFound),
            (new string('x', 20), CompensationStatus.NotFound),
        }));
        Assert.That(await this._operations.GetCampaignsAsync(default).ConfigureAwait(false), Is.Empty);
    }

    /// <summary>Bots and templates don't get a gift, although their characters can be in the game.</summary>
    /// <param name="isTemplate">If set to <c>true</c>, the account is a template; otherwise, it's a bot.</param>
    [TestCase(false)]
    [TestCase(true)]
    public async Task BotsAndTemplatesAreLeftOutAsync(bool isTemplate)
    {
        using var context = this._persistence.CreateNewPlayerContext(this._configuration);
        var account = (await context.GetAccountByLoginNameAsync("test3").ConfigureAwait(false))!;
        (account.IsBot, account.IsTemplate) = (!isTemplate, isTemplate);
        await context.SaveChangesAsync().ConfigureAwait(false);
        try
        {
            this._live.Setup(s => s.GetPlayerSnapshotAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new[] { "test3Dk", "test1Dk" }
                .Select(name => new LivePlayerInfo(Guid.NewGuid(), name[..5], name, 0, 0, 0, 1, 0, null, false)).ToList());
            Assert.That(await this._operations.GetOnlineCharactersAsync(default).ConfigureAwait(false), Is.EqualTo(new[] { "test1Dk" }));
            foreach (var request in new[] { CreateRequest("bots", Zen, "test3Dk"), CreateRequest("bots", Zen, "test3") with { AreLoginNames = true } })
            {
                var preview = await this._operations.SendAsync(request, false, null, default).ConfigureAwait(false);
                Assert.That(preview.Recipients.Single().Status, Is.EqualTo(CompensationStatus.NotFound));
            }
        }
        finally
        {
            (account.IsBot, account.IsTemplate) = (false, false);
            await context.SaveChangesAsync().ConfigureAwait(false);
        }
    }

    /// <summary>Repeating a campaign, also with other cases of its name, only serves those who didn't get the gift yet.</summary>
    [Test]
    public async Task RepeatedCampaignOnlyServesMissingRecipientsAsync()
    {
        var first = await this.GetMoneyAsync("test1Dk").ConfigureAwait(false);
        var second = await this.GetMoneyAsync("test2Dk").ConfigureAwait(false);
        await this.SendAsync(CreateRequest("Maintenance", Zen, "test1Dk")).ConfigureAwait(false);
        var result = await this.SendAsync(CreateRequest(" maintenance ", Zen, "test1Dk", "test2Dk")).ConfigureAwait(false);
        Assert.That(result.Recipients.Select(r => (r.Name, r.Status)), Is.EqualTo(new[] { ("test2Dk", CompensationStatus.Delivered), ("test1Dk", CompensationStatus.AlreadyHandled) }));
        Assert.That(await this.GetMoneyAsync("test1Dk").ConfigureAwait(false), Is.EqualTo(first + 1000));
        Assert.That(await this.GetMoneyAsync("test2Dk").ConfigureAwait(false), Is.EqualTo(second + 1000));
        var campaign = (await this._operations.GetCampaignsAsync(default).ConfigureAwait(false)).Single();
        Assert.That((campaign.Name, campaign.Delivered, campaign.Failed, campaign.Pending), Is.EqualTo(("Maintenance", 2, 0, 0)));
    }

    /// <summary>Two administrators who confirmed the same preview don't pay twice, even though both sent it.</summary>
    [Test]
    public async Task ConcurrentCampaignsPayOnceAsync()
    {
        var before = await this.GetMoneyAsync("test1Dk").ConfigureAwait(false);
        var request = CreateRequest("race", Zen, "test1Dk");
        var tokens = new[]
        {
            (await this._operations.SendAsync(request, false, null, default).ConfigureAwait(false)).ConfirmationToken,
            (await this._operations.SendAsync(request, false, null, default).ConfigureAwait(false)).ConfirmationToken,
        };
        var results = await Task.WhenAll(tokens.Select(token => Task.Run(async () =>
        {
            try
            {
                return (await this._operations.SendAsync(request, true, token, default).ConfigureAwait(false)).Recipients.Single().Status;
            }
            catch (AdminOperationException)
            {
                return CompensationStatus.AlreadyHandled;
            }
        }))).ConfigureAwait(false);
        Assert.That(results, Is.EquivalentTo(new[] { CompensationStatus.Delivered, CompensationStatus.AlreadyHandled }));
        Assert.That(await this.GetMoneyAsync("test1Dk").ConfigureAwait(false), Is.EqualTo(before + 1000));
    }

    /// <summary>The name of a campaign can't be reused for something else.</summary>
    [Test]
    public async Task CampaignKeepsItsGiftAsync()
    {
        await this.SendAsync(CreateRequest("fixed", Zen, "test1Dk")).ConfigureAwait(false);
        Assert.ThrowsAsync<AdminOperationException>(async () => await this._operations.SendAsync(CreateRequest("fixed", Zen with { Amount = 5 }, "test2Dk"), false, null, default).ConfigureAwait(false));
        Assert.ThrowsAsync<AdminOperationException>(async () => await this._operations.SendAsync(CreateRequest("fixed", Zen, "test2") with { AreLoginNames = true }, false, null, default).ConfigureAwait(false));
    }

    /// <summary>Of two overlapping campaigns with the same name but different gifts, only the first one is sent.</summary>
    [Test]
    public async Task OverlappingCampaignWithOtherGiftIsNotSentAsync()
    {
        var before = await this.GetMoneyAsync("test1Dk").ConfigureAwait(false);
        var otherRequest = CreateRequest("overlap", Zen with { Amount = 5 }, "test1Dk");
        var token = (await this._operations.SendAsync(otherRequest, false, null, default).ConfigureAwait(false)).ConfirmationToken;
        this._deliveries.BeforeReservation = delivery => this._deliveries.Add(new CompensationDelivery { Id = Guid.NewGuid(), Campaign = delivery.Campaign, CampaignKey = delivery.CampaignKey, RecipientId = Guid.NewGuid(), RecipientName = "other", GiftJson = "{}" });

        var result = (await this._operations.SendAsync(otherRequest, true, token, default).ConfigureAwait(false)).Recipients.Single();

        Assert.That(result.Status, Is.EqualTo(CompensationStatus.Failed));
        Assert.That(result.Message, Does.Contain("Another gift"));
        Assert.That(await this.GetMoneyAsync("test1Dk").ConfigureAwait(false), Is.EqualTo(before));
    }

    /// <summary>An online character gets the gift from its game server, and its saved data isn't touched.</summary>
    [Test]
    public async Task OnlineCharacterGetsGiftFromItsServerAsync()
    {
        var before = await this.GetMoneyAsync("test1Dk").ConfigureAwait(false);
        var id = await this.SetOnlineAsync("test1", "test1Dk").ConfigureAwait(false);
        var result = await this.SendAsync(CreateRequest("live", Zen, "test1Dk")).ConfigureAwait(false);
        Assert.That(result.Recipients.Single().Status, Is.EqualTo(CompensationStatus.Delivered));
        this._live.Verify(s => s.ChangeMoneyAsync("test1Dk", id, 1000, It.IsAny<CancellationToken>()), Times.Once);
        Assert.That(await this.GetMoneyAsync("test1Dk").ConfigureAwait(false), Is.EqualTo(before));
    }

    /// <summary>When a game server refuses the gift, or another character of the account is played, it's put into the inbox and isn't sent again.</summary>
    [Test]
    public async Task RefusedGiftGoesToInboxAsync()
    {
        var before = await this.GetMoneyAsync("test1Dl").ConfigureAwait(false);
        await this.SetOnlineAsync("test1", "test1Dk").ConfigureAwait(false);
        this._live.Setup(s => s.ChangeMoneyAsync(It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync(new GameServerAdminResult(false, "Full"));
        var letters = new List<LetterHeader>();
        this._friends.Setup(f => f.ForwardLetterAsync(It.IsAny<LetterHeader>())).Callback(letters.Add);
        var request = CreateRequest("Server crash", Zen, "test1Dk", "test1Dl");

        var result = await this.SendAsync(request).ConfigureAwait(false);

        Assert.That(result.Recipients.Select(r => r.Status), Is.All.EqualTo(CompensationStatus.Inbox));
        Assert.That(await this.GetMoneyAsync("test1Dl").ConfigureAwait(false), Is.EqualTo(before));
        foreach (var name in request.Recipients)
        {
            var (entry, letter, body) = await this.GetInboxEntryAsync(name, "Server crash").ConfigureAwait(false);
            Assert.That((entry.SenderName, entry.Attachments!.Money, entry.ClaimedAt), Is.EqualTo(("Admin", 1000, (DateTime?)null)));
            Assert.That(letter.Subject, Is.EqualTo($"#{entry.Number} Gift: Server crash"));
            Assert.That(body.Message, Does.Contain("- 1,000 Zen").And.Contain($"Type /claim {entry.Number} in the chat to take it."));
            Assert.That(letters.Count(l => l.Id == entry.LetterId && l.ReceiverName == name), Is.EqualTo(1));
        }

        var repeated = await this._operations.SendAsync(request, false, null, default).ConfigureAwait(false);
        Assert.That(repeated.Recipients.Select(r => r.Status), Is.All.EqualTo(CompensationStatus.AlreadyHandled));
        Assert.That((await this._operations.GetCampaignsAsync(default).ConfigureAwait(false)).Single().Delivered, Is.EqualTo(2));
    }

    /// <summary>An item for a full inventory of an offline character goes to the inbox with its options, even if the letter can't be forwarded.</summary>
    [Test]
    public async Task ItemForFullInventoryGoesToInboxAsync()
    {
        this._friends.Setup(f => f.ForwardLetterAsync(It.IsAny<LetterHeader>())).Throws<TimeoutException>();
        using (var context = this._persistence.CreateNewPlayerContext(this._configuration))
        {
            var inventory = (await context.GetAccountByCharacterNameAsync("test4Dk").ConfigureAwait(false))!.Characters.Single(c => c.Name == "test4Dk").Inventory!;
            var used = inventory.Items.Select(item => item.ItemSlot).ToHashSet();
            foreach (var slot in Enumerable.Range(12, 64).Where(slot => !used.Contains((byte)slot)))
            {
                var filler = context.CreateNew<Item>();
                filler.Definition = this._configuration.Items.First(item => item is { Group: 14, Number: 13 });
                filler.ItemSlot = (byte)slot;
                filler.Durability = 1;
                inventory.Items.Add(filler);
            }

            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        var gift = new CompensationGift(CompensationGiftType.Item, 0, new ItemSpecification(0, 3, 9, Skill: true, Luck: true));
        var result = await this.SendAsync(CreateRequest("armory", gift, "test4Dk")).ConfigureAwait(false);

        Assert.That(result.Recipients.Single().Status, Is.EqualTo(CompensationStatus.Inbox));
        var (entry, _, body) = await this.GetInboxEntryAsync("test4Dk", "armory").ConfigureAwait(false);
        var item = entry.Attachments!.Items.Single();
        Assert.That((item.Definition!.Number, item.Level, item.HasSkill), Is.EqualTo(((short)3, (byte)9, true)));
        Assert.That(item.ItemOptions.Single().ItemOption!.OptionType, Is.EqualTo(ItemOptionTypes.Luck));
        Assert.That(body.Message, Does.Contain("+9").And.Contain("+Luck"));
    }

    /// <summary>When the gift is already in the inbox, although the result was unknown, a repeated delivery doesn't add it again.</summary>
    [Test]
    public async Task SameReferenceIsAddedOnceAsync()
    {
        using var context = this._persistence.CreateNewPlayerContext(this._configuration);
        var id = (await context.GetAccountByCharacterNameAsync("test5Dk").ConfigureAwait(false))!.Characters.Single(c => c.Name == "test5Dk").Id;
        var parcel = new InboxParcel(id, null, new string('\u00fc', 90), "test:same", [], 5, System.Globalization.CultureInfo.GetCultureInfo("de"));
        var first = await InboxSender.SendAsync(this._persistence, this._configuration, parcel).ConfigureAwait(false);
        var second = await InboxSender.SendAsync(this._persistence, this._configuration, parcel).ConfigureAwait(false);
        Assert.That((second!.Number, second.Letter), Is.EqualTo((first!.Number, (LetterHeader?)null)));
        Assert.That(await context.GetUnclaimedInboxEntriesAsync(id).ConfigureAwait(false), Has.Count.EqualTo(1));
        Assert.That(first.Letter!.ReceiverName, Is.EqualTo("test5Dk"));
        Assert.That(first.Letter.Subject, Does.StartWith("#1 Geschenk: \u00fc"));
        Assert.That(System.Text.Encoding.UTF8.GetByteCount(first.Letter.Subject!), Is.LessThanOrEqualTo(60));
    }

    /// <summary>More money than an inventory can hold is rejected, because it could never be claimed.</summary>
    [Test]
    public void MoneyOverTheInventoryLimitIsRejected()
    {
        var limit = this._configuration.MaximumInventoryMoney;
        this._configuration.MaximumInventoryMoney = 999;
        try
        {
            var exception = Assert.ThrowsAsync<AdminOperationException>(async () => await this._operations.SendAsync(CreateRequest("limit", Zen, "test1Dk"), false, null, default).ConfigureAwait(false));
            Assert.That(exception!.Message, Does.Contain("more than 999 Zen"));
        }
        finally
        {
            this._configuration.MaximumInventoryMoney = limit;
        }
    }

    /// <summary>When players can't claim gifts, a refused gift fails and can be repeated; the saved data isn't touched.</summary>
    [Test]
    public async Task RefusedGiftCanBeRepeatedAsync()
    {
        this._claimCommand.IsActive = false;
        var before = await this.GetMoneyAsync("test1Dl").ConfigureAwait(false);
        await this.SetOnlineAsync("test1", "test1Dk").ConfigureAwait(false);
        this._live.Setup(s => s.ChangeMoneyAsync(It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync(new GameServerAdminResult(false, "Full"));
        var request = CreateRequest("refused", Zen, "test1Dk", "test1Dl");
        var refused = await this.SendAsync(request).ConfigureAwait(false);
        Assert.That(refused.Recipients.Select(r => r.Status), Is.All.EqualTo(CompensationStatus.Failed));
        Assert.That(refused.Recipients[0].Message, Is.EqualTo("Full"));

        await this._login.LogOffAsync("test1", 1).ConfigureAwait(false);
        var repeated = await this.SendAsync(request).ConfigureAwait(false);
        Assert.That(repeated.Recipients.Select(r => r.Status), Is.All.EqualTo(CompensationStatus.Delivered));
        Assert.That(await this.GetMoneyAsync("test1Dl").ConfigureAwait(false), Is.EqualTo(before + 1000));
    }

    /// <summary>A gift with an unknown outcome isn't sent again until an administrator resolved it.</summary>
    [Test]
    public async Task UnclearGiftBlocksUntilResolvedAsync()
    {
        await this.SetOnlineAsync("test1", "test1Dk").ConfigureAwait(false);
        this._live.Setup(s => s.ChangeMoneyAsync(It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<CancellationToken>())).ThrowsAsync(new TimeoutException());
        var request = CreateRequest("unclear", Zen, "test1Dk");
        Assert.That((await this.SendAsync(request).ConfigureAwait(false)).Recipients.Single().Status, Is.EqualTo(CompensationStatus.Unclear));

        var blocked = await this._operations.SendAsync(request, false, null, default).ConfigureAwait(false);
        Assert.That((blocked.Recipients.Single().Status, blocked.ConfirmationToken), Is.EqualTo((CompensationStatus.AlreadyHandled, (string?)null)));

        var delivery = (await this._operations.GetDeliveriesAsync("UNCLEAR", default).ConfigureAwait(false)).Single();
        Assert.ThrowsAsync<AdminOperationException>(async () => await this._operations.ResolveAsync(delivery.Id, false, default).ConfigureAwait(false), "It could still be running.");
        this._now += TimeSpan.FromMinutes(6);
        await this._operations.ResolveAsync(delivery.Id, false, default).ConfigureAwait(false);
        Assert.That((await this._operations.SendAsync(request, false, null, default).ConfigureAwait(false)).Recipients.Single().Status, Is.EqualTo(CompensationStatus.Ready));
    }

    /// <summary>When the time is over before the gift was written, it can be sent again.</summary>
    [Test]
    public async Task TimeoutBeforeSavingCanBeRepeatedAsync()
    {
        var editorPersistence = new Mock<IPersistenceContextProvider>();
        editorPersistence.Setup(p => p.CreateNewPlayerContext(It.IsAny<GameConfiguration>())).Throws<OperationCanceledException>();
        this._editorPersistence = editorPersistence.Object;
        var operations = this.CreateOperations(Mock.Of<IGameServer>(), AdminRoles.Administrator);
        var request = CreateRequest("timeout", Zen, "test1Dk");
        var preview = await operations.SendAsync(request, false, null, default).ConfigureAwait(false);
        var result = await operations.SendAsync(request, true, preview.ConfirmationToken, default).ConfigureAwait(false);
        Assert.That(result.Recipients.Single().Status, Is.EqualTo(CompensationStatus.Failed));
        Assert.That((await this.SendAsync(request).ConfigureAwait(false)).Recipients.Single().Status, Is.EqualTo(CompensationStatus.Delivered));
    }

    /// <summary>Nothing is sent when the delivery can't be stored before.</summary>
    [Test]
    public async Task NothingIsSentWithoutStoredDeliveryAsync()
    {
        var before = await this.GetMoneyAsync("test1Dk").ConfigureAwait(false);
        this._deliveries.RejectReservations = true;
        Assert.That((await this.SendAsync(CreateRequest("storage", Zen, "test1Dk")).ConfigureAwait(false)).Recipients.Single().Status, Is.EqualTo(CompensationStatus.Failed));
        Assert.That(await this.GetMoneyAsync("test1Dk").ConfigureAwait(false), Is.EqualTo(before));
    }

    /// <summary>A reservation which was stored, although its confirmation got lost, doesn't block the recipient.</summary>
    /// <param name="hasFailedBefore">If set to <c>true</c>, the attempt repeats a failed one.</param>
    [TestCase(false)]
    [TestCase(true)]
    public async Task LostConfirmationCanBeRepeatedAsync(bool hasFailedBefore)
    {
        var before = await this.GetMoneyAsync("test1Dk").ConfigureAwait(false);
        var request = CreateRequest("lost", Zen, "test1Dk");
        for (var i = 0; i < (hasFailedBefore ? 2 : 1); i++)
        {
            this._deliveries.LoseNextConfirmation = true;
            Assert.That((await this.SendAsync(request).ConfigureAwait(false)).Recipients.Single().Status, Is.EqualTo(CompensationStatus.Failed));
            Assert.That((await this._deliveries.GetDeliveriesAsync("lost").ConfigureAwait(false)).Single().Outcome, Is.EqualTo(CompensationOutcome.Failed));
        }

        Assert.That(await this.GetMoneyAsync("test1Dk").ConfigureAwait(false), Is.EqualTo(before));
        Assert.That((await this.SendAsync(request).ConfigureAwait(false)).Recipients.Single().Status, Is.EqualTo(CompensationStatus.Delivered));
        Assert.That(await this.GetMoneyAsync("test1Dk").ConfigureAwait(false), Is.EqualTo(before + 1000));
    }

    /// <summary>When it can't be checked whether the reservation was stored, the delivery is unclear.</summary>
    [Test]
    public async Task UnknownReservationIsUnclearAsync()
    {
        (this._deliveries.LoseNextConfirmation, this._deliveries.RejectReadsAfterLoss) = (true, true);
        Assert.That((await this.SendAsync(CreateRequest("unknown", Zen, "test1Dk")).ConfigureAwait(false)).Recipients.Single().Status, Is.EqualTo(CompensationStatus.Unclear));
    }

    /// <summary>The running delivery of somebody else isn't released by a failed attempt.</summary>
    [Test]
    public async Task FailedAttemptKeepsDeliveryOfOthersAsync()
    {
        this._deliveries.BeforeReservation = delivery =>
        {
            this._deliveries.BeforeReservation = null;
            this._deliveries.Add(new CompensationDelivery { Id = Guid.NewGuid(), Campaign = delivery.Campaign, CampaignKey = delivery.CampaignKey, RecipientId = delivery.RecipientId, GiftJson = delivery.GiftJson, SentBy = "other", StartedAt = delivery.StartedAt });
            this._deliveries.LoseNextConfirmation = true;
        };
        Assert.That((await this.SendAsync(CreateRequest("others", Zen, "test1Dk")).ConfigureAwait(false)).Recipients.Single().Status, Is.EqualTo(CompensationStatus.AlreadyHandled));
        Assert.That((await this._deliveries.GetDeliveriesAsync("others").ConfigureAwait(false)).Single().Outcome, Is.EqualTo(CompensationOutcome.Pending));
    }

    /// <summary>Coins are granted once per account, even if several of its characters are listed.</summary>
    [Test]
    public async Task CoinsAreGrantedPerAccountAsync()
    {
        var result = await this.SendAsync(CreateRequest("coins", new CompensationGift(CompensationGiftType.WCoinC, 50), "test1Dk", "test1Dl", "test2Dk")).ConfigureAwait(false);
        Assert.That(result.Recipients.Select(r => (r.LoginName, r.Status)), Is.EqualTo(new[] { ("test1", CompensationStatus.Delivered), ("test2", CompensationStatus.Delivered) }));
        using var context = this._persistence.CreateNewContext();
        var grants = (await context.GetAsync<CashShopCoinGrant>().ConfigureAwait(false)).Where(grant => grant.Reason == "coins").ToList();
        Assert.That(grants.Select(grant => (grant.CoinType, grant.Amount)), Is.EqualTo(new[] { (CashShopCoinType.WCoinC, 50), (CashShopCoinType.WCoinC, 50) }));
    }

    /// <summary>For an offline account the character with the most experience gets the item.</summary>
    [Test]
    public async Task OfflineAccountGetsItemForItsBestCharacterAsync()
    {
        using var context = this._persistence.CreateNewPlayerContext(this._configuration);
        var account = (await context.GetAccountByLoginNameAsync("test3").ConfigureAwait(false))!;
        var best = account.Characters.OrderByDescending(c => c.Experience).ThenBy(c => c.Name, StringComparer.Ordinal).First();
        var count = best.Inventory!.Items.Count;
        var request = CreateRequest("item", new CompensationGift(CompensationGiftType.Item, 0, new ItemSpecification(14, 13)), "TEST3") with { AreLoginNames = true };
        var result = await this.SendAsync(request).ConfigureAwait(false);
        Assert.That((result.ItemName, result.Recipients.Single().Status), Is.EqualTo(("Jewel of Bless", CompensationStatus.Delivered)));
        Assert.That(best.Inventory.Items, Has.Count.EqualTo(count + 1));
        Assert.That(best.Inventory.Items.Last().Definition!.Number, Is.EqualTo(13));
    }

    /// <summary>Invalid gifts and lists are refused.</summary>
    [Test]
    public void InvalidRequestsAreRefused()
    {
        foreach (var request in new[]
        {
            CreateRequest(string.Empty, Zen, "test1Dk"),
            CreateRequest("invalid", Zen with { Amount = -1 }, "test1Dk"),
            CreateRequest("invalid", new CompensationGift(CompensationGiftType.Item), "test1Dk"),
            CreateRequest("invalid", new CompensationGift(CompensationGiftType.Item, 0, new ItemSpecification(14, 13, 15)), "test1Dk"),
            CreateRequest("invalid", Zen, " "),
            CreateRequest("invalid", Zen, Enumerable.Range(0, CompensationOperations.MaximumRecipients + 1).Select(i => $"n{i}").ToArray()),
        })
        {
            Assert.ThrowsAsync<AdminOperationException>(async () => await this._operations.SendAsync(request, false, null, default).ConfigureAwait(false));
        }

        var server = Mock.Of<IGameServer>();
        Assert.ThrowsAsync<AdminOperationException>(async () => await this.CreateOperations(server, AdminRoles.Operator).SendAsync(CreateRequest("role", Zen, "test1Dk"), false, null, default).ConfigureAwait(false));
    }

    private static CompensationRequest CreateRequest(string campaign, CompensationGift gift, params string[] recipients) => new(campaign, recipients, false, gift);

    private async Task<CompensationBatch> SendAsync(CompensationRequest request)
    {
        var preview = await this._operations.SendAsync(request, false, null, default).ConfigureAwait(false);
        return await this._operations.SendAsync(request, true, preview.ConfirmationToken, default).ConfigureAwait(false);
    }

    private async Task<int> GetMoneyAsync(string characterName)
    {
        using var context = this._persistence.CreateNewPlayerContext(this._configuration);
        var account = await context.GetAccountByCharacterNameAsync(characterName).ConfigureAwait(false);
        return account!.Characters.Single(c => c.Name == characterName).Inventory!.Money;
    }

    private async Task<(InboxEntry Entry, LetterHeader Letter, LetterBody Body)> GetInboxEntryAsync(string characterName, string subject)
    {
        using var context = this._persistence.CreateNewPlayerContext(this._configuration);
        var character = (await context.GetAccountByCharacterNameAsync(characterName).ConfigureAwait(false))!.Characters.Single(c => c.Name == characterName);
        var entry = (await context.GetUnclaimedInboxEntriesAsync(character.Id).ConfigureAwait(false)).Single(e => e.Subject == subject);
        var body = (await context.GetLetterBodyByHeaderIdAsync(entry.LetterId!.Value).ConfigureAwait(false))!;
        return (entry, body.Header!, body);
    }

    private async Task<Guid> SetOnlineAsync(string loginName, string characterName)
    {
        using var context = this._persistence.CreateNewPlayerContext(this._configuration);
        var id = (await context.GetAccountByLoginNameAsync(loginName).ConfigureAwait(false))!.Characters.Single(c => c.Name == characterName).Id;
        await this._login.TryLoginAsync(loginName, 1).ConfigureAwait(false);
        this._live.Setup(s => s.GetPlayerAsync(characterName, It.IsAny<CancellationToken>())).ReturnsAsync(new LivePlayerInfo(id, loginName, characterName, 0, 0, 0, 1, 0, null, false));
        return id;
    }

    private CompensationOperations CreateOperations(IGameServer server, string role)
    {
        var source = new Mock<IDataSource<GameConfiguration>>();
        source.Setup(s => s.GetOwnerAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(this._configuration);
        var provider = new Mock<IServerProvider>();
        provider.SetupGet(p => p.Servers).Returns([server]);
        var time = new Mock<TimeProvider>();
        time.Setup(t => t.GetUtcNow()).Returns(() => this._now);
        var executor = AdminOperationTestServices.CreateExecutor(actor: () => new AdminActor("test-admin-id", "test-admin", "panel", [role]));
        var settings = new AdminWriteSettings { ReadOnly = false };
        var confirmations = new AdminChangeConfirmation(time.Object);
        var guard = new OfflineAccountGuard(this._login, provider.Object, NullLogger<OfflineAccountGuard>.Instance);
        var editor = new OfflineCharacterEditor(this._editorPersistence, source.Object, guard, executor, confirmations, settings);
        var sender = new CompensationSender(provider.Object, guard, editor, new CashShopCoinService(this._persistence, source.Object), this._persistence, this._friends.Object, NullLogger<CompensationSender>.Instance);
        return new CompensationOperations(this._persistence, source.Object, provider.Object, sender, this._deliveries, executor, confirmations, settings, time.Object, NullLogger<CompensationOperations>.Instance);
    }
}
