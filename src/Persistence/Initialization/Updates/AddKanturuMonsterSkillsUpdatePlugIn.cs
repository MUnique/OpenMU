// <copyright file="AddKanturuMonsterSkillsUpdatePlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence.Initialization.Properties;
using MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix.Maps;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// This update adds the special skills to the monsters of Kanturu.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.AddKanturuMonsterSkillsUpdatePlugIn_Name), Description = nameof(PlugInResources.AddKanturuMonsterSkillsUpdatePlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("3A2433F8-E500-4EA5-A122-BD9FE5E92D35")]
public class AddKanturuMonsterSkillsUpdatePlugIn : UpdatePlugInBase
{
    /// <inheritdoc />
    public override string Name => PlugInResources.AddKanturuMonsterSkillsUpdatePlugIn_Name;

    /// <inheritdoc />
    public override string Description => PlugInResources.AddKanturuMonsterSkillsUpdatePlugIn_Description;

    /// <inheritdoc />
    public override string DataInitializationKey => VersionSeasonSix.DataInitialization.Id;

    /// <inheritdoc />
    public override bool IsMandatory => false;

    /// <inheritdoc />
    public override DateTime CreatedAt => new(2026, 12, 28, 0, 0, 0, DateTimeKind.Utc);

    /// <inheritdoc />
    protected override ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
    {
        KanturuMonsterSkills.Apply(context, gameConfiguration);
        return ValueTask.CompletedTask;
    }
}
