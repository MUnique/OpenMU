// <copyright file="EditAccountPageTests.cs" company="MUnique">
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
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.AdminPanel.Pages;
using MUnique.OpenMU.Web.Shared.Components.Modal;
using MUnique.OpenMU.Web.Shared.Components.Toast;
using MUnique.OpenMU.Web.Shared.Services;
using MUnique.OpenMU.Web.Tests.AdminAuth;
using MUnique.OpenMU.Web.Tests.Mcp;
using MUnique.OpenMU.Web.Tests.NetworkAnalyzer;

/// <summary>Verifies that the account editor respects who holds the account.</summary>
[TestFixture]
public sealed class EditAccountPageTests
{
    /// <summary>The editor is locked and offers to disconnect while the player is online, and usable otherwise.</summary>
    /// <param name="isOnline">Whether the player is online.</param>
    [TestCase(true)]
    [TestCase(false)]
    public async Task EditorIsLockedWhileOnlineAsync(bool isOnline)
    {
        using var context = new BunitContext();
        var account = new Persistence.BasicModel.Account { Id = Guid.NewGuid(), LoginName = "tester" };
        var configuration = new GameConfiguration();
        var login = new MUnique.OpenMU.LoginServer.LoginServer();
        if (isOnline)
        {
            await login.TryLoginAsync("tester", 2).ConfigureAwait(false);
        }

        var playerContext = new Mock<IPlayerContext>();
        playerContext.Setup(c => c.GetByIdAsync<Account>(account.Id, It.IsAny<CancellationToken>())).ReturnsAsync(account);
        var persistence = new Mock<IPersistenceContextProvider>();
        persistence.Setup(p => p.CreateNewPlayerContext(configuration)).Returns(playerContext.Object);
        var configurations = new Mock<IDataSource<GameConfiguration>>();
        configurations.Setup(s => s.GetOwnerAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(configuration);
        var server = new Mock<IGameServer>();
        server.SetupGet(s => s.Id).Returns(2);
        server.Setup(s => s.DisconnectAccountAsync("tester")).Returns(async () =>
        {
            await login.LogOffAsync("tester", 2).ConfigureAwait(false);
            return true;
        });
        var servers = new Mock<IServerProvider>();
        servers.SetupGet(s => s.Servers).Returns(new List<IManageableServer> { server.Object });
        var executor = AdminOperationTestServices.CreateExecutor();
        var guard = new OfflineAccountGuard(login, servers.Object, NullLogger<OfflineAccountGuard>.Instance);
        context.AddAdministratorAuthorization();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddSingleton(new AccountEditOperations(persistence.Object, configurations.Object, guard, executor));
        var accountOperations = new AccountWriteOperations(persistence.Object, configurations.Object, guard, executor);
        context.Services.AddSingleton(accountOperations);
        context.Services.AddSingleton(new PlayerWriteOperations(servers.Object, guard, accountOperations, executor));
        context.Services.AddSingleton<IDataSource<Account>>(new AccountDataSource(NullLogger<AccountDataSource>.Instance, persistence.Object, configurations.Object));
        context.Services.AddSingleton(configurations.Object);
        context.Services.AddSingleton(persistence.Object);
        context.Services.AddSingleton(Mock.Of<IToastService>());
        context.Services.AddSingleton<IModalService>(new TestModalService(true));
        context.Services.AddSingleton<LoadingOverlayService>();
        context.Services.AddSingleton<NavigationHistory>();
        context.Services.AddSingleton(Mock.Of<ILookupController>());
        context.Services.AddSingleton<IChangeNotificationService, ChangeNotificationService>();

        context.Renderer.SetRendererInfo(new RendererInfo("Server", true));
        var page = context.Render<EditAccount>(p => p
            .Add(e => e.AccountId, account.Id)
            .Add(e => e.Id, account.Id)
            .Add(e => e.TypeString, typeof(Account).FullName!));
        page.WaitForState(() => page.FindAll("fieldset").Count > 0);
        Assert.That(page.Find("fieldset").HasAttribute("disabled"), Is.EqualTo(isOnline));
        Assert.That(page.FindAll("button.btn-warning"), Has.Count.EqualTo(isOnline ? 1 : 0));
        if (isOnline)
        {
            await page.Find("button.btn-warning").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs()).ConfigureAwait(false);
            page.WaitForState(() => page.FindAll("fieldset").Any(f => !f.HasAttribute("disabled")), TimeSpan.FromSeconds(10));
            Assert.That(page.FindAll("button.btn-warning"), Is.Empty);
        }
    }
}
