// <copyright file="FixMaximumFruitPointsPlugIn097K.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.Persistence.Initialization.Properties;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Sets the calculation of the maximum fruit points of the character classes of version 0.97k.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.FixMaximumFruitPointsPlugIn_Name), Description = nameof(PlugInResources.FixMaximumFruitPointsPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("3019C30E-B472-4972-A40B-F3E49A0ABE8B")]
public class FixMaximumFruitPointsPlugIn097K : FixMaximumFruitPointsPlugInBase
{
    /// <inheritdoc />
    public override string DataInitializationKey => Version097k.DataInitialization.Id;
}
