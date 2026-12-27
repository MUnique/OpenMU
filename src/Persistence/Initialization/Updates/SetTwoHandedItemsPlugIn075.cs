// <copyright file="SetTwoHandedItemsPlugIn075.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.Persistence.Initialization.Properties;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Sets the two-handed items of version 0.75.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.SetTwoHandedItemsPlugIn_Name), Description = nameof(PlugInResources.SetTwoHandedItemsPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("E03E6C18-3E53-471A-A35A-23BB8574C216")]
public class SetTwoHandedItemsPlugIn075 : SetTwoHandedItemsPlugInBase
{
    /// <inheritdoc />
    public override string DataInitializationKey => Version075.DataInitialization.Id;
}
