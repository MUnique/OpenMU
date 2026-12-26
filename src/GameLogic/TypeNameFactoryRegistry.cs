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
    /// <returns>The registered factories, in the order in which their assemblies have been loaded.</returns>
    public static IEnumerable<TFactory> GetFactories<TFactory>()
    {
        return AppDomain.CurrentDomain.GetAssemblies()
            .SelectMany(assembly => Factories.GetOrAdd(assembly, CreateFactories))
            .OfType<TFactory>();
    }

    private static IReadOnlyList<object> CreateFactories(Assembly assembly)
    {
        return assembly.GetCustomAttributes<TypeNameFactoryRegistrationAttribute>()
            .Select(attribute => Activator.CreateInstance(attribute.FactoryType)!)
            .ToList();
    }
}
