// <copyright file="FixMaximumFruitPointsPlugIn095D.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.Persistence.Initialization.Properties;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Sets the calculation of the maximum fruit points of the character classes of version 0.95d.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.FixMaximumFruitPointsPlugIn_Name), Description = nameof(PlugInResources.FixMaximumFruitPointsPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("635945BB-3657-4762-B8A6-A9C903E65E43")]
public class FixMaximumFruitPointsPlugIn095D : FixMaximumFruitPointsPlugInBase
{
    /// <inheritdoc />
    public override string DataInitializationKey => Version095d.DataInitialization.Id;
}
