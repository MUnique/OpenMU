// <copyright file="PlugInAssemblies.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.PlugIns;

using System.Reflection;

/// <summary>
/// The assemblies in which the <see cref="PlugInManager"/> searches for plugins.
/// </summary>
/// <remarks>
/// The runtime loads a referenced assembly when one of its types is used for the first time, and the
/// <see cref="PlugInManager"/> only searches the assemblies which are loaded already. Therefore, a program has to name
/// the assemblies with its plugins before it discovers them. Otherwise, their plugins are missing without an error.
/// </remarks>
public static class PlugInAssemblies
{
    private static readonly string[] IgnoredNamePrefixes = ["System", "Microsoft", "Nito", "Blazor"];

    /// <summary>
    /// Ensures that the assemblies of the specified types are loaded, and that they contain plugins.
    /// </summary>
    /// <param name="types">One type of each assembly. It's not required that it's a plugin.</param>
    /// <exception cref="ArgumentException">The assembly of a type doesn't contain plugins.</exception>
    public static void EnsureLoaded(params Type[] types)
    {
        foreach (var type in types)
        {
            if (!PlugInManager.DiscoverPlugInTypes(type.Assembly).Any())
            {
                throw new ArgumentException($"The assembly {type.Assembly.GetName().Name} of the type {type} doesn't contain plugins.", nameof(types));
            }
        }
    }

    /// <summary>
    /// Determines whether a loaded assembly contains a plugin of the specified type.
    /// </summary>
    /// <typeparam name="TPlugIn">The type of the plugin, usually an interface.</typeparam>
    /// <returns><c>true</c>, if a loaded assembly contains a plugin of the type; otherwise, <c>false</c>.</returns>
    public static bool ContainPlugInOf<TPlugIn>()
    {
        return GetLoaded()
            .SelectMany(PlugInManager.DiscoverLoadablePlugIns)
            .Any(plugIn => typeof(TPlugIn).IsAssignableFrom(plugIn.Type));
    }

    /// <summary>
    /// Gets the loaded assemblies which may contain plugins.
    /// </summary>
    /// <returns>The loaded assemblies which may contain plugins.</returns>
    internal static IEnumerable<Assembly> GetLoaded()
    {
        return AppDomain.CurrentDomain.GetAssemblies()
            .Where(assembly => assembly.FullName is { } name && !IgnoredNamePrefixes.Any(name.StartsWith));
    }
}
