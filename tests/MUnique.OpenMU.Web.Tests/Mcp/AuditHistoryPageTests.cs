// <copyright file="AuditHistoryPageTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Mcp;

using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.PlugIns;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.AdminPanel.Pages;
using MUnique.OpenMU.Web.AdminPanel.Services;
using MUnique.OpenMU.Web.Shared.Components.Modal;
using MUnique.OpenMU.Web.Shared.Components.Toast;
using MUnique.OpenMU.Web.Shared.Services;

/// <summary>Verifies audit history rendering and server-side role checks behind the page.</summary>
[TestFixture]
public sealed class AuditHistoryPageTests
{
    /// <summary>Untrusted audit arguments are displayed as encoded text.</summary>
    [Test]
    public async Task EncodesAuditArgumentsAsync()
    {
        using var context = new BunitContext();
        context.Services.AddLocalization();
        var audit = new InMemoryAdminAuditRepository();
        await audit.AddAsync(new AdminAuditEntry
        {
            Id = Guid.NewGuid(),
            StartedAt = DateTime.UtcNow,
            PrincipalName = "agent",
            Operation = "server_send_message",
            ArgumentsJson = "<script>not executable</script>"
        }).ConfigureAwait(false);
        AddServices(context, audit);
        var page = context.Render<AuditHistory>();
        page.WaitForAssertion(() => Assert.That(page.Markup, Does.Contain("server_send_message")));
        Assert.That(page.FindAll("script"), Is.Empty);
        Assert.That(page.Markup, Does.Contain("&lt;script&gt;"));
    }

    /// <summary>The shared pager requests the selected page from the audit operation.</summary>
    [Test]
    public async Task PagerLoadsSelectedPageAsync()
    {
        using var context = new BunitContext();
        context.Services.AddLocalization();
        var audit = new InMemoryAdminAuditRepository();
        for (var i = 0; i < 51; i++)
        {
            await audit.AddAsync(new AdminAuditEntry
            {
                Id = Guid.NewGuid(),
                StartedAt = DateTime.UtcNow.AddMinutes(-i),
                Operation = $"operation-{i:D2}",
            }).ConfigureAwait(false);
        }

        AddServices(context, audit);
        var page = context.Render<AuditHistory>();
        page.WaitForAssertion(() => Assert.That(page.Markup, Does.Contain("operation-00")));

        page.FindAll("button").First(button => button.TextContent == "2").Click();

        page.WaitForAssertion(() => Assert.That(page.Markup, Does.Contain("operation-50")));
        Assert.That(page.Markup, Does.Not.Contain("operation-00"));
    }

    /// <summary>A caller without Administrator cannot obtain audit data even if the component is directly rendered.</summary>
    [Test]
    public async Task ViewerCannotReadAuditHistoryAsync()
    {
        using var context = new BunitContext();
        context.Services.AddLocalization();
        var audit = new InMemoryAdminAuditRepository();
        await audit.AddAsync(new AdminAuditEntry { Id = Guid.NewGuid(), ArgumentsJson = "private-audit-data" }).ConfigureAwait(false);
        var executor = AdminOperationTestServices.CreateExecutor(audit: audit, actor: () => new AdminActor("viewer-id", "viewer", "panel", [AdminRoles.Viewer]));
        AddServices(context, audit, executor);
        var page = context.Render<AuditHistory>();
        page.WaitForAssertion(() => Assert.That(page.FindAll(".alert-warning"), Has.Count.EqualTo(1)));
        Assert.That(page.Markup, Does.Not.Contain("private-audit-data"));
    }

    /// <summary>The filters restrict the entries by operation, principal, outcome and time.</summary>
    [Test]
    public async Task FiltersEntriesAsync()
    {
        var audit = new InMemoryAdminAuditRepository();
        var now = DateTime.UtcNow;
        await audit.AddAsync(new AdminAuditEntry { Id = Guid.NewGuid(), StartedAt = now, Operation = "accounts_ban", PrincipalName = "Alice", Outcome = "Succeeded" }).ConfigureAwait(false);
        await audit.AddAsync(new AdminAuditEntry { Id = Guid.NewGuid(), StartedAt = now.AddDays(-3), Operation = "accounts_ban", PrincipalName = "Bob", Outcome = "Failed" }).ConfigureAwait(false);
        await audit.AddAsync(new AdminAuditEntry { Id = Guid.NewGuid(), StartedAt = now, Operation = "rates_set", PrincipalName = "=Bob", Outcome = "Pending" }).ConfigureAwait(false);
        var operations = new AuditReadOperations(AdminOperationTestServices.CreateExecutor(audit: audit), audit);
        async Task<int> CountAsync(AdminAuditFilter filter) => (await operations.ListAsync(filter, 0, 10, default).ConfigureAwait(false))["total"]!.GetValue<int>();

        Assert.That(await CountAsync(AdminAuditFilter.None).ConfigureAwait(false), Is.EqualTo(3));
        Assert.That(await CountAsync(new AdminAuditFilter(Operation: "BAN")).ConfigureAwait(false), Is.EqualTo(2));
        Assert.That(await CountAsync(new AdminAuditFilter(Operation: "ban", Principal: "bob")).ConfigureAwait(false), Is.EqualTo(1));
        Assert.That(await CountAsync(new AdminAuditFilter(Outcome: "Pending")).ConfigureAwait(false), Is.EqualTo(1));
        Assert.That(await CountAsync(new AdminAuditFilter(Since: now.AddDays(-1))).ConfigureAwait(false), Is.EqualTo(2));
        Assert.That(await CountAsync(new AdminAuditFilter(Until: now.AddDays(-1))).ConfigureAwait(false), Is.EqualTo(1));
        Assert.ThrowsAsync<AdminOperationException>(async () => await CountAsync(new AdminAuditFilter(Outcome: "Unknown")).ConfigureAwait(false));

        var csv = await operations.ExportAsync(new AdminAuditFilter(Operation: "rates"), default).ConfigureAwait(false);
        Assert.That(csv.Split("\r\n", StringSplitOptions.RemoveEmptyEntries), Has.Length.EqualTo(2));
        Assert.That(csv, Does.Contain(",'=Bob,"), "A name must not be run as a formula.");
    }

