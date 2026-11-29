// <copyright file="SkillBehaviours.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence.Initialization.Skills;

/// <summary>
/// Sets the explosions and target limits of the skills which used to have them in code.
/// Setting them again is harmless; a skill which doesn't exist is skipped.
/// </summary>
internal static class SkillBehaviours
{
    /// <summary>
    /// Sets Fire Scream's explosion and Dark Side's targets and hits.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <param name="gameConfiguration">The game configuration.</param>
    public static void Apply(IContext context, GameConfiguration gameConfiguration)
    {
        // Fire Scream: 30 % of the hits explode with a tenth of the dealt damage on everything within 2 of the target, 100 ms later.
        if (Settings(context, gameConfiguration, (short)SkillNumber.FireScream) is { } fireScream)
        {
            fireScream.ExplosionChance = 0.3;
            fireScream.ExplosionDamageShare = 0.1;
            fireScream.ExplosionRadius = 2;
            fireScream.ExplosionDelay = TimeSpan.FromMilliseconds(100);
        }

        // Dark Side: the explicit target and the nearest monsters, five at most, each hit twice, 200 ms apart.
        if (Settings(context, gameConfiguration, (short)SkillNumber.DarkSide) is { } darkSide)
        {
            darkSide.MaximumNumberOfTargets = 5;
            darkSide.MinimumNumberOfHitsPerTarget = 2;
            darkSide.MaximumNumberOfHitsPerTarget = 2;
            darkSide.DelayBetweenHits = TimeSpan.FromMilliseconds(200);
        }
    }

    private static AreaSkillSettings? Settings(IContext context, GameConfiguration gameConfiguration, short number)
    {
        if (gameConfiguration.Skills.FirstOrDefault(s => s.Number == number) is not { } skill)
        {
            return null;
        }

        if (skill.AreaSkillSettings is null)
        {
            // Plain settings, which change nothing else.
            skill.AreaSkillSettings = context.CreateNew<AreaSkillSettings>();
            skill.AreaSkillSettings.MinimumNumberOfHitsPerTarget = 1;
            skill.AreaSkillSettings.MaximumNumberOfHitsPerTarget = 1;
            skill.AreaSkillSettings.HitChancePerDistanceMultiplier = 1.0f;
            skill.AreaSkillSettings.ProjectileCount = 1;
        }

        return skill.AreaSkillSettings;
    }
}
