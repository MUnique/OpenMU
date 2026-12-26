// <copyright file="AdminAuthServiceCollectionExtensions.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.EntityFramework.AdminAuth;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Persistence.Economy;
using MUnique.OpenMU.Persistence.EntityFramework.Economy;
using MUnique.OpenMU.Persistence.EntityFramework.Search;
using MUnique.OpenMU.Persistence.Search;

/// <summary>
/// Extensions to register the persistence of the admin panel users.
/// </summary>
public static class AdminAuthServiceCollectionExtensions
{
    /// <summary>
    /// Adds the database backed <see cref="IAdminUserRepository"/> and <see cref="IApiKeyRepository"/>
    /// to the service collection.
    /// </summary>
    /// <remarks>
    /// It also adds the stores of the OAuth authorization server, which keeps its applications,
    /// authorizations and tokens in the <see cref="AdminPanelContext"/>.
    /// </remarks>
    /// <param name="services">The service collection.</param>
    /// <returns>The same instance, to allow chaining of further calls.</returns>
    public static IServiceCollection AddAdminUserRepository(this IServiceCollection services)
    {
        services.TryAddSingleton<IAdminUserRepository, AdminUserRepository>();
        services.TryAddSingleton<IApiKeyRepository, ApiKeyRepository>();
        services.AddSingleton<IAdminAuditRepository, AdminAuditRepository>();
        services.AddSingleton<ICompensationRepository, CompensationRepository>();
        services.TryAddScoped<AdminPanelContext>();
        services.AddOpenIddict().AddCore(options => options.UseEntityFrameworkCore().UseDbContext<AdminPanelContext>());
        return services;
    }

    /// <summary>
    /// Adds the reports and the search which query the database of the game directly. They must not be added when the
    /// game doesn't use this database, e.g. in the demo mode.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The same instance, to allow chaining of further calls.</returns>
    public static IServiceCollection AddGameDatabaseQueries(this IServiceCollection services)
    {
        services.AddSingleton<IEconomyRepository, EconomyRepository>();
        services.AddSingleton<INameSearchRepository, NameSearchRepository>();
        return services;
    }
}
