// <copyright file="Armors.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Version097k.Items;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.Initialization.CharacterClasses;

/// <summary>
/// Initializer for the armors of version 0.97k.
/// </summary>
/// <remarks>
/// Compared to version 0.95d, it adds the Great Dragon set, the Grand Soul Shield and the Elemental Shield,
/// with the same values as in season 6.
/// </remarks>
public class Armors : Version095d.Items.Armors
{
    /// <summary>
    /// Initializes a new instance of the <see cref="Armors"/> class.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <param name="gameConfiguration">The game configuration.</param>
    public Armors(IContext context, GameConfiguration gameConfiguration)
        : base(context, gameConfiguration)
    {
    }

    /// <inheritdoc />
    public override void Initialize()
    {
        base.Initialize();
        var existingItems = this.GameConfiguration.Items.ToHashSet();

        this.CreateShield(15, 1, 0, 2, 3, LocalizedString.FromResource(() => ItemNames.GrandSoulShield), 74, 12, 55, 55, 0, 70, 23, 0, 0, 0, CharacterClasses.SoulMaster);
        this.CreateShield(16, 1, 0, 2, 2, LocalizedString.FromResource(() => ItemNames.ElementalShield), 66, 11, 28, 51, 0, 30, 60, 30, 0, 0, CharacterClasses.MuseElf);

        this.CreateArmor(21, 2, 2, 2, LocalizedString.FromResource(() => ItemNames.GreatDragonHelm), 104, 53, 86, 0, 200, 58, 0, 0, 0, CharacterClasses.BladeKnight);
        this.CreateArmor(21, 3, 2, 3, LocalizedString.FromResource(() => ItemNames.GreatDragonArmor), 126, 75, 86, 0, 200, 58, 0, 0, 0, CharacterClasses.BladeKnight);
        this.CreateArmor(21, 4, 2, 2, LocalizedString.FromResource(() => ItemNames.GreatDragonPants), 113, 65, 86, 0, 200, 58, 0, 0, 0, CharacterClasses.BladeKnight);
        this.CreateGloves(21, LocalizedString.FromResource(() => ItemNames.GreatDragonGloves), 94, 48, 6, 86, 0, 200, 58, CharacterClasses.BladeKnight);
        this.CreateBoots(21, LocalizedString.FromResource(() => ItemNames.GreatDragonBoots), 98, 50, 0, 86, 0, 200, 58, 0, 0, 0, CharacterClasses.BladeKnight);

        this.BuildSetsOfAddedItems(this.GameConfiguration.Items.Where(item => !existingItems.Contains(item)).ToList());
    }
}
