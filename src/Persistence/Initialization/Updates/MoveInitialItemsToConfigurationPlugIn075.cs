// <copyright file="MoveInitialItemsToConfigurationPlugIn075.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.Persistence.Initialization.Version075;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Moves the initial items of new characters into the plug-in configuration of a version 0.75 database.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.MoveInitialItemsToConfigurationPlugIn_Name), Description = nameof(PlugInResources.MoveInitialItemsToConfigurationPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("15C00B02-846D-42D6-80DC-25DADDF15299")]
public class MoveInitialItemsToConfigurationPlugIn075 : MoveInitialItemsToConfigurationPlugInBase
{
    /// <inheritdoc />
    public override string DataInitializationKey => DataInitialization.Id;
}
