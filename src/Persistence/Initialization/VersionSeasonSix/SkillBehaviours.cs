// <copyright file="SkillBehaviours.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence.Initialization.Skills;

/// <summary>
/// Adds the explosion and rage settings of the skills which used to have them in code.
/// A skill which already has such settings keeps them; a skill which doesn't exist is skipped.
/// </summary>
internal static class SkillBehaviours
{
    /// <summary>
    /// Adds Fire Scream's explosion and Dark Side's rage settings.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <param name="gameConfiguration">The game configuration.</param>
    /// <param name="fireScreamExplodes">If set to <c>false</c>, Fire Scream's explosion is added switched off.</param>
    public static void Apply(IContext context, GameConfiguration gameConfiguration, bool fireScreamExplodes = true)
    {
        // Fire Scream: 30 % of the hits explode with a tenth of the dealt damage on everything within 2 of the target, 100 ms later, shown as the Explosion skill (79).
        if (gameConfiguration.Skills.FirstOrDefault(s => s.Number == (short)SkillNumber.FireScream) is { ExplosionSettings: null } fireScream)
        {
            var explosion = context.CreateNew<SkillExplosionSettings>();
            explosion.Chance = fireScreamExplodes ? 0.3 : 0;
            explosion.DamageShare = 0.1;
            explosion.Radius = 2;
            explosion.Delay = TimeSpan.FromMilliseconds(100);
            explosion.Skill = gameConfiguration.Skills.FirstOrDefault(s => s.Number == (short)SkillNumber.Explosion79);
            fireScream.ExplosionSettings = explosion;
        }

        // Dark Side: the explicit target and the nearest monsters, five at most, each hit twice, 200 ms apart.
        if (gameConfiguration.Skills.FirstOrDefault(s => s.Number == (short)SkillNumber.DarkSide) is { RageSettings: null } darkSide)
        {
            var rage = context.CreateNew<RageSkillSettings>();
            rage.MaximumNumberOfTargets = 5;
            rage.NumberOfHitsPerTarget = 2;
            rage.DelayBetweenHits = TimeSpan.FromMilliseconds(200);
            darkSide.RageSettings = rage;
        }
    }
}
