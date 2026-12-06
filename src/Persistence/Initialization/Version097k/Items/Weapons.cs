// <copyright file="Weapons.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Version097k.Items;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.Initialization.CharacterClasses;

/// <summary>
/// Initializer for the weapons of version 0.97k.
/// </summary>
/// <remarks>
/// Compared to version 0.95d, it adds the weapons which the client of 0.97k supports.
/// Most of them have the same values as in season 6, with these exceptions, where the client of 0.97k has different data:
/// the weapons of the archangel have less damage, and the item (2, 8) is the 'Mace of the King' instead of the 'Battle Scepter' of the dark lord.
/// </remarks>
internal class Weapons : Version095d.Items.Weapons
{
    /// <summary>
    /// Initializes a new instance of the <see cref="Weapons"/> class.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <param name="gameConfiguration">The game configuration.</param>
    public Weapons(IContext context, GameConfiguration gameConfiguration)
        : base(context, gameConfiguration)
    {
    }

    /// <inheritdoc />
    public override void Initialize()
    {
        base.Initialize();

        this.CreateWeapon(0, 19, 0, 22, 1, 4, false, LocalizedString.FromResource(() => ItemNames.DivineSwordOfArchangel), 86, 120, 130, 35, 168, 0, 0, 140, 50, 0, 0, CharacterClasses.DarkKnight | CharacterClasses.MagicGladiator);
        this.CreateWeapon(0, 20, 0, 22, 1, 4, true, LocalizedString.FromResource(() => ItemNames.KnightBlade), 140, 107, 115, 35, 90, 0, 0, 116, 38, 0, 0, CharacterClasses.BladeKnight);
        this.CreateWeapon(0, 31, 0, 56, 2, 4, true, LocalizedString.FromResource(() => ItemNames.RuneBlade), 100, 104, 130, 35, 93, 104, 0, 135, 62, 9, 0, CharacterClasses.MagicGladiator);
        this.CreateWeapon(2, 7, 0, 0, 1, 3, true, LocalizedString.FromResource(() => ItemNames.ElementalMace), 90, 62, 80, 50, 50, 0, 0, 15, 42, 0, 0, CharacterClasses.MuseElf);
        this.CreateWeapon(2, 8, 0, 19, 1, 3, true, LocalizedString.FromResource(() => ItemNames.MaceOfTheKing), 40, 40, 51, 20, 40, 0, 0, 120, 0, 0, 0, CharacterClasses.DarkWizard | CharacterClasses.DarkKnight | CharacterClasses.FairyElf | CharacterClasses.MagicGladiator);
        this.CreateWeapon(3, 10, 0, 22, 2, 4, true, LocalizedString.FromResource(() => ItemNames.DragonSpear), 92, 112, 140, 35, 85, 0, 0, 170, 60, 0, 0, CharacterClasses.BladeKnight);
        this.CreateWeapon(4, 18, 0, 24, 2, 3, false, LocalizedString.FromResource(() => ItemNames.DivineCrossbowOfArchangel), 100, 144, 166, 35, 200, 0, 0, 40, 110, 0, 0, CharacterClasses.FairyElf);
        this.CreateWeapon(5, 10, 0, 0, 1, 4, false, LocalizedString.FromResource(() => ItemNames.DivineStaffOfArchangel), 104, 53, 55, 20, 182, 106, 0, 36, 4, 0, 0, CharacterClasses.DarkWizard | CharacterClasses.MagicGladiator);
    }
}
