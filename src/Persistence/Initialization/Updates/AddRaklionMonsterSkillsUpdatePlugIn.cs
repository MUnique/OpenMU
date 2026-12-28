// <copyright file="AddRaklionMonsterSkillsUpdatePlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence.Initialization.Properties;
using MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix.Maps;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// This update adds the special skills to the monsters of Raklion.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.AddRaklionMonsterSkillsUpdatePlugIn_Name), Description = nameof(PlugInResources.AddRaklionMonsterSkillsUpdatePlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("A12A69B3-87A7-4B37-844C-6DBFECDDC73B")]
public class AddRaklionMonsterSkillsUpdatePlugIn : UpdatePlugInBase
{
    /// <inheritdoc />
    public override string Name => PlugInResources.AddRaklionMonsterSkillsUpdatePlugIn_Name;

    /// <inheritdoc />
    public override string Description => PlugInResources.AddRaklionMonsterSkillsUpdatePlugIn_Description;

    /// <inheritdoc />
    public override string DataInitializationKey => VersionSeasonSix.DataInitialization.Id;

    /// <inheritdoc />
    public override bool IsMandatory => false;

    /// <inheritdoc />
    public override DateTime CreatedAt => new(2026, 12, 27, 0, 0, 0, DateTimeKind.Utc);

    /// <inheritdoc />
    protected override ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
    {
        RaklionMonsterSkills.Apply(context, gameConfiguration);
        return ValueTask.CompletedTask;
    }
}