    /// <summary>A stuck entry is closed with a note after a review; a recent or completed one isn't.</summary>
    [Test]
    public async Task ClosesOnlyStuckEntriesAsync()
    {
        var audit = new InMemoryAdminAuditRepository();
        var stuck = new AdminAuditEntry { Id = Guid.NewGuid(), StartedAt = DateTime.UtcNow.AddHours(-1), Operation = "server_stop" };
        var running = new AdminAuditEntry { Id = Guid.NewGuid(), StartedAt = DateTime.UtcNow, Operation = "server_stop" };
        await audit.AddAsync(stuck).ConfigureAwait(false);
        await audit.AddAsync(running).ConfigureAwait(false);
        var operations = CreateWrites(audit, AdminOperationTestServices.CreateExecutor(audit: audit));
        Assert.ThrowsAsync<AdminOperationException>(async () => await operations.CloseAsync(running.Id, "Unknown", false, null, default).ConfigureAwait(false));
        Assert.ThrowsAsync<AdminOperationException>(async () => await operations.CloseAsync(stuck.Id, " ", false, null, default).ConfigureAwait(false));

        var preview = await operations.CloseAsync(stuck.Id, "It was stopped", false, null, default).ConfigureAwait(false);
        Assert.That(stuck.Outcome, Is.EqualTo("Pending"));
        await operations.CloseAsync(stuck.Id, "It was stopped", true, preview["confirmationToken"]!.GetValue<string>(), default).ConfigureAwait(false);
        Assert.That(stuck.Outcome, Is.EqualTo("Closed"));
        Assert.That(stuck.ResultJson, Does.Contain("It was stopped").And.Contain("test-admin"));
        Assert.ThrowsAsync<AdminOperationException>(async () => await operations.CloseAsync(stuck.Id, "Again", false, null, default).ConfigureAwait(false));
    }

    /// <summary>The details show the difference and offer to revert only successful configuration changes.</summary>
    /// <param name="operation">The operation.</param>
    /// <param name="canRevert">Whether it can be reverted.</param>
    [TestCase("rates_set", true)]
    [TestCase("server_stop", false)]
    public async Task DetailsShowDifferenceAsync(string operation, bool canRevert)
    {
        using var context = new BunitContext();
        context.Services.AddLocalization();
        var audit = new InMemoryAdminAuditRepository();
        await audit.AddAsync(new AdminAuditEntry
        {
            Id = Guid.NewGuid(),
            StartedAt = DateTime.UtcNow,
            Operation = operation,
            Outcome = "Succeeded",
            ResultJson = """{"change":{"type":"GameConfiguration","before":{"ExperienceRate":1,"MaximumLevel":400},"after":{"ExperienceRate":2,"MaximumLevel":400}}}""",
        }).ConfigureAwait(false);
        AddServices(context, audit);
        var page = context.Render<AuditHistory>();
        page.WaitForState(() => page.FindAll("tbody button").Count > 0);
        page.Find("tbody button").Click();
        var cells = page.FindAll(".audit-details tbody td").Select(c => c.TextContent).ToArray();
        Assert.That(cells, Is.EqualTo(new[] { "Experience Rate", "1", "2" }));
        Assert.That(page.FindAll(".audit-details .btn-warning"), Has.Count.EqualTo(canRevert ? 1 : 0));
    }

    private static AuditWriteOperations CreateWrites(InMemoryAdminAuditRepository audit, AdminOperationExecutor executor)
        => new(executor, audit, new AdminChangeConfirmation(TimeProvider.System), new AdminWriteSettings(), TimeProvider.System);

    private static void AddServices(BunitContext context, InMemoryAdminAuditRepository audit, AdminOperationExecutor? executor = null)
    {
        executor ??= AdminOperationTestServices.CreateExecutor(audit: audit);
        var confirmations = new AdminChangeConfirmation(TimeProvider.System);
        var persistence = Mock.Of<IPersistenceContextProvider>();
        var configurations = Mock.Of<IDataSource<GameConfiguration>>();
        var plugins = new PluginWriteOperations(persistence, configurations, new PlugInManager([], NullLoggerFactory.Instance, null, null), new PlugInDataService(persistence, []), executor, confirmations, new AdminWriteSettings());
        context.Services.AddSingleton(new AuditReadOperations(executor, audit));
        context.Services.AddSingleton(CreateWrites(audit, executor));
        context.Services.AddSingleton(new ConfigurationWriteOperations(persistence, configurations, executor, confirmations, new AdminWriteSettings(), audit, plugins));
        context.Services.AddSingleton(new ReviewedChangeRunner(Mock.Of<IModalService>(), Mock.Of<IToastService>(), NullLogger<ReviewedChangeRunner>.Instance));
        context.Services.AddSingleton(Mock.Of<IToastService>());
        context.Services.AddSingleton<NavigationHistory>();
    }
}
