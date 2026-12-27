// <copyright file="SetSummonedMonstersPlugIn075.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.Persistence.Initialization.Properties;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Assigns the summoned monsters to the summon skills of version 0.75.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.SetSummonedMonstersPlugIn_Name), Description = nameof(PlugInResources.SetSummonedMonstersPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("5BAAC86C-B361-417B-B251-27557DD32FF2")]
public class SetSummonedMonstersPlugIn075 : SetSummonedMonstersPlugInBase
{
    /// <inheritdoc />
    public override string DataInitializationKey => Version075.DataInitialization.Id;
}
