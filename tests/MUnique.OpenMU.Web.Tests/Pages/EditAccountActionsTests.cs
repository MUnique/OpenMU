// <copyright file="EditAccountActionsTests.cs" company="MUnique">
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
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.Web.AdminPanel.Auth;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.AdminPanel.Pages;
using MUnique.OpenMU.Web.Shared.Components.Form;
using MUnique.OpenMU.Web.Shared.Components.Modal;
using MUnique.OpenMU.Web.Shared.Components.Toast;
using MUnique.OpenMU.Web.Shared.Services;
using MUnique.OpenMU.Web.Tests.AdminAuth;
using MUnique.OpenMU.Web.Tests.Mcp;
using MUnique.OpenMU.Web.Tests.NetworkAnalyzer;

/// <summary>Tests the actions of an account in the footer of its edit page.</summary>
[TestFixture]
public sealed class EditAccountActionsTests
{
    /// <summary>An administrator reaches the external links, the ban page and the coins of the account.</summary>
    [Test]
    public async Task AdministratorSeesAllActionsAsync()
    {
        var links = await RenderActionLinksAsync(context => context.AddAdministratorAuthorization()).ConfigureAwait(false);
        Assert.That(links, Is.EqualTo(new[] { "accounts/my%20acc/links", "accounts/my%20acc/ban", "accounts/my%20acc/cash-shop" }));
    }

    /// <summary>An operator isn't allowed to grant coins, so only the other links are shown.</summary>
    [Test]
    public async Task OperatorDoesNotSeeCoinsAsync()
    {
        var links = await RenderActionLinksAsync(context =>
        {
            var authorization = context.AddAuthorization();
            authorization.SetAuthorized("operator");
            authorization.SetRoles(AdminRoles.Viewer, AdminRoles.Operator);
            authorization.SetPolicies(AdminPolicies.Viewer, AdminPolicies.Operator);
            context.Services.AddScoped<AdminPolicyGuard>();
        }).ConfigureAwait(false);
        Assert.That(links, Is.EqualTo(new[] { "accounts/my%20acc/links", "accounts/my%20acc/ban" }));
    }

    private static async Task<string?[]> RenderActionLinksAsync(Action<BunitContext> authorize)
    {
        var provider = new InMemoryPersistenceContextProvider();
        Guid accountId;
        using (var setup = provider.CreateNewPlayerContext(new GameConfiguration()))
        {
            var account = setup.CreateNew<Account>();
            account.LoginName = "my acc";
            accountId = account.GetId();
            await setup.SaveChangesAsync().ConfigureAwait(false);
        }

        var configurations = new Mock<IDataSource<GameConfiguration>>();
        configurations.Setup(s => s.GetOwnerAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(new GameConfiguration());
        using IDataSource<Account> accounts = new AccountDataSource(NullLogger<AccountDataSource>.Instance, provider, configurations.Object);

        var servers = new Mock<IServerProvider>();
        servers.SetupGet(s => s.Servers).Returns(new List<IManageableServer>());

        await using var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        authorize(context);
        context.Services.AddSingleton<IPersistenceContextProvider>(provider);
        context.Services.AddSingleton(configurations.Object);
        context.Services.AddSingleton(accounts);
        var executor = AdminOperationTestServices.CreateExecutor();
        var guard = new OfflineAccountGuard(new MUnique.OpenMU.LoginServer.LoginServer(), servers.Object, NullLogger<OfflineAccountGuard>.Instance);
        context.Services.AddSingleton(new AccountEditOperations(provider, configurations.Object, guard, executor));
        var accountOperations = new AccountWriteOperations(provider, configurations.Object, guard, executor);
        context.Services.AddSingleton(accountOperations);
        context.Services.AddSingleton(new PlayerWriteOperations(servers.Object, guard, accountOperations, executor));
        context.Services.AddSingleton(Mock.Of<IToastService>());
        context.Services.AddSingleton<IModalService>(new TestModalService(true));
        context.Services.AddSingleton<LoadingOverlayService>();
        context.Services.AddSingleton<NavigationHistory>();
        context.Services.AddSingleton<IChangeNotificationService, ChangeNotificationService>();
        context.ComponentFactories.AddStub<AutoFields>();
        context.Renderer.SetRendererInfo(new RendererInfo("Server", true));

        var page = context.Render<EditAccount>(p => p
            .Add(e => e.AccountId, accountId)
            .Add(e => e.TypeString, typeof(Account).FullName!)
            .Add(e => e.Id, accountId));
        page.WaitForState(() => page.FindAll(".form-actions").Count == 1);
        Assert.That(page.FindAll(".form-actions button.btn-danger"), Has.Count.EqualTo(1), "The account can be deleted.");
        return page.FindAll(".form-actions a").Select(a => a.GetAttribute("href")).ToArray();
    }
}
