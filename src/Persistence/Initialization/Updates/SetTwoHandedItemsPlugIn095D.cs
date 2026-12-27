// <copyright file="SetTwoHandedItemsPlugIn095D.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.Persistence.Initialization.Properties;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Sets the two-handed items of version 0.95d.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.SetTwoHandedItemsPlugIn_Name), Description = nameof(PlugInResources.SetTwoHandedItemsPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("24997E84-162C-46AF-A11B-8DA314C62718")]
public class SetTwoHandedItemsPlugIn095D : SetTwoHandedItemsPlugInBase
{
    /// <inheritdoc />
    public override string DataInitializationKey => Version095d.DataInitialization.Id;
}
