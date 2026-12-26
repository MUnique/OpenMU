// <copyright file="GuildPageTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Pages;

using System.Threading;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.PlugIns;
using MUnique.OpenMU.Web.AdminPanel.Auth;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.AdminPanel.Operations.Guilds;
using MUnique.OpenMU.Web.AdminPanel.Services;
using MUnique.OpenMU.Web.Shared.Components.Modal;
using MUnique.OpenMU.Web.Shared.Components.Toast;
using MUnique.OpenMU.Web.Shared.Services;
using MUnique.OpenMU.Web.Tests.Mcp;
using MUnique.OpenMU.Web.Tests.NetworkAnalyzer;
using GuildPage = MUnique.OpenMU.Web.AdminPanel.Pages.Guild;

/// <summary>
/// Tests for the <see cref="GuildPage"/>.
/// </summary>
[TestFixture]
public sealed class GuildPageTests
{
    private InMemoryPersistenceContextProvider _persistence = null!;
    private Mock<IGuildServerAdministration> _guildServer = null!;
    private BunitContext _context = null!;
    private Guid _guildId;
    private Guid _memberId;

    /// <summary>
    /// Creates a guild with a master and a member.
    /// </summary>
    [SetUp]
    public async Task SetUpAsync()
    {
        this._persistence = new InMemoryPersistenceContextProvider();
        using var context = this._persistence.CreateNewContext();
        var guild = context.CreateNew<MUnique.OpenMU.DataModel.Entities.Guild>();
        guild.Name = "Knights";
        guild.Notice = "Old notice";
        this._guildId = guild.Id;
        foreach (var (name, position) in new[] { ("Leader", GuildPosition.GuildMaster), ("Hero", GuildPosition.NormalMember) })
        {
            var character = context.CreateNew<MUnique.OpenMU.Persistence.BasicModel.Character>();
            character.Name = name;
            this._memberId = character.Id;
            var member = context.CreateNew<MUnique.OpenMU.DataModel.Entities.GuildMember>(character.Id);
            member.GuildId = guild.Id;
            member.Status = position;
            guild.Members.Add(member);
        }

        await context.SaveChangesAsync().ConfigureAwait(false);
        this._guildServer = new Mock<IGuildServerAdministration>();
        this._guildServer.SetReturnsDefault(ValueTask.FromResult(GuildAdminResult.Success));
    }

    /// <summary>
    /// Disposes the rendered page.
    /// </summary>
    [TearDown]
    public async Task TearDownAsync() => await this._context.DisposeAsync().ConfigureAwait(false);

    /// <summary>
    /// Tests that viewers see the guild, but no controls to change it.
    /// </summary>
    [Test]
    public void ViewerCannotChangeAnything()
    {
        var page = this.Render(true, AdminPolicies.Viewer);
        Assert.That(page.Markup, Does.Contain("Old notice").And.Contain("Hero"));
        Assert.That(page.FindAll("button, input, select"), Is.Empty);
    }

    /// <summary>
    /// Tests that operators change the guild, but that only administrators disband it.
    /// </summary>
    [Test]
    public async Task OperatorChangesNoticeAsync()
    {
        var page = this.Render(true, AdminPolicies.Viewer, AdminPolicies.Operator);
        Assert.That(page.FindAll("#disband"), Is.Empty);
        Assert.That(page.Find("#save-notice").HasAttribute("disabled"), Is.True);
        await page.Find("#guild-notice").InputAsync(new ChangeEventArgs { Value = "New notice" }).ConfigureAwait(false);
        await page.Find("#save-notice").ClickAsync(new()).ConfigureAwait(false);
        this._guildServer.Verify(s => s.ChangeNoticeAsync(this._guildId, "New notice"), Times.Once);
    }

    /// <summary>
    /// Tests that the guild master can only be replaced, and that a declined change of a position is reset.
    /// </summary>
    /// <param name="confirm">Whether the change is confirmed.</param>
    [TestCase(true)]
    [TestCase(false)]
    public async Task ChangesPositionAfterReviewAsync(bool confirm)
    {
        var page = this.Render(confirm, AdminPolicies.Viewer, AdminPolicies.Operator);
        var selection = page.FindAll("select").Single();
        await selection.ChangeAsync(new ChangeEventArgs { Value = nameof(GuildPosition.AssistantMaster) }).ConfigureAwait(false);
        this._guildServer.Verify(s => s.ChangeMemberPositionAsync(this._guildId, this._memberId, GuildPosition.AssistantMaster, It.IsAny<int>()), Times.Exactly(confirm ? 1 : 0));
        page.WaitForAssertion(() => Assert.That(page.Find("select").GetAttribute("value"), Is.EqualTo(nameof(GuildPosition.NormalMember))));
    }

    /// <summary>
    /// Tests that the page leads back to the list after the guild was disbanded.
    /// </summary>
    [Test]
    public async Task DisbandLeadsToTheListAsync()
    {
        var page = this.Render(true, AdminPolicies.Viewer, AdminPolicies.Operator, AdminPolicies.Administrator);
        await page.Find("#disband").ClickAsync(new()).ConfigureAwait(false);
        this._guildServer.Verify(s => s.DisbandAsync(this._guildId), Times.Once);
        Assert.That(this._context.Services.GetRequiredService<NavigationManager>().Uri, Does.EndWith("/guilds"));
    }

    private IRenderedComponent<GuildPage> Render(bool confirm, params string[] policies)
    {
        var context = this._context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        var authorization = context.AddAuthorization();
        authorization.SetAuthorized("tester");
        authorization.SetPolicies(policies);

        var configurations = new Mock<IDataSource<GameConfiguration>>();
        configurations.Setup(s => s.GetOwnerAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(new GameConfiguration());
        var servers = new Mock<IServerProvider>();
        servers.SetupGet(s => s.Servers).Returns(new List<IManageableServer>());
        var guard = new OfflineAccountGuard(new MUnique.OpenMU.LoginServer.LoginServer(), servers.Object, NullLogger<OfflineAccountGuard>.Instance);
        context.Services.AddSingleton<IGuildService>(new GuildService(this._persistence, Mock.Of<IGuildMemberEnricher>(), NullLogger<GuildService>.Instance));
        context.Services.AddSingleton(new GuildWriteOperations(this._persistence, configurations.Object, servers.Object, guard, new PlugInManager([], NullLoggerFactory.Instance, null, null), AdminOperationTestServices.CreateExecutor(), new AdminChangeConfirmation(TimeProvider.System), new AdminWriteSettings { ReadOnly = false }, this._guildServer.Object));
        context.Services.AddSingleton<LoadingOverlayService>();
        context.Services.AddSingleton(Mock.Of<IToastService>());
        context.Services.AddSingleton<IModalService>(new TestModalService(confirm));
        context.Services.AddSingleton<ReviewedChangeRunner>();
        context.Services.AddSingleton<NavigationHistory>();
        var page = context.Render<GuildPage>(parameters => parameters.Add(p => p.GuildId, this._guildId));
        page.WaitForState(() => page.FindAll("table").Count > 0);
        return page;
    }
}
