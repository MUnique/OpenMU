// <copyright file="CastleSiegeSkillRestrictionPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.CastleSiege;

using System.ComponentModel;
using System.Runtime.InteropServices;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Prevents the usage of Castle Siege skills by players who aren't on the Castle Siege map during the battle.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.CastleSiegeSkillRestrictionPlugIn_Name), Description = nameof(PlugInResources.CastleSiegeSkillRestrictionPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("020B3229-E257-44BF-9040-13FCF460B7AD")]
public class CastleSiegeSkillRestrictionPlugIn : IPlayerSkillRestrictionPlugIn, ISupportCustomConfiguration<CastleSiegeSkillConfiguration>, ISupportDefaultCustomConfiguration
{
    private static readonly CastleSiegeSkillConfiguration DefaultConfiguration = new();

    /// <inheritdoc />
    public CastleSiegeSkillConfiguration? Configuration { get; set; }

    /// <inheritdoc />
    public object CreateDefaultConfig() => new CastleSiegeSkillConfiguration();

    /// <inheritdoc />
    public void CheckSkill(Player player, Skill skill, CancelEventArgs eventArgs)
    {
        if (this.IsCastleSiegeSkill(skill) && !IsInBattle(player))
        {
            eventArgs.Cancel = true;
        }
    }

    private static bool IsInBattle(Player player)
        => CastleSiegeContextResolver.GetContext(player) is { IsEventRunning: true } context
           && context.Configuration.CastleSiegeMapDefinition is { } siegeMap
           && player.CurrentMap?.Definition.Number == siegeMap.Number;

    private bool IsCastleSiegeSkill(Skill skill)
        => skill.SkillType is SkillType.CastleSiegeSkill or SkillType.CastleSiegeSpecial
           || (this.Configuration ?? DefaultConfiguration).SkillNumbers.Contains(skill.Number);
}
