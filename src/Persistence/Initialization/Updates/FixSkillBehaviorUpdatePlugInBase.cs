// <copyright file="FixSkillBehaviorUpdatePlugInBase.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Persistence.Initialization.Skills;

/// <summary>
/// Updates elemental modifiers and movement settings for Rage Fighter skills and their master skills.
/// </summary>
public abstract class FixSkillBehaviorUpdatePlugInBase : UpdatePlugInBase
{
    /// <inheritdoc />
    public override string Name => PlugInResources.FixSkillBehaviorUpdatePlugInBase_Name;

    /// <inheritdoc />
    public override string Description => PlugInResources.FixSkillBehaviorUpdatePlugInBase_Description;

    /// <inheritdoc />
    public override bool IsMandatory => true;

    /// <inheritdoc />
    public override DateTime CreatedAt => new(2026, 12, 3, 11, 46, 51, DateTimeKind.Utc);

    /// <inheritdoc />
    protected override ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
    {
        if (gameConfiguration.Skills.FirstOrDefault(s => s.Number == (short)SkillNumber.Cometfall) is { } cometfall)
        {
            cometfall.ElementalModifierTarget = Stats.LightningResistance.GetPersistent(gameConfiguration);
            cometfall.SkipElementalModifier = true;
        }

        this.UpdateVersionSpecificSkills(gameConfiguration);
        return ValueTask.CompletedTask;
    }

    /// <summary>
    /// Updates behavior which only exists in a specific game version.
    /// </summary>
    /// <param name="gameConfiguration">The game configuration.</param>
    protected virtual void UpdateVersionSpecificSkills(GameConfiguration gameConfiguration)
    {
    }
}
