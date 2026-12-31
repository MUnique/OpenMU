// <copyright file="ThirdWingsCrafting.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Craftings;

using MUnique.OpenMU.DataModel.Configuration.ItemCrafting;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.PlayerActions.Items;

/// <summary>
/// Crafting for Third Wings.
/// </summary>
public class ThirdWingsCrafting : SimpleItemCraftingHandler
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ThirdWingsCrafting"/> class.
    /// </summary>
    /// <param name="settings">The settings.</param>
    public ThirdWingsCrafting(SimpleCraftingSettings settings)
        : this(settings, Rand.GetRandomizer())
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ThirdWingsCrafting"/> class.
    /// </summary>
    /// <param name="settings">The settings.</param>
    /// <param name="randomizer">The randomizer which decides the random outcomes.</param>
    internal ThirdWingsCrafting(SimpleCraftingSettings settings, IRandomizer randomizer)
        : base(settings, randomizer)
    {
    }

    /// <inheritdoc />
    /// <remarks>
    /// It wasn't written for more than one run, so it runs once.
    /// </remarks>
    protected override bool ChecksOnlyItsSettings => false;

    /// <inheritdoc/>
    protected override void AddRandomItemOption(Item resultItem, Player player, byte successRate)
    {
        if (resultItem.Definition!.PossibleItemOptions.FirstOrDefault(o => o.PossibleOptions.Any(p => p.OptionType == ItemOptionTypes.Option))
                is { } optionDefinition)
        {
            (int chance1, int level) = this.Randomizer.NextInt(0, 4) switch
            {
                0 => (0, 0),
                1 => (12, 1),
                2 => (6, 2),
                _ => (3, 3),
            }; // From 400 created wings about 0+12+6+3=21 (~5%) will have item option

            if (this.Randomizer.NextRandomBool(chance1))
            {
                var link = player.PersistenceContext.CreateNew<ItemOptionLink>();
                link.Level = level;
                (int chance2, int number) = this.Randomizer.NextRandomBool()
                    ? (40, 3) // Additional dmg (phys, wiz)
                    : (30, 2); // Additional dmg (wiz, curse) or defense

                if (!this.Randomizer.NextRandomBool(chance2))
                {
                    number = 0; // HP recovery %
                }

                // The wings have one definition with all of these options. They're found by their number, because their order isn't defined.
                link.ItemOption = optionDefinition.PossibleOptions.FirstOrDefault(o => o.Number == number)
                    ?? optionDefinition.PossibleOptions.First();
                resultItem.ItemOptions.Add(link);
            }
        }
    }

    /// <inheritdoc/>
    protected override void AddRandomExcellentOptions(Item resultItem, Player player)
    {
        if (resultItem.Definition!.PossibleItemOptions.FirstOrDefault(o => o.PossibleOptions.Any(p => p.OptionType == ItemOptionTypes.Wing))
                is { } wingOption)
        {
            (int chance, int type) = this.Randomizer.NextInt(0, 4) switch
            {
                0 => (4, 0),   // Ignore def
                1 => (2, 1),   // 5% full reflect
                2 => (7, 2),   // 5% HP restore
                _ => (7, 3),   // 5% mana restore
            };  // From 400 created wings about 4+2+7+7=20 (5%) will have wing "exc" option

            if (this.Randomizer.NextRandomBool(chance))
            {
                var link = player.PersistenceContext.CreateNew<ItemOptionLink>();
                link.ItemOption = wingOption.PossibleOptions.ElementAt(type);
                resultItem.ItemOptions.Add(link);
            }
        }
    }
}