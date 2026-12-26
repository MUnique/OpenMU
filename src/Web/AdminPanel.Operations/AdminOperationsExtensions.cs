// <copyright file="AdminOperationsExtensions.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations;

using System.IO;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Persistence.Economy;
using MUnique.OpenMU.Persistence.Search;
using MUnique.OpenMU.PlugIns;
using MUnique.OpenMU.Web.AdminPanel.Operations.Characters;
using MUnique.OpenMU.Web.AdminPanel.Operations.Compensation;
using MUnique.OpenMU.Web.AdminPanel.Operations.Economy;
using MUnique.OpenMU.Web.AdminPanel.Operations.GlobalSearch;
using MUnique.OpenMU.Web.AdminPanel.Operations.Guilds;
using MUnique.OpenMU.Web.AdminPanel.Operations.ItemExchange;
using MUnique.OpenMU.Web.AdminPanel.Operations.Website;
using MUnique.OpenMU.Web.AdminPanel.Services;
using Nito.AsyncEx.Synchronous;

/// <summary>Registers UI independent admin read operations.</summary>
public static class AdminOperationsExtensions
{
    /// <summary>Adds the read operations to the application.</summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The same collection for further registration.</returns>
    public static IServiceCollection AddAdminReadOperations(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<AdminChangeConfirmation>();
        services.AddScoped<ConfigurationWriteOperations>();
        services.AddScoped<PluginWriteOperations>();
        services.TryAddScoped(sp =>
        {
            var contextProvider = sp.GetRequiredService<IPersistenceContextProvider>();
            var logger = sp.GetService<ILoggerFactory>()?.CreateLogger<PlugInDataService>();
            ICollection<PlugInConfiguration>? configurations = null;
            if (sp.GetService<IDataSource<GameConfiguration>>() is { } configurationSource)
            {
                try
                {
                    configurations = configurationSource.GetOwnerAsync().AsTask().WaitAndUnwrapException().PlugInConfigurations;
                }
                catch (Exception exception)
                {
                    logger?.LogDebug(exception, "Could not load the plugin configurations for external assembly discovery.");
                }
            }

            var discovery = PlugInDataSourceDiscovery.DiscoverWithReport(
                configurations,
                (exception, assemblyName) => logger?.LogWarning(exception, "Could not load external plugin assembly {AssemblyName}.", assemblyName));
            return new PlugInDataService(
                contextProvider,
                discovery.DataSources,
                logger,
                new PlugInConfigurationDefaults(),
                failedExternalAssemblies: discovery.FailedExternalAssemblies);
        });
        services.AddScoped<PlugInDataOperations>();
        services.AddScoped<ContentActivationOperations>();
        services.AddScoped<EffectTimeOperations>();
        services.AddScoped<ConfigurationTaskOperations>();
        services.AddScoped<OfflineAccountGuard>();
        services.AddScoped<AccountEditOperations>();
        services.AddScoped<OfflineCharacterEditor>();
        services.AddScoped<CharacterWriteOperations>();
        services.AddScoped<CharacterTaskOperations>();
        services.AddScoped<CharacterItemOperations>();
        services.AddScoped<AccountReadOperations>();
        services.AddScoped<CharacterReadOperations>();
        services.AddScoped<ServerReadOperations>();
        services.AddScoped<GuildReadOperations>();
        services.AddScoped<GuildWriteOperations>();
        services.AddScoped<ConfigurationReadOperations>();
        services.AddScoped<PluginReadOperations>();
        services.AddScoped<MiniGameReadOperations>();
        services.AddScoped<ItemExchangeOperations>();
        services.TryAddScoped<IAdminOperationContext, UnconfiguredAdminOperationContext>();
        services.TryAddScoped<IEffectTimeDefaultsSource, UnconfiguredEffectTimeDefaultsSource>();
        services.TryAddSingleton<IAdminAuditRepository, UnconfiguredAdminAuditRepository>();
        services.TryAddSingleton<ICompensationRepository, UnconfiguredCompensationRepository>();
        services.TryAddSingleton<IEconomyRepository, UnconfiguredEconomyRepository>();
        services.TryAddSingleton<INameSearchRepository, UnconfiguredNameSearchRepository>();
        services.AddSingleton<EconomyCensusCache>();
        services.AddSingleton<DuplicateScanCache>();
        services.AddScoped<EconomyCounter>();
        services.AddScoped<EconomyOperations>();
        services.AddSingleton<ItemNameSnapshot>();
        services.AddScoped<GlobalSearchOperations>();
        services.AddScoped<CompensationSender>();
        services.AddScoped<CompensationOperations>();
        services.TryAddSingleton<AdminWriteSettings>();
        services.TryAddSingleton<AdminAuditSettings>();
        services.TryAddSingleton<AdminLogAccess>();
        services.TryAddSingleton(new LoggingConfigurationService(Path.Combine(Directory.GetCurrentDirectory(), "appsettings.json")));
        services.AddScoped<AdminOperationExecutor>();
        services.AddScoped<ServerWriteOperations>();
        services.AddScoped<GameChannelOperations>();
        services.AddScoped<ItemSourceOperations>();
        services.AddScoped<RecipeOperations>();
        services.AddScoped<WarpOperations>();
        services.AddScoped<PlayerWriteOperations>();
        services.AddScoped<LiveGameOperations>();
        services.AddScoped<PluginAdminOperations>();
        services.AddScoped<AccountWriteOperations>();
        services.AddScoped<CashShopOperations>();
        services.AddScoped<WebsiteOperations>();
        services.AddSingleton<WebsiteRankingCache>();
        services.AddSingleton<WebsiteLoginThrottle>();
        services.AddScoped<CastleSiegeOperations>();
        services.AddScoped<LogOperations>();
        services.AddScoped<AuditReadOperations>();
        services.AddScoped<AuditWriteOperations>();
        services.AddScoped<CashShopCoinService>();
        services.AddScoped<CastleSiegeManagementService>();
        return services;
    }
}
