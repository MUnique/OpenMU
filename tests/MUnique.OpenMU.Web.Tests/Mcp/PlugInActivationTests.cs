// <copyright file="PlugInActivationTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Mcp;

using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.PlugIns;
using MUnique.OpenMU.Web.AdminPanel.Operations;

/// <summary>Verifies that activating a plugin installs its data as one audited operation.</summary>
[TestFixture]
public sealed class PlugInActivationTests
{
    private static readonly Guid TestPlugInId = typeof(ActivationPlugin).GUID;

    /// <summary>Activating a plugin installs its data and records the ownership in the same save.</summary>
    [Test]
    public async Task ActivationInstallsDataAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        var configuration = await CreateConfigurationAsync(provider).ConfigureAwait(false);
        var source = CreateSource(configuration);
        var audit = new InMemoryAdminAuditRepository();
        var confirmations = new AdminChangeConfirmation(TimeProvider.System);
        var writes = CreateWrites(provider, source.Object, new ActivationDataSource(fail: false), audit, confirmations);

        var preview = await writes.SetActiveAsync(TestPlugInId, true, false, null, default).ConfigureAwait(false);
        Assert.That(preview["restartRequired"]!.GetValue<bool>(), Is.True);

        using (var context = provider.CreateNewContext())
        {
            var beforeApply = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            Assert.That(beforeApply.Items.Any(item => item.Group == ActivationDataSource.Group && item.Number == ActivationDataSource.Number), Is.False);
        }

        await writes.SetActiveAsync(TestPlugInId, true, true, preview["confirmationToken"]!.GetValue<string>(), default).ConfigureAwait(false);

        using (var context = provider.CreateNewContext())
        {
            var installedConfiguration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
            var ownership = (await context.GetAsync<PlugInDataOwnership>().ConfigureAwait(false)).Single();
            var installation = (await context.GetAsync<PlugInDataInstallation>().ConfigureAwait(false)).Single();
            Assert.That(installedConfiguration.PlugInConfigurations.Single(entry => entry.TypeId == TestPlugInId).IsActive, Is.True);
            Assert.That(installedConfiguration.Items.Single(item => item.Group == ActivationDataSource.Group).Number, Is.EqualTo(ActivationDataSource.Number));
            Assert.That(ownership.PlugInId, Is.EqualTo(TestPlugInId));
            Assert.That(installation.PlugInId, Is.EqualTo(TestPlugInId));
        }

        source.Verify(s => s.InvalidateAsync(), Times.Once);
        Assert.That((await audit.ReadAsync(0, 100).ConfigureAwait(false)).Items.Single().Outcome, Is.EqualTo("Succeeded"));
    }

    /// <summary>A failing install aborts the activation before its registry is saved and is audited as failed.</summary>
    [Test]
    public async Task FailedInstallAbortsActivationAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();
        var configuration = await CreateConfigurationAsync(provider).ConfigureAwait(false);
        var source = CreateSource(configuration);
        var audit = new InMemoryAdminAuditRepository();
        var confirmations = new AdminChangeConfirmation(TimeProvider.System);
        var writes = CreateWrites(provider, source.Object, new ActivationDataSource(fail: true), audit, confirmations);

        var preview = await writes.SetActiveAsync(TestPlugInId, true, false, null, default).ConfigureAwait(false);
        Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await writes.SetActiveAsync(TestPlugInId, true, true, preview["confirmationToken"]!.GetValue<string>(), default).ConfigureAwait(false));

        using var context = provider.CreateNewContext();
        Assert.That(await context.GetAsync<PlugInDataInstallation>().ConfigureAwait(false), Is.Empty);
        Assert.That(await context.GetAsync<PlugInDataOwnership>().ConfigureAwait(false), Is.Empty);
        Assert.That((await audit.ReadAsync(0, 100).ConfigureAwait(false)).Items.Single().Outcome, Is.EqualTo("Failed"));
    }

    private static PluginWriteOperations CreateWrites(
        InMemoryPersistenceContextProvider provider,
        IDataSource<GameConfiguration> source,
        IPlugInDataSource dataSource,
        InMemoryAdminAuditRepository audit,
        AdminChangeConfirmation confirmations)
    {
        var manager = new PlugInManager([], NullLoggerFactory.Instance, null, null);
        manager.RegisterPlugIn<IPeriodicTaskPlugIn, ActivationPlugin>();
        return new PluginWriteOperations(
            provider,
            source,
            manager,
            new PlugInDataService(provider, [dataSource]),
            AdminOperationTestServices.CreateExecutor(audit: audit),
            confirmations,
            new AdminWriteSettings { ReadOnly = false });
    }

    private static Mock<IDataSource<GameConfiguration>> CreateSource(GameConfiguration configuration)
    {
        var source = new Mock<IDataSource<GameConfiguration>>();
        source.Setup(s => s.GetOwnerAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(configuration);
        return source;
    }

    private static async Task<GameConfiguration> CreateConfigurationAsync(InMemoryPersistenceContextProvider provider)
    {
        using var context = provider.CreateNewContext();
        var configuration = context.CreateNew<GameConfiguration>();
        var plugInConfiguration = context.CreateNew<PlugInConfiguration>();
        plugInConfiguration.TypeId = TestPlugInId;
        plugInConfiguration.IsActive = false;
        configuration.PlugInConfigurations.Add(plugInConfiguration);
        await context.SaveChangesAsync().ConfigureAwait(false);
        return configuration;
    }

    /// <summary>A plugin with a data source, without a custom configuration.</summary>
    [Guid("7D2A4C18-6B35-4F92-8E41-9C3B5A7D1F60")]
    public sealed class ActivationPlugin : IPeriodicTaskPlugIn
    {
        /// <inheritdoc />
        public ValueTask ExecuteTaskAsync(MUnique.OpenMU.GameLogic.GameContext gameContext) => ValueTask.CompletedTask;

        /// <inheritdoc />
        public void ForceStart()
        {
            // This test plugin has no periodic work to schedule.
        }
    }

    private sealed class ActivationDataSource(bool fail) : IPlugInDataSource
    {
        public const byte Group = 17;

        public const short Number = 902;

        public Guid PlugInId => TestPlugInId;

        public int DataVersion => 1;

        public bool IsApplicable(GameConfiguration configuration)
        {
            _ = configuration;
            return true;
        }

        public ValueTask DefineAsync(IPlugInDataScope scope)
        {
            if (fail)
            {
                throw new InvalidOperationException("Synthetic install failure.");
            }

            scope.EnsureIn(
                scope.Configuration.Items,
                "activation-item",
                existing => existing.Group == Group && existing.Number == Number,
                created =>
                {
                    created.Group = Group;
                    created.Number = Number;
                    created.Name = "Activation item";
                });
            return default;
        }
    }
}
