// <copyright file="FixSkillBehaviorUpdatePlugIn095d.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Updates blast elemental for game version 0.95d.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.FixSkillBehaviorUpdatePlugInBase_Name), Description = nameof(PlugInResources.FixSkillBehaviorUpdatePlugInBase_Description), ResourceType = typeof(PlugInResources))]
[Guid("436a9159-1b90-47b8-a914-a9f56b30f54f")]
public class FixSkillBehaviorUpdatePlugIn095d : FixSkillBehaviorUpdatePlugInBase
{
    /// <inheritdoc />
    public override string DataInitializationKey => Version095d.DataInitialization.Id;
}
