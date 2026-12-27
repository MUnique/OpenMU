// <copyright file="SetSummonedMonstersPlugIn095d.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.Persistence.Initialization.Properties;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Assigns the summoned monsters to the summon skills of version 0.95d.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.SetSummonedMonstersPlugIn_Name), Description = nameof(PlugInResources.SetSummonedMonstersPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("FFA4099A-D47F-48D6-A3C9-81412554F23F")]
public class SetSummonedMonstersPlugIn095d : SetSummonedMonstersPlugInBase
{
    /// <inheritdoc />
    public override string DataInitializationKey => Version095d.DataInitialization.Id;
}
