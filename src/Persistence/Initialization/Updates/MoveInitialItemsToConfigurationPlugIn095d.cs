// <copyright file="MoveInitialItemsToConfigurationPlugIn095d.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.Persistence.Initialization.Version095d;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Moves the initial items of new characters into the plug-in configuration of a version 0.95d database.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.MoveInitialItemsToConfigurationPlugIn_Name), Description = nameof(PlugInResources.MoveInitialItemsToConfigurationPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("BF1D0F16-C3AB-45A9-A2EF-8BBEDF190125")]
public class MoveInitialItemsToConfigurationPlugIn095D : MoveInitialItemsToConfigurationPlugInBase
{
    /// <inheritdoc />
    public override string DataInitializationKey => DataInitialization.Id;
}
