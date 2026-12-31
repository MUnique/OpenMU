// <copyright file="DinorantCrafting.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Craftings;

using MUnique.OpenMU.DataModel.Configuration.ItemCrafting;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.PlayerActions.Items;
using MUnique.OpenMU.GameLogic.Views.NPC;

/// <summary>
/// Crafting for Dinorant.
/// </summary>
public class DinorantCrafting : SimpleItemCraftingHandler
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DinorantCrafting"/> class.
    /// </summary>
    /// <param name="settings">The settings.</param>
    public DinorantCrafting(SimpleCraftingSettings settings)
        : this(settings, Rand.GetRandomizer())
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DinorantCrafting"/> class.
    /// </summary>
    /// <param name="settings">The settings.</param>
    /// <param name="randomizer">The randomizer which decides the random outcomes.</param>
    internal DinorantCrafting(SimpleCraftingSettings settings, IRandomizer randomizer)
        : base(settings, randomizer)
    {
    }

    /// <inheritdoc />
    /// <remarks>
    /// It wasn't written for more than one run, so it runs once.
    /// </remarks>
    protected override bool ChecksOnlyItsSettings => false;

    /// <inheritdoc />
    public override CraftingResult? TryGetRequiredItems(Player player, out IList<CraftingRequiredItemLink> items, out byte successRateByItems)
    {
        var craftingResult = base.TryGetRequiredItems(player, out items, out successRateByItems);
        if (craftingResult is null)
        {
            var uniriaLink = items.Where(i => i.ItemRequirement.PossibleItems.Any(i => new ItemIdentifier(i.Number, i.Group) == ItemConstants.Uniria));
            foreach (var item in uniriaLink.First().Items)
            {
                if (item.Durability < 255)
                {
                    return CraftingResult.IncorrectMixItems;
                }
            }
        }

        return craftingResult;
    }

    /// <inheritdoc/>
    protected override void AddRandomItemOption(Item resultItem, Player player, byte successRate)
    {
        if (this.Randomizer.NextRandomBool(30)
            && resultItem.Definition!.PossibleItemOptions.FirstOrDefault(o =>
                    o.PossibleOptions.Any(p => p.OptionType == ItemOptionTypes.Option))
                is { } option)
        {
            var link = player.PersistenceContext.CreateNew<ItemOptionLink>();
            link.ItemOption = option.PossibleOptions.SelectRandom(this.Randomizer);
            resultItem.ItemOptions.Add(link);

            // There is a second rollout for an additional bonus option to the first (but only if it doesn't coincide).
            if (this.Randomizer.NextRandomBool(20))
            {
                var bonusOpt = option.PossibleOptions.SelectRandom(this.Randomizer);
                if (bonusOpt != link.ItemOption)
                {
                    var bonusLink = player.PersistenceContext.CreateNew<ItemOptionLink>();
                    bonusLink.ItemOption = bonusOpt;
                    resultItem.ItemOptions.Add(bonusLink);
                }
            }
        }
    }
}