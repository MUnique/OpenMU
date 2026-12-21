// <copyright file="PlugInConfigurationDefaults.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Creates the default custom configurations of the game logic plug-ins, including those whose defaults reference
/// rows of the <see cref="GameConfiguration"/>.
/// </summary>
/// <remarks>
/// Initialization and the reset in the admin panel use this implementation, so that both produce the same defaults.
/// </remarks>
public sealed class PlugInConfigurationDefaults : IPlugInConfigurationDefaults
{
    /// <inheritdoc />
    public object? CreateDefaultConfiguration(Type plugInType, GameConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(plugInType);
        ArgumentNullException.ThrowIfNull(configuration);

        if (plugInType.GetConstructor(Type.EmptyTypes) is null)
        {
            return null;
        }

        if (plugInType.IsAssignableTo(typeof(IPlugInConfigurationDefaultsProvider)))
        {
            var plugIn = (IPlugInConfigurationDefaultsProvider)Activator.CreateInstance(plugInType)!;
            return plugIn.CreateDefaultConfiguration(configuration);
        }

        if (!typeof(ISupportDefaultCustomConfiguration).IsAssignableFrom(plugInType))
        {
            return null;
        }

        var defaultConfiguration = (ISupportDefaultCustomConfiguration)Activator.CreateInstance(plugInType)!;
        return defaultConfiguration.CreateDefaultConfig();
    }
}
