// <copyright file="SetTwoHandedItemsPlugIn097K.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.Persistence.Initialization.Properties;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Sets the two-handed items of version 0.97k.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.SetTwoHandedItemsPlugIn_Name), Description = nameof(PlugInResources.SetTwoHandedItemsPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("20257D92-C562-434C-B367-5D01AF6DECD9")]
public class SetTwoHandedItemsPlugIn097K : SetTwoHandedItemsPlugInBase
{
    /// <inheritdoc />
    public override string DataInitializationKey => Version097k.DataInitialization.Id;
}
