// <copyright file="AddAidaMonsterSkillsUpdatePlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence.Initialization.Properties;
using MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix.Maps;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// This update adds the special skills to the monsters of Aida.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.AddAidaMonsterSkillsUpdatePlugIn_Name), Description = nameof(PlugInResources.AddAidaMonsterSkillsUpdatePlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("D673678D-8BAA-4B5A-AFF0-3344CA21E874")]
public class AddAidaMonsterSkillsUpdatePlugIn : UpdatePlugInBase
{
    /// <inheritdoc />
    public override string Name => PlugInResources.AddAidaMonsterSkillsUpdatePlugIn_Name;

    /// <inheritdoc />
    public override string Description => PlugInResources.AddAidaMonsterSkillsUpdatePlugIn_Description;

    /// <inheritdoc />
    public override string DataInitializationKey => VersionSeasonSix.DataInitialization.Id;

    /// <inheritdoc />
    public override bool IsMandatory => false;

    /// <inheritdoc />
    public override DateTime CreatedAt => new(2026, 12, 28, 0, 0, 0, DateTimeKind.Utc);

    /// <inheritdoc />
    protected override ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
    {
        AidaMonsterSkills.Apply(context, gameConfiguration);
        return ValueTask.CompletedTask;
    }
}
