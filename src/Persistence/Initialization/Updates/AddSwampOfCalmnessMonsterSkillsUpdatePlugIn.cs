// <copyright file="AddSwampOfCalmnessMonsterSkillsUpdatePlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence.Initialization.Properties;
using MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix.Maps;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// This update adds the special skills to the monsters of the Swamp of Calmness.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.AddSwampOfCalmnessMonsterSkillsUpdatePlugIn_Name), Description = nameof(PlugInResources.AddSwampOfCalmnessMonsterSkillsUpdatePlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("77D8FEB9-127D-4DA8-B594-21941A1A8ABA")]
public class AddSwampOfCalmnessMonsterSkillsUpdatePlugIn : UpdatePlugInBase
{
    /// <inheritdoc />
    public override string Name => PlugInResources.AddSwampOfCalmnessMonsterSkillsUpdatePlugIn_Name;

    /// <inheritdoc />
    public override string Description => PlugInResources.AddSwampOfCalmnessMonsterSkillsUpdatePlugIn_Description;

    /// <inheritdoc />
    public override string DataInitializationKey => VersionSeasonSix.DataInitialization.Id;

    /// <inheritdoc />
    public override bool IsMandatory => false;

    /// <inheritdoc />
    public override DateTime CreatedAt => new(2026, 12, 28, 0, 0, 0, DateTimeKind.Utc);

    /// <inheritdoc />
    protected override ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
    {
        SwampOfCalmnessMonsterSkills.Apply(context, gameConfiguration);
        return ValueTask.CompletedTask;
    }
}
