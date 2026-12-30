// <copyright file="FixElfSummonSkillRequirementsPlugIn095D.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.Persistence.Initialization.Properties;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Corrects the elf summon skill energy requirements of version 0.95d.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.FixElfSummonSkillRequirementsPlugIn_Name), Description = nameof(PlugInResources.FixElfSummonSkillRequirementsPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("F40E9964-40B7-40BB-82FD-C53B0336A039")]
public class FixElfSummonSkillRequirementsPlugIn095D : FixElfSummonSkillRequirementsPlugInBase
{
    /// <inheritdoc />
    public override string DataInitializationKey => Version095d.DataInitialization.Id;
}
