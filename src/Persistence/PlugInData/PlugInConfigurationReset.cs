// <copyright file="PlugInConfigurationReset.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence.Json;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Resets the custom configuration of a plug-in to the shared default configuration.
/// </summary>
/// <param name="typeCatalog">The type catalog used to resolve the plug-in type.</param>
/// <param name="configurationDefaults">The shared default configuration factory.</param>
internal sealed class PlugInConfigurationReset(
    PlugInTypeCatalog typeCatalog,
    IPlugInConfigurationDefaults configurationDefaults)
{
    /// <summary>
    /// Resets the custom configuration of the specified plug-in configuration.
    /// </summary>
    /// <param name="plugInConfiguration">The plug-in configuration to reset.</param>
    /// <param name="plugInId">The plug-in type identifier.</param>
    /// <param name="configuration">The game configuration which the default configuration may reference.</param>
    public void Reset(PlugInConfiguration plugInConfiguration, Guid plugInId, GameConfiguration configuration)
    {
        var plugInType = typeCatalog.FindPlugInType(plugInId);
        if (plugInType is null)
        {
            return;
        }

        if (configurationDefaults.CreateDefaultConfiguration(plugInType, configuration) is { } defaultConfiguration)
        {
            plugInConfiguration.SetConfiguration(defaultConfiguration, new IdReferenceHandler());
        }
    }
}
