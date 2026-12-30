// <copyright file="FixElfSummonSkillRequirementsPlugInSeasonSix.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.Persistence.Initialization.Properties;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Corrects the elf summon skill energy requirements of Season 6.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.FixElfSummonSkillRequirementsPlugIn_Name), Description = nameof(PlugInResources.FixElfSummonSkillRequirementsPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("3A1AFC0A-CA52-4C42-9F1C-E7B0A14A7FB8")]
public class FixElfSummonSkillRequirementsPlugInSeasonSix : FixElfSummonSkillRequirementsPlugInBase
{
    /// <inheritdoc />
    public override string DataInitializationKey => VersionSeasonSix.DataInitialization.Id;
}
