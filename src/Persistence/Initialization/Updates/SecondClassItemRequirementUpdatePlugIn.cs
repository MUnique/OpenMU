// <copyright file="SecondClassItemRequirementUpdatePlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence.Initialization.CharacterClasses;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Removes the first classes of the Dark Wizard, Dark Knight, Fairy Elf and Summoner from the items which require
/// their second class.
/// </summary>
/// <remarks>
/// The item data of the Season 6 client has a class requirement per class family: 0 = not allowed, 1 = from the first
/// class on, 2 = from the second class on, 3 = third class only. The client refuses to equip an item when the required
/// value is higher than the class step of the character, and names the second class in the tooltip. The data
/// initialization gave the items with the value 2 to the first class too, so the server accepted them.
/// Equipped items stay where they are; they just can't be equipped again before the class change.
/// </remarks>
[PlugIn]
[Display(Name = nameof(MUnique.OpenMU.Persistence.Initialization.Properties.PlugInResources.SecondClassItemRequirementUpdatePlugIn_Name), Description = nameof(MUnique.OpenMU.Persistence.Initialization.Properties.PlugInResources.SecondClassItemRequirementUpdatePlugIn_Description), ResourceType = typeof(MUnique.OpenMU.Persistence.Initialization.Properties.PlugInResources))]
[Guid("6F0B3D52-9C1E-4A87-B4D6-2E8A5C7F1D93")]
public class SecondClassItemRequirementUpdatePlugIn : UpdatePlugInBase
{
    /// <summary>
    /// The plug-in name.
    /// </summary>
    internal const string PlugInName = "Require the second class for second class items";

    /// <summary>
    /// The plug-in description.
    /// </summary>
    internal const string PlugInDescription = "This update removes the first classes of the Dark Wizard, Dark Knight, Fairy Elf and Summoner from the items which require their second class, like the Wings of Dragon.";

    /// <inheritdoc />
    public override string Name => PlugInName;

    /// <inheritdoc />
    public override string Description => PlugInDescription;

    /// <inheritdoc />
    public override string DataInitializationKey => VersionSeasonSix.DataInitialization.Id;

    /// <inheritdoc />
    public override bool IsMandatory => false;

    /// <inheritdoc />
    public override DateTime CreatedAt => new(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc);

