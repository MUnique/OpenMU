// <copyright file="FixMaximumFruitPointsPlugInSeasonSix.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.Persistence.Initialization.Properties;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Sets the calculation of the maximum fruit points of the character classes of season 6.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.FixMaximumFruitPointsPlugIn_Name), Description = nameof(PlugInResources.FixMaximumFruitPointsPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("8FB32C2C-CBEE-4DEC-BC08-4260BF157F4A")]
public class FixMaximumFruitPointsPlugInSeasonSix : FixMaximumFruitPointsPlugInBase
{
    /// <inheritdoc />
    public override string DataInitializationKey => VersionSeasonSix.DataInitialization.Id;
}
