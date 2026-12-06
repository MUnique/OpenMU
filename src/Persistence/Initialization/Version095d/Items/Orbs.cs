// <copyright file="Orbs.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Version095d.Items;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.Initialization.CharacterClasses;
using MUnique.OpenMU.Persistence.Initialization.Properties;
using MUnique.OpenMU.Persistence.Initialization.Skills;

/// <summary>
/// Initializes orb items which are used to learn skills.
/// </summary>
internal class Orbs : Version075.Items.Orbs
{
    /// <summary>
    /// Initializes a new instance of the <see cref="Orbs"/> class.
    /// </summary>
    /// <param name="context">The persistence context.</param>
    /// <param name="gameConfiguration">The game configuration.</param>
    public Orbs(IContext context, GameConfiguration gameConfiguration)
        : base(context, gameConfiguration)
    {
    }

    /// <summary>
    /// Initializes all orbs.
    /// </summary>
    public override void Initialize()
    {
        base.Initialize();
        this.CreateOrb(7, SkillNumber.TwistingSlash, 1, LocalizedString.FromResource(() => ItemNames.OrbOfTwistingSlash), 47, 80, 0, 0, 0, 29000, CharacterClasses.DarkKnight | CharacterClasses.MagicGladiator);
        AllowSummonSoldier(this.GameConfiguration);
    }

    /// <summary>
    /// Raises the maximum level of the Orb of Summoning to 6, which teaches the Summon Soldier skill.
    /// </summary>
    /// <param name="gameConfiguration">The game configuration.</param>
    internal static void AllowSummonSoldier(GameConfiguration gameConfiguration)
    {
        if (gameConfiguration.Items.FirstOrDefault(item => item is { Group: 12, Number: 11 }) is { MaximumItemLevel: < 6 } summonOrb)
        {
            summonOrb.MaximumItemLevel = 6;
        }
    }
}