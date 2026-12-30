// <copyright file="FixElfSummonSkillRequirementsPlugIn097K.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.Persistence.Initialization.Properties;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Corrects the elf summon skill energy requirements of version 0.97k.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.FixElfSummonSkillRequirementsPlugIn_Name), Description = nameof(PlugInResources.FixElfSummonSkillRequirementsPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("5F84B0CF-DF8E-4DCE-9D0B-37BFBE6E9A92")]
public class FixElfSummonSkillRequirementsPlugIn097K : FixElfSummonSkillRequirementsPlugInBase
{
    /// <inheritdoc />
    public override string DataInitializationKey => Version097k.DataInitialization.Id;
}
