// <copyright file="MoveInitialItemsToConfigurationPlugInSeason6.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Moves the initial items of new characters into the plug-in configuration of a Season 6 database.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.MoveInitialItemsToConfigurationPlugIn_Name), Description = nameof(PlugInResources.MoveInitialItemsToConfigurationPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("B6B851ED-8C4E-4FF5-88C4-5A9E7387A71A")]
public class MoveInitialItemsToConfigurationPlugInSeason6 : MoveInitialItemsToConfigurationPlugInBase
{
    /// <inheritdoc />
    public override string DataInitializationKey => DataInitialization.Id;
}
