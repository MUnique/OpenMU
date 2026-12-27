// <copyright file="TypeNameFactoryRegistry.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using System.Collections.Concurrent;
using System.Reflection;
using MUnique.OpenMU.Annotations;

/// <summary>
/// Provides access to the factories which are registered by the loaded assemblies with a <see cref="TypeNameFactoryRegistrationAttribute"/>.
/// </summary>
internal static class TypeNameFactoryRegistry
{
    /// <summary>
    /// The registered factories of the assemblies.
    /// </summary>
    private static readonly ConcurrentDictionary<Assembly, IReadOnlyList<object>> Factories = new();

    /// <summary>
    /// Gets the registered factories of the specified type.
    /// </summary>
    /// <remarks>
    /// The loaded assemblies are determined at each call, because assemblies with external plugins may be loaded later.
    /// </remarks>
    /// <typeparam name="TFactory">The type of the factory.</typeparam>
    /// <param name="logger">The logger for the factories which can't be created.</param>
    /// <returns>The registered factories, in the order in which their assemblies have been loaded.</returns>
    public static IEnumerable<TFactory> GetFactories<TFactory>(ILogger? logger)
    {
        return AppDomain.CurrentDomain.GetAssemblies()
            .SelectMany(assembly => Factories.GetOrAdd(assembly, CreateFactories, logger))
            .OfType<TFactory>();
    }

    /// <summary>
    /// Creates the registered factories of the assembly. A faulty assembly or factory is logged and left out,
    /// so that it doesn't affect the other ones.
    /// </summary>
    /// <param name="assembly">The assembly.</param>
    /// <param name="logger">The logger.</param>
    /// <returns>The created factories.</returns>
    internal static IReadOnlyList<object> CreateFactories(Assembly assembly, ILogger? logger)
    {
        var factories = new List<object>();
        try
        {
            foreach (var attribute in assembly.GetCustomAttributes<TypeNameFactoryRegistrationAttribute>())
            {
                try
                {
                    factories.Add(Activator.CreateInstance(attribute.FactoryType)!);
                }
                catch (Exception ex)
                {
                    logger?.LogError(ex, "Could not create the factory {FactoryType} of assembly {Assembly}. Its types can't be found by their names.", attribute.FactoryType, assembly.FullName);
                }
            }
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "Could not read the registered factories of assembly {Assembly}. Its types can't be found by their names.", assembly.FullName);
        }

        return factories;
    }
}
