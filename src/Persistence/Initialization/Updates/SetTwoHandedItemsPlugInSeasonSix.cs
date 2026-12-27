// <copyright file="SetTwoHandedItemsPlugInSeasonSix.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.Persistence.Initialization.Properties;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Sets the two-handed items of season 6.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.SetTwoHandedItemsPlugIn_Name), Description = nameof(PlugInResources.SetTwoHandedItemsPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("70C87824-2AFB-46AF-8F4F-18B35F2D55DE")]
public class SetTwoHandedItemsPlugInSeasonSix : SetTwoHandedItemsPlugInBase
{
    /// <inheritdoc />
    public override string DataInitializationKey => VersionSeasonSix.DataInitialization.Id;
}
