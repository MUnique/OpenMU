// <copyright file="DefaultPlugInConfigurationDefaults.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// The fallback implementation of <see cref="IPlugInConfigurationDefaults"/>.
/// </summary>
/// <remarks>
/// It creates the default configuration through <see cref="ISupportDefaultCustomConfiguration.CreateDefaultConfig"/>.
/// Plug-ins whose defaults reference rows of the game configuration need the specialized implementation which
/// lives next to those game logic plug-ins and is passed to <see cref="PlugInDataService"/>.
/// </remarks>
public sealed class DefaultPlugInConfigurationDefaults : IPlugInConfigurationDefaults
{
    /// <summary>
    /// Gets the shared instance.
    /// </summary>
    public static DefaultPlugInConfigurationDefaults Instance { get; } = new();

    /// <inheritdoc />
    public object? CreateDefaultConfiguration(Type plugInType, GameConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(plugInType);
        ArgumentNullException.ThrowIfNull(configuration);

        if (!typeof(ISupportDefaultCustomConfiguration).IsAssignableFrom(plugInType)
            || plugInType.GetConstructor(Type.EmptyTypes) is null)
        {
            return null;
        }

        var plugIn = (ISupportDefaultCustomConfiguration)Activator.CreateInstance(plugInType)!;
        return plugIn.CreateDefaultConfig();
    }
}
