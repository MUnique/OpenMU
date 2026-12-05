// <copyright file="Orbs.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Version097k.Items;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.Initialization.CharacterClasses;
using MUnique.OpenMU.Persistence.Initialization.Skills;

/// <summary>
/// Initializer for the orbs of version 0.97k.
/// </summary>
/// <remarks>
/// Compared to version 0.95d, it adds the orbs of the skills which the client of 0.97k supports, with the same values as in season 6,
/// and the Orb of Summoning can summon a soldier at level 6.
/// </remarks>
internal class Orbs : Version095d.Items.Orbs
{
    /// <summary>
    /// Initializes a new instance of the <see cref="Orbs"/> class.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <param name="gameConfiguration">The game configuration.</param>
    public Orbs(IContext context, GameConfiguration gameConfiguration)
        : base(context, gameConfiguration)
    {
    }

    /// <inheritdoc />
    public override void Initialize()
    {
        base.Initialize();

        this.CreateOrb(12, SkillNumber.RagefulBlow, 1, LocalizedString.FromResource(() => ItemNames.OrbOfRagefulBlow), 78, 170, 0, 0, 0, 150000, CharacterClasses.BladeKnight);
        this.CreateOrb(13, SkillNumber.Impale, 1, LocalizedString.FromResource(() => ItemNames.OrbOfImpale), 20, 28, 0, 0, 0, 10000, CharacterClasses.DarkKnight | CharacterClasses.MagicGladiator);
        this.CreateOrb(14, SkillNumber.SwellLife, 1, LocalizedString.FromResource(() => ItemNames.OrbOfGreaterFortitude), 60, 120, 0, 0, 0, 43000, CharacterClasses.DarkKnight);
        this.CreateOrb(16, SkillNumber.FireSlash, 1, LocalizedString.FromResource(() => ItemNames.OrbOfFireSlash), 60, 0, 0, 320, 0, 51000, CharacterClasses.MagicGladiator);
        this.CreateOrb(17, SkillNumber.Penetration, 1, LocalizedString.FromResource(() => ItemNames.OrbOfPenetration), 64, 130, 0, 0, 0, 72000, CharacterClasses.FairyElf);
        this.CreateOrb(18, SkillNumber.IceArrow, 1, LocalizedString.FromResource(() => ItemNames.OrbOfIceArrow), 81, 0, 0, 0, 258, 195000, CharacterClasses.MuseElf);
        this.CreateOrb(19, SkillNumber.DeathStab, 1, LocalizedString.FromResource(() => ItemNames.OrbOfDeathStab), 72, 160, 0, 0, 0, 85000, CharacterClasses.BladeKnight);

        var summonOrb = this.GameConfiguration.Items.First(item => item is { Group: 12, Number: 11 });
        summonOrb.MaximumItemLevel = 6;
    }
}
