// <copyright file="PlugInDataSourceDiscovery.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence;

using System.IO;
using System.Reflection;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Finds the <see cref="IPlugInDataSource"/> implementations of the loaded assemblies.
/// </summary>
public static class PlugInDataSourceDiscovery
{
    /// <summary>
    /// Discovers and creates all data sources of the loaded assemblies.
    /// </summary>
    /// <param name="configurations">
    /// The plug-in configurations whose external assemblies should be loaded before scanning, if not loaded yet.
    /// </param>
    /// <param name="onLoadError">Called when an external assembly could not be loaded. Thrown when not supplied.</param>
    /// <returns>The discovered data sources.</returns>
    /// <exception cref="InvalidOperationException">Two data sources claim the same plug-in identifier.</exception>
    public static IReadOnlyList<IPlugInDataSource> Discover(
        IEnumerable<PlugInConfiguration>? configurations = null,
        Action<Exception, string>? onLoadError = null)
    {
        return DiscoverWithReport(configurations, onLoadError).DataSources;
    }

    /// <summary>
    /// Discovers and creates all data sources of the loaded assemblies and reports external assembly load failures.
    /// </summary>
    /// <param name="configurations">
    /// The plug-in configurations whose external assemblies should be loaded before scanning, if not loaded yet.
    /// </param>
    /// <param name="onLoadError">Called when an external assembly could not be loaded. Thrown when not supplied.</param>
    /// <returns>The discovered data sources and the external assemblies which could not be loaded.</returns>
    /// <exception cref="InvalidOperationException">Two data sources claim the same plug-in identifier.</exception>
    public static PlugInDataSourceDiscoveryResult DiscoverWithReport(
        IEnumerable<PlugInConfiguration>? configurations = null,
        Action<Exception, string>? onLoadError = null)
    {
        var failedAssemblies = configurations is null
            ? []
            : LoadExternalAssemblies(configurations, onLoadError);

        var result = new List<IPlugInDataSource>();
        var plugInIds = new HashSet<Guid>();
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            foreach (var type in GetLoadableTypes(assembly))
            {
                if (type.IsAbstract
                    || type.IsInterface
                    || !typeof(IPlugInDataSource).IsAssignableFrom(type)
                    || type.GetConstructor(Type.EmptyTypes) is null)
                {
                    continue;
                }

                var dataSource = (IPlugInDataSource)Activator.CreateInstance(type)!;
                if (!plugInIds.Add(dataSource.PlugInId))
                {
                    throw new InvalidOperationException($"More than one data source claims the plug-in identifier {dataSource.PlugInId}: {type.FullName}.");
                }

                result.Add(dataSource);
            }
        }

        return new PlugInDataSourceDiscoveryResult(result, failedAssemblies);
    }

    private static IReadOnlyList<string> LoadExternalAssemblies(IEnumerable<PlugInConfiguration> configurations, Action<Exception, string>? onLoadError)
    {
        var failedAssemblies = new List<string>();
        var loadedAssemblies = AppDomain.CurrentDomain.GetAssemblies()
            .Select(assembly => assembly.GetName().Name)
            .Where(name => name is not null)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var assemblyName in configurations
                     .Select(configuration => configuration.ExternalAssemblyName)
                     .Where(name => !string.IsNullOrWhiteSpace(name))
                     .Select(name => name!)
                     .Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (loadedAssemblies.Contains(Path.GetFileNameWithoutExtension(assemblyName)))
            {
                continue;
            }

            try
            {
                PlugInManager.LoadExternalAssembly(assemblyName);
            }
            catch (Exception ex) when (onLoadError is not null)
            {
                failedAssemblies.Add(assemblyName);
                onLoadError(ex, assemblyName);
            }
        }

        return failedAssemblies;
    }

    private static IEnumerable<Type> GetLoadableTypes(Assembly assembly)
    {
        try
        {
            return assembly.DefinedTypes.Select(typeInfo => typeInfo.AsType());
        }
        catch (ReflectionTypeLoadException ex)
        {
            return ex.Types.WhereNotNull();
        }
        catch
        {
            return [];
        }
    }

    private static IEnumerable<Type> WhereNotNull(this IEnumerable<Type?> types)
    {
        return types.Where(type => type is not null).Select(type => type!);
    }
}