    /// <summary>
    /// Gets the items which require the second class, with the first class which must not be qualified for them.
    /// The values come from the class requirements of the item data of the Season 6 client.
    /// </summary>
    internal static IReadOnlyList<(byte Group, short Number, CharacterClassNumber FirstClass)> SecondClassItems { get; } =
    [
        // Dark Wizard:
        (5, 9, CharacterClassNumber.DarkWizard), // Dragon Soul Staff
        (5, 11, CharacterClassNumber.DarkWizard), // Staff of Kundun
        (5, 12, CharacterClassNumber.DarkWizard), // Grand Viper Staff
        (5, 13, CharacterClassNumber.DarkWizard), // Platina Staff
        (5, 31, CharacterClassNumber.DarkWizard), // Imperial Staff
        (5, 33, CharacterClassNumber.DarkWizard), // Chromatic Staff
        (6, 15, CharacterClassNumber.DarkWizard), // Grand Soul Shield
        (6, 20, CharacterClassNumber.DarkWizard), // Guardian Shield
        (7, 18, CharacterClassNumber.DarkWizard), // Grand Soul Helm
        (7, 22, CharacterClassNumber.DarkWizard), // Dark Soul Helm
        (7, 30, CharacterClassNumber.DarkWizard), // Venom Mist Helm
        (8, 18, CharacterClassNumber.DarkWizard), // Grand Soul Armor
        (8, 22, CharacterClassNumber.DarkWizard), // Dark Soul Armor
        (8, 30, CharacterClassNumber.DarkWizard), // Venom Mist Armor
        (9, 18, CharacterClassNumber.DarkWizard), // Grand Soul Pants
        (9, 22, CharacterClassNumber.DarkWizard), // Dark Soul Pants
        (9, 30, CharacterClassNumber.DarkWizard), // Venom Mist Pants
        (10, 18, CharacterClassNumber.DarkWizard), // Grand Soul Gloves
        (10, 22, CharacterClassNumber.DarkWizard), // Dark Soul Gloves
        (10, 30, CharacterClassNumber.DarkWizard), // Venom Mist Gloves
        (11, 18, CharacterClassNumber.DarkWizard), // Grand Soul Boots
        (11, 22, CharacterClassNumber.DarkWizard), // Dark Soul Boots
        (11, 30, CharacterClassNumber.DarkWizard), // Venom Mist Boots
        (12, 4, CharacterClassNumber.DarkWizard), // Wings of Soul
        (13, 37, CharacterClassNumber.DarkWizard), // Horn of Fenrir
        (15, 14, CharacterClassNumber.DarkWizard), // Scroll of Teleport Ally
        (15, 16, CharacterClassNumber.DarkWizard), // Scroll of Decay
        (15, 17, CharacterClassNumber.DarkWizard), // Scroll of Ice Storm
        (15, 18, CharacterClassNumber.DarkWizard), // Scroll of Nova
        (15, 28, CharacterClassNumber.DarkWizard), // Scroll of Wizardry Enhance

        // Dark Knight:
        (0, 17, CharacterClassNumber.DarkKnight), // Dark Breaker
        (0, 20, CharacterClassNumber.DarkKnight), // Knight Blade
        (0, 22, CharacterClassNumber.DarkKnight), // Bone Blade
        (0, 24, CharacterClassNumber.DarkKnight), // Daybreak
        (0, 26, CharacterClassNumber.DarkKnight), // Flameberge
        (0, 27, CharacterClassNumber.DarkKnight), // Sword Breaker
        (3, 10, CharacterClassNumber.DarkKnight), // Dragon Spear
        (3, 11, CharacterClassNumber.DarkKnight), // Brova
        (6, 17, CharacterClassNumber.DarkKnight), // Crimson Glory
        (7, 17, CharacterClassNumber.DarkKnight), // Dark Phoenix Helm
        (7, 21, CharacterClassNumber.DarkKnight), // Great Dragon Helm
        (7, 29, CharacterClassNumber.DarkKnight), // Dragon Knight Helm
        (8, 17, CharacterClassNumber.DarkKnight), // Dark Phoenix Armor
        (8, 21, CharacterClassNumber.DarkKnight), // Great Dragon Armor
        (8, 29, CharacterClassNumber.DarkKnight), // Dragon Knight Armor
        (9, 17, CharacterClassNumber.DarkKnight), // Dark Phoenix Pants
        (9, 21, CharacterClassNumber.DarkKnight), // Great Dragon Pants
        (9, 29, CharacterClassNumber.DarkKnight), // Dragon Knight Pants
        (10, 17, CharacterClassNumber.DarkKnight), // Dark Phoenix Gloves
        (10, 21, CharacterClassNumber.DarkKnight), // Great Dragon Gloves
        (10, 29, CharacterClassNumber.DarkKnight), // Dragon Knight Gloves
        (11, 17, CharacterClassNumber.DarkKnight), // Dark Phoenix Boots
        (11, 21, CharacterClassNumber.DarkKnight), // Great Dragon Boots
        (11, 29, CharacterClassNumber.DarkKnight), // Dragon Knight Boots
        (12, 5, CharacterClassNumber.DarkKnight), // Wings of Dragon
        (12, 12, CharacterClassNumber.DarkKnight), // Orb of Rageful Blow
        (12, 19, CharacterClassNumber.DarkKnight), // Orb of Death Stab
        (12, 44, CharacterClassNumber.DarkKnight), // Crystal of Destruction
        (13, 37, CharacterClassNumber.DarkKnight), // Horn of Fenrir

        // Fairy Elf:
        (2, 7, CharacterClassNumber.FairyElf), // Elemental Mace
        (2, 16, CharacterClassNumber.FairyElf), // Frost Mace
        (4, 17, CharacterClassNumber.FairyElf), // Celestial Bow
        (4, 19, CharacterClassNumber.FairyElf), // Great Reign Crossbow
        (4, 20, CharacterClassNumber.FairyElf), // Arrow Viper Bow
        (4, 21, CharacterClassNumber.FairyElf), // Sylph Wind Bow
        (4, 22, CharacterClassNumber.FairyElf), // Albatross Bow
        (4, 23, CharacterClassNumber.FairyElf), // Dark Stinger
        (4, 24, CharacterClassNumber.FairyElf), // Aileen Bowr
        (6, 16, CharacterClassNumber.FairyElf), // Elemental Shield
        (6, 19, CharacterClassNumber.FairyElf), // Frost Barrier
        (7, 19, CharacterClassNumber.FairyElf), // Divine Helm
        (7, 24, CharacterClassNumber.FairyElf), // Red Spirit Helm
        (7, 31, CharacterClassNumber.FairyElf), // Sylphid Ray Helm
        (8, 19, CharacterClassNumber.FairyElf), // Divine Armor
        (8, 24, CharacterClassNumber.FairyElf), // Red Sprit Armor
        (8, 31, CharacterClassNumber.FairyElf), // Sylphid Ray Armor
        (9, 19, CharacterClassNumber.FairyElf), // Divine Pants
        (9, 24, CharacterClassNumber.FairyElf), // Red Spirit Pants
        (9, 31, CharacterClassNumber.FairyElf), // Sylphid Ray Pants
        (10, 19, CharacterClassNumber.FairyElf), // Divine Gloves
        (10, 24, CharacterClassNumber.FairyElf), // Red Spirit Gloves
        (10, 31, CharacterClassNumber.FairyElf), // Sylphid Ray Gloves
        (11, 19, CharacterClassNumber.FairyElf), // Divine Boots
        (11, 24, CharacterClassNumber.FairyElf), // Red Spirit Boots
        (11, 31, CharacterClassNumber.FairyElf), // Sylphid Ray Boots
        (12, 3, CharacterClassNumber.FairyElf), // Wings of Spirits
        (12, 18, CharacterClassNumber.FairyElf), // Orb of Ice Arrow
        (12, 45, CharacterClassNumber.FairyElf), // Crystal of Multi-Shot
        (12, 46, CharacterClassNumber.FairyElf), // Crystal of Recovery
        (13, 37, CharacterClassNumber.FairyElf), // Horn of Fenrir

        // Summoner:
        (5, 18, CharacterClassNumber.Summoner), // Demonic Stick
        (5, 19, CharacterClassNumber.Summoner), // Storm Blitz Stick
        (5, 20, CharacterClassNumber.Summoner), // Eternal Wing Stick
        (5, 34, CharacterClassNumber.Summoner), // Raven Stick
        (7, 42, CharacterClassNumber.Summoner), // Demonic Helm
        (7, 43, CharacterClassNumber.Summoner), // Storm Blitz Helm
        (7, 44, CharacterClassNumber.Summoner), // Eternal Wing Helm
        (8, 42, CharacterClassNumber.Summoner), // Demonic Armor
        (8, 43, CharacterClassNumber.Summoner), // Storm Blitz Armor
        (8, 44, CharacterClassNumber.Summoner), // Eternal Wing Armor
        (9, 42, CharacterClassNumber.Summoner), // Demonic Pants
        (9, 43, CharacterClassNumber.Summoner), // Storm Blitz Pants
        (9, 44, CharacterClassNumber.Summoner), // Eternal Wing Pants
        (10, 42, CharacterClassNumber.Summoner), // Demonic Gloves
        (10, 43, CharacterClassNumber.Summoner), // Storm Blitz Gloves
        (10, 44, CharacterClassNumber.Summoner), // Eternal Wing Gloves
        (11, 42, CharacterClassNumber.Summoner), // Demonic Boots
        (11, 43, CharacterClassNumber.Summoner), // Storm Blitz Boots
        (11, 44, CharacterClassNumber.Summoner), // Eternal Wing Boots
        (12, 42, CharacterClassNumber.Summoner), // Wind of Despair
        (13, 37, CharacterClassNumber.Summoner), // Horn of Fenrir
        (15, 26, CharacterClassNumber.Summoner), // Weakness Parchment
        (15, 27, CharacterClassNumber.Summoner), // Innovation Parchment
    ];

    /// <inheritdoc />
    protected override ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
    {
        foreach (var (group, number, firstClass) in SecondClassItems)
        {
            if (gameConfiguration.Items.FirstOrDefault(item => item.Group == group && item.Number == number) is not { } item)
            {
                continue;
            }

            if (item.QualifiedCharacters.FirstOrDefault(characterClass => characterClass.Number == (byte)firstClass) is { } qualifiedFirstClass)
            {
                item.QualifiedCharacters.Remove(qualifiedFirstClass);
            }
        }

        return ValueTask.CompletedTask;
    }
}
