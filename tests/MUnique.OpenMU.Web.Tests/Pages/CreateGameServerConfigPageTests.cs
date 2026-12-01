// <copyright file="CreateGameServerConfigPageTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Pages;

using System.Threading;
using Bunit;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.Web.AdminPanel.Auth;
using MUnique.OpenMU.Web.AdminPanel.Pages;
using MUnique.OpenMU.Web.Shared.Components.Form;
using MUnique.OpenMU.Web.Shared.Components.Modal;
using MUnique.OpenMU.Web.Shared.Components.Toast;
using MUnique.OpenMU.Web.Shared.Services;

/// <summary>
/// Tests for the <see cref="CreateGameServerConfig"/> page.
/// </summary>
[TestFixture]
public class CreateGameServerConfigPageTests
{
    private BunitContext _context = null!;

    /// <summary>
    /// Sets up the page services and a game server which listens with one endpoint per game client definition.
    /// </summary>
    [SetUp]
    public void SetUp()
    {
        var persistenceContextProvider = new InMemoryPersistenceContextProvider();
        using (var context = persistenceContextProvider.CreateNewConfigurationContext())
        {
            var server = context.CreateNew<GameServerDefinition>();
            foreach (var port in new[] { 45901, 45902 })
            {
                var endpoint = context.CreateNew<GameServerEndpoint>();
                endpoint.NetworkPort = port;
                server.Endpoints.Add(endpoint);
            }
        }

        var gameConfigurationSource = new Mock<IDataSource<GameConfiguration>>();
        gameConfigurationSource
            .Setup(s => s.GetOwnerAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GameConfiguration());

        this._context = new BunitContext();
        this._context.Services.AddSingleton<IPersistenceContextProvider>(persistenceContextProvider);
        this._context.Services.AddSingleton(gameConfigurationSource.Object);
        this._context.Services.AddSingleton(new AdminPolicyGuard(Mock.Of<AuthenticationStateProvider>(), Mock.Of<IAuthorizationService>()));
        this._context.Services.AddSingleton(Mock.Of<IGameServerInstanceManager>());
        this._context.Services.AddSingleton(Mock.Of<IModalService>());
        this._context.Services.AddSingleton(Mock.Of<IToastService>());
        this._context.Services.AddSingleton<LoadingOverlayService>();
        this._context.ComponentFactories.AddStub<MUnique.OpenMU.Web.Shared.Components.Breadcrumb>();
        this._context.ComponentFactories.AddStub<AutoForm<CreateGameServerConfig.GameServerViewModel>>();
    }

    /// <summary>
    /// Disposes the test context.
    /// </summary>
    [TearDown]
    public void TearDown() => this._context.Dispose();

    /// <summary>
    /// The suggested network port isn't used by any endpoint of an existing game server, also not by one which isn't the first of its server.
    /// </summary>
    [Test]
    public void SuggestedNetworkPortIsNotUsedBySecondEndpoint()
    {
        var cut = this._context.Render<CreateGameServerConfig>();

        cut.WaitForAssertion(() =>
        {
            var form = cut.FindComponent<Stub<AutoForm<CreateGameServerConfig.GameServerViewModel>>>();
            Assert.That(form.Instance.Parameters.Get(p => p.Model).NetworkPort, Is.EqualTo(45903));
        });
    }
}
