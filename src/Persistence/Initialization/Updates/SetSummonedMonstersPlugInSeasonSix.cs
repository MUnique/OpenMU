// <copyright file="SetSummonedMonstersPlugInSeasonSix.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.Persistence.Initialization.Properties;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Assigns the summoned monsters to the summon skills of version season 6.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.SetSummonedMonstersPlugIn_Name), Description = nameof(PlugInResources.SetSummonedMonstersPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("C431DD4E-1C35-4176-A917-609F3B558809")]
public class SetSummonedMonstersPlugInSeasonSix : SetSummonedMonstersPlugInBase
{
    /// <inheritdoc />
    public override string DataInitializationKey => VersionSeasonSix.DataInitialization.Id;
}
