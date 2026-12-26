// <copyright file="PlugInTypeCatalog.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence;

using System.ComponentModel.DataAnnotations;
using System.Reflection;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Resolves plug-in types, configuration update types and entity types from the loaded assemblies.
/// </summary>
/// <remarks>
/// The plug-in types are discovered through <see cref="PlugInManager.DiscoverPlugInTypes"/>, so that generated
/// plug-in registries are used wherever they exist. This keeps the plug-in data service consistent with the
/// plug-in catalog and avoids a separate reflection mechanism.
/// </remarks>
public sealed class PlugInTypeCatalog
{
    private readonly object _lock = new();
    private readonly Dictionary<string, Type?> _entityTypes = new(StringComparer.Ordinal);
    private Dictionary<Guid, Type> _plugInTypes = [];
    private Dictionary<Guid, Type> _updateTypes = [];
    private int _assemblyCount = -1;

    /// <summary>
    /// Finds the plug-in type with the specified identifier.
    /// </summary>
    /// <param name="plugInId">The plug-in type identifier.</param>
    /// <returns>The plug-in type, if known; otherwise, <c>null</c>.</returns>
    public Type? FindPlugInType(Guid plugInId)
    {
        this.EnsurePlugInCatalog();
        return this._plugInTypes.GetValueOrDefault(plugInId);
    }

    /// <summary>
    /// Gets the identifiers of all known plug-in types.
    /// </summary>
    /// <returns>The known plug-in identifiers.</returns>
    public IReadOnlySet<Guid> GetKnownPlugInIds()
    {
        this.EnsurePlugInCatalog();
        return this._plugInTypes.Keys.ToHashSet();
    }

    /// <summary>
    /// Gets the identifiers of all known configuration update plug-in types.
    /// </summary>
    /// <returns>The known configuration update identifiers.</returns>
    public IReadOnlySet<Guid> GetKnownUpdateIds()
    {
        this.EnsurePlugInCatalog();
        return this._updateTypes.Keys.ToHashSet();
    }

    /// <summary>
    /// Gets the display name of a plug-in type.
    /// </summary>
    /// <param name="plugInId">The plug-in type identifier.</param>
    /// <returns>The display name, or the identifier when the plug-in type is not known.</returns>
    public string GetPlugInName(Guid plugInId)
    {
        var type = this.FindPlugInType(plugInId);
        return type?.GetCustomAttribute<DisplayAttribute>(inherit: false)?.GetName()
            ?? type?.Name
            ?? plugInId.ToString();
    }

    /// <summary>
    /// Finds the runtime entity type with the specified full name.
    /// </summary>
    /// <param name="fullName">The full name of the entity type.</param>
    /// <returns>The entity type, if known; otherwise, <c>null</c>.</returns>
    public Type? FindEntityType(string fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName))
        {
            return null;
        }

        lock (this._lock)
        {
            if (this._entityTypes.TryGetValue(fullName, out var cached))
            {
                return cached;
            }
        }

        var type = Type.GetType(fullName, throwOnError: false)
            ?? AppDomain.CurrentDomain.GetAssemblies()
                .Select(assembly => GetTypeSafely(assembly, fullName))
                .FirstOrDefault(found => found is not null);

        lock (this._lock)
        {
            this._entityTypes[fullName] = type;
        }

        return type;
    }

    private static Type? GetTypeSafely(Assembly assembly, string fullName)
    {
        try
        {
            return assembly.GetType(fullName, throwOnError: false);
        }
        catch
        {
            return null;
        }
    }

    private static IEnumerable<Type> GetPlugInTypes(Assembly assembly)
    {
        try
        {
            return PlugInManager.DiscoverPlugInTypes(assembly);
        }
        catch (ReflectionTypeLoadException exception)
        {
            return exception.Types.Where(type => type is not null).Select(type => type!).Where(IsPlugIn);
        }
        catch
        {
            return [];
        }
    }

    private static bool IsPlugIn(Type type)
    {
        return !type.IsAbstract
            && !type.IsInterface
            && type.GetCustomAttribute<PlugInAttribute>() is not null;
    }

    private static bool MayContainPlugIns(Assembly assembly)
    {
        var name = assembly.FullName;
        return name is not null
            && !name.StartsWith("System", StringComparison.Ordinal)
            && !name.StartsWith("Microsoft", StringComparison.Ordinal)
            && !name.StartsWith("Nito", StringComparison.Ordinal)
            && !name.StartsWith("Blazor", StringComparison.Ordinal);
    }

    private void EnsurePlugInCatalog()
    {
        var assemblies = AppDomain.CurrentDomain.GetAssemblies();
        if (this._assemblyCount == assemblies.Length)
        {
            return;
        }

        lock (this._lock)
        {
            if (this._assemblyCount == assemblies.Length)
            {
                return;
            }

            var plugInTypes = new Dictionary<Guid, Type>();
            var updateTypes = new Dictionary<Guid, Type>();
            foreach (var assembly in assemblies)
            {
                if (!MayContainPlugIns(assembly))
                {
                    continue;
                }

                foreach (var type in GetPlugInTypes(assembly))
                {
                    var id = type.GUID;
                    if (id == Guid.Empty)
                    {
                        continue;
                    }

                    plugInTypes.TryAdd(id, type);
                    if (typeof(IConfigurationUpdatePlugIn).IsAssignableFrom(type))
                    {
                        updateTypes.TryAdd(id, type);
                    }
                }
            }

            this._plugInTypes = plugInTypes;
            this._updateTypes = updateTypes;
            this._assemblyCount = assemblies.Length;
        }
    }
}
