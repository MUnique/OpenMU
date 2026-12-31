// <copyright file="SimpleItemCraftingHandler.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Items;

using MUnique.OpenMU.DataModel.Configuration.ItemCrafting;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.Views.NPC;

/// <summary>
/// The simple item crafting handler which can be configured to handle the most crafting requirements.
/// </summary>
public class SimpleItemCraftingHandler : BaseItemCraftingHandler
{
    private readonly SimpleCraftingSettings _settings;

    /// <summary>
    /// Initializes a new instance of the <see cref="SimpleItemCraftingHandler"/> class.
    /// </summary>
    /// <param name="settings">The settings.</param>
    public SimpleItemCraftingHandler(SimpleCraftingSettings settings)
        : this(settings, Rand.GetRandomizer())
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SimpleItemCraftingHandler"/> class.
    /// </summary>
    /// <param name="settings">The settings.</param>
    /// <param name="randomizer">The randomizer which decides the random outcomes.</param>
    internal SimpleItemCraftingHandler(SimpleCraftingSettings settings, IRandomizer randomizer)
        : base(randomizer)
    {
        this._settings = settings ?? throw new ArgumentNullException(nameof(settings));
    }

    /// <inheritdoc />
    /// <remarks>
    /// More than one run is supported only when a run removes its required items whether it succeeds or fails: then a
    /// failed run leaves nothing in the dialog and creates nothing, so the results of all runs succeeding are the most
    /// which have to fit (<see cref="ResultItemsFit"/>). A randomly selected result out of more than one runs only once,
    /// because runs select their results independently and only the candidates of one run are checked exactly. A
    /// result which references a required item runs only once, too, and so does a handler which checks more than its
    /// settings (<see cref="ChecksOnlyItsSettings"/>).
    /// </remarks>
    public override byte MaximumRunCount =>
        this.ChecksOnlyItsSettings && !this._settings.ResultItems.Any(r => r.Reference > 0) && this.RunRemovesItsItems() && !this.SelectsOneOfMoreResults()
            ? byte.MaxValue
            : (byte)1;

    /// <summary>
    /// Gets a value indicating whether this handler checks and modifies only what its <see cref="SimpleCraftingSettings"/>
    /// describe, so that the required items of several runs can be checked together.
    /// </summary>
    /// <remarks>
    /// A derived handler which checks more in <see cref="TryGetRequiredItems"/>, or modifies the referenced items,
    /// returns <c>false</c>; it then runs once.
    /// </remarks>
    protected virtual bool ChecksOnlyItsSettings => true;

    /// <inheritdoc />
    public override CraftingResult? TryGetRequiredItems(Player player, out IList<CraftingRequiredItemLink> items, out byte successRateByItems)
    {
        return this.TryGetRequiredItemsOfRuns(player, 1, out items, out successRateByItems);
    }

    /// <inheritdoc />
    /// <remarks>
    /// More than one run is checked here up to <see cref="MaximumRunCount"/>; any other count is left to the base handler.
    /// </remarks>
    protected override (CraftingResult? Error, IList<CraftingRequiredItemLink> Items, byte SuccessRateByItems) GetRequiredItemsOfRuns(Player player, byte runCount)
    {
        if (runCount == 1 || runCount > this.MaximumRunCount)
        {
            return base.GetRequiredItemsOfRuns(player, runCount);
        }

        var error = this.TryGetRequiredItemsOfRuns(player, runCount, out var items, out var successRateByItems);
        return (error, items, successRateByItems);
    }

    /// <inheritdoc />
    protected override byte GetSuccessRateOfRun(Player player, IList<CraftingRequiredItemLink> itemsOfRun, byte successRateOfAllRuns)
    {
        return this.CalculateSuccessRate(itemsOfRun, new ItemPriceCalculator(player.GameContext.Configuration));
    }

    /// <inheritdoc />
    /// <remarks>
    /// Every run succeeds, removes the items whose <see cref="ItemCraftingRequiredItem.SuccessResult"/> removes them,
    /// and creates its results; that's the most a mix leaves in the dialog, because more than one run requires that a failed
    /// run removes its items as well. A randomly selected result has to fit with each of its candidates.
    /// </remarks>
    protected override bool ResultItemsFit(Player player, IList<CraftingRequiredItemLink> requiredItems, byte runCount)
    {
        if (player.TemporaryStorage is not { } storage)
        {
            return false;
        }

        var removedItems = new HashSet<Item>(
            requiredItems
                .Where(link => RemovesItems(link.ItemRequirement.SuccessResult))
                .SelectMany(link => link.Items),
            ReferenceEqualityComparer.Instance);

        // Each run creates one result per referenced piece of its own run, so all runs together one per referenced piece.
        var resultCountPerDefinition = this._settings.MultipleAllowed && requiredItems.FirstOrDefault(link => link.ItemRequirement.Reference > 0) is { } referencedItems
            ? referencedItems.PieceCount
            : runCount;

        var definitions = this.GetNewResultDefinitions();
        if (this._settings.ResultItemSelect != ResultItemSelection.All && definitions.Count > 1)
        {
            // One of them is selected randomly, and all results of the one run are of it, so each of them has to fit.
            return definitions.All(definition => storage.CanAddItems(CreateResultItems([definition], resultCountPerDefinition), removedItems));
        }

        return storage.CanAddItems(CreateResultItems(definitions, resultCountPerDefinition), removedItems);
    }

    /// <inheritdoc />
    protected override int GetPrice(byte successRate, IList<CraftingRequiredItemLink> requiredItems)
    {
        return this._settings.Money + (this._settings.MoneyPerFinalSuccessPercentage * successRate);
    }

    /// <summary>
    /// Determines whether the actual item matches with the required item definition.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <param name="requiredItem">The required item.</param>
    /// <returns><c>true</c>, if the actual item matches with the required item definition.</returns>
    protected virtual bool RequiredItemMatches(Item item, ItemCraftingRequiredItem requiredItem)
    {
        item.ThrowNotInitializedProperty(item.Definition is null, nameof(item.Definition));

        return (!requiredItem.PossibleItems.Any() || requiredItem.PossibleItems.Contains(item.Definition))
               && item.Level >= requiredItem.MinimumItemLevel
               && item.Level <= requiredItem.MaximumItemLevel
               && requiredItem.RequiredItemOptions.All(r => item.ItemOptions.Any(o => o.ItemOption!.OptionType == r));
    }

    /// <inheritdoc />
    protected override async ValueTask<List<Item>> CreateOrModifyResultItemsAsync(IList<CraftingRequiredItemLink> requiredItems, Player player, byte socketSlot, byte successRate)
    {
        var resultItems = this._settings.ResultItemSelect == ResultItemSelection.All
            ? this._settings.ResultItems
            : this._settings.ResultItems.SelectRandom(this.Randomizer).GetAsEnumerable();

        var resultList = new List<Item>();
        foreach (var craftingResultItem in resultItems)
        {
            if (craftingResultItem.Reference > 0
                && requiredItems.FirstOrDefault(i => i.ItemRequirement.Reference == craftingResultItem.Reference) is { } referencedItem)
            {
                foreach (var item in referencedItem.Items)
                {
                    var previousMaxDurability = item.GetMaximumDurabilityOfOnePiece();
                    item.Level += craftingResultItem.AddLevel;
                    item.Durability = item.GetMaximumDurabilityOfOnePiece() * item.Durability / previousMaxDurability;
                    resultList.Add(item);
                }

                continue;
            }

            if (craftingResultItem.ItemDefinition is null)
            {
                // Should never happen
                player.Logger.LogWarning($"CraftingResultItem has no {nameof(ItemCraftingResultItem.Reference)} and no {nameof(ItemCraftingResultItem.ItemDefinition)}. It's ignored.");
                continue;
            }

            resultList.AddRange(await this.CreateResultItemsAsync(player, requiredItems, craftingResultItem, successRate).ConfigureAwait(false));
        }

        return resultList;
    }

    /// <summary>
    /// Randomly adds an excellent option to the <paramref name="resultItem"/>, by the
    /// <see cref="SimpleCraftingSettings.ResultItemExcellentOptionChance"/> of the crafting.
    /// </summary>
    /// <param name="resultItem">The result item.</param>
    /// <param name="player">The player.</param>
    protected virtual void AddRandomExcellentOptions(Item resultItem, Player player)
    {
        this.AddRandomExcellentOptions(resultItem, player, this._settings.ResultItemExcellentOptionChance);
    }

    /// <summary>
    /// Randomly adds an excellent option to the <paramref name="resultItem"/>, by the <paramref name="excellentOptionChance"/>.
    /// When the crafting has a <see cref="SimpleCraftingSettings.ResultItemSocketCountTable"/>, its socket result items
    /// get sockets instead, and like dropped socket items they can't be excellent.
    /// </summary>
    /// <param name="resultItem">The result item.</param>
    /// <param name="player">The player.</param>
    /// <param name="excellentOptionChance">The chance of excellent options, in percent.</param>
    protected virtual void AddRandomExcellentOptions(Item resultItem, Player player, byte excellentOptionChance)
    {
        if (excellentOptionChance > 0
            && !this.GetsSockets(resultItem)
            && resultItem.Definition!.PossibleItemOptions.FirstOrDefault(o =>
                    o.PossibleOptions.Any(p => p.OptionType == ItemOptionTypes.Excellent || p.OptionType == ItemOptionTypes.Wing))
                is { } optionDefinition)
        {
            if (this._settings.ResultItemExcellentOptionCountTable is { } countTable)
            {
                this.AddExcellentOptionsByTable(resultItem, player, optionDefinition, countTable, excellentOptionChance);
                return;
            }

            for (int j = 0;
                j < optionDefinition.MaximumOptionsPerItem && this.Randomizer.NextRandomBool(excellentOptionChance);
                j++)
            {
                var link = player.PersistenceContext.CreateNew<ItemOptionLink>();
                link.ItemOption = optionDefinition.PossibleOptions
                    .Except(resultItem.ItemOptions.Select(io => io.ItemOption)).SelectRandom(this.Randomizer);
                resultItem.ItemOptions.Add(link);
                if (resultItem.Definition.Skill != null)
                {
                    // Excellent items always have skill.
                    resultItem.HasSkill = true;
                }
            }
        }
    }

    /// <summary>
    /// Selects the number of sockets of a socket <paramref name="resultItem"/> by the
    /// <see cref="SimpleCraftingSettings.ResultItemSocketCountTable"/>, or uniformly between 1 and its maximum sockets
    /// if the table has no selectable value. Without a table, result items get no sockets.
    /// </summary>
    /// <param name="resultItem">The result item.</param>
    protected virtual void AddRandomSockets(Item resultItem)
    {
        if (!this.GetsSockets(resultItem))
        {
            return;
        }

        var maximumSockets = resultItem.Definition!.MaximumSockets;
        resultItem.SocketCount = this._settings.ResultItemSocketCountTable!.SelectRandomValue(this.Randomizer, 1, maximumSockets)
                                 ?? this.Randomizer.NextInt(1, maximumSockets + 1);
    }

    /// <summary>
    /// Randomly adds item option to the <paramref name="resultItem"/>.
    /// </summary>
    /// <param name="resultItem">The result item.</param>
    /// <param name="player">The player.</param>
    /// <param name="successRate">The crafting combination success rate.</param>
    protected virtual void AddRandomItemOption(Item resultItem, Player player, byte successRate)
    {
    }

    /// <summary>
    /// Randomly adds luck option to the <paramref name="resultItem"/>.
    /// </summary>
    /// <param name="resultItem">The result item.</param>
    /// <param name="player">The player.</param>
    /// <param name="successRate">The crafting combination success rate.</param>
    protected virtual void AddRandomLuckOption(Item resultItem, Player player, byte successRate)
    {
        if (this._settings.ResultItemLuckOptionChance > 0 && this.Randomizer.NextRandomBool(this._settings.ResultItemLuckOptionChance)
            && resultItem.Definition!.PossibleItemOptions.FirstOrDefault(o =>
                    o.PossibleOptions.Any(po => po.OptionType == ItemOptionTypes.Luck))
                is { } luck)
        {
            var luckOption = player.PersistenceContext.CreateNew<ItemOptionLink>();
            luckOption.ItemOption = luck.PossibleOptions.First();
            resultItem.ItemOptions.Add(luckOption);
        }
    }

    /// <summary>
    /// Randomly adds skill to the <paramref name="resultItem"/>.
    /// </summary>
    /// <param name="resultItem">The result item.</param>
    /// <param name="successRate">The crafting combination success rate.</param>
    protected virtual void AddRandomSkill(Item resultItem, byte successRate)
    {
        if (this._settings.ResultItemSkillChance > 0 && this.Randomizer.NextRandomBool(this._settings.ResultItemSkillChance)
            && !resultItem.HasSkill
            && resultItem.Definition!.Skill is { })
        {
            resultItem.HasSkill = true;
        }
    }

    /// <summary>
    /// Drops a result item which doesn't fit into the crafting dialog next to the player, so that it isn't lost
    /// after the price was paid and the required items were consumed.
    /// </summary>
    /// <remarks>
    /// The crafting action refuses a mix whose results don't fit after the items of the dialog are consumed
    /// (ItemCraftAction.ResultItemsFit), so this is the last resort when an item stays in the dialog. An item which
    /// can't be dropped, or is bound to the character, isn't dropped.
    /// </remarks>
    /// <param name="player">The player.</param>
    /// <param name="resultItem">The result item.</param>
    /// <returns><c>true</c>, if the item was dropped; <c>false</c>, if it's lost.</returns>
    private static async ValueTask<bool> DropResultItemAsync(Player player, Item resultItem)
    {
        if (resultItem.Definition is { IsDroppable: true, IsBoundToCharacter: false } && player.CurrentMap is { } currentMap)
        {
            player.Logger.LogWarning("Crafted item {Item} doesn't fit into the crafting dialog, so it's dropped.", resultItem);
            var (droppedItem, wasPersisted) = player.ReleaseItemForDrop(resultItem);
            await currentMap.AddAsync(new DroppedItem(droppedItem, player.Position, currentMap, player, player.GetAsEnumerable(), wasPersisted)).ConfigureAwait(false);
            return true;
        }

        // Not saved, so that it doesn't stay on the database without a storage. Detach takes the options of the item with it.
        player.PersistenceContext.Detach(resultItem);
        player.Logger.LogError("Crafted item {Item} of player {Player} is lost: it doesn't fit into the crafting dialog and can't be dropped.", resultItem, player);
        return false;
    }

    /// <summary>
    /// Gets the share of the price of an item which belongs to the linked pieces, e.g. to one run of a crafting.
    /// </summary>
    /// <param name="link">The link of the item.</param>
    /// <param name="item">The item.</param>
    /// <param name="price">The price of all pieces of the item.</param>
    /// <returns>The price of the linked pieces.</returns>
    private static long GetShareOfPrice(CraftingRequiredItemLink link, Item item, long price)
    {
        var allPieces = CraftingRequiredItemLink.GetAllPieces(item);
        var pieces = link.GetPieces(item);
        return pieces == allPieces || allPieces == 0 ? price : price * pieces / allPieces;
    }

    private static List<Item> CreateResultItems(IList<ItemDefinition> definitions, int countPerDefinition)
    {
        return Enumerable.Repeat(definitions, countPerDefinition)
            .SelectMany(d => d)
            .Select(d => (Item)new TemporaryItem { Definition = d })
            .ToList();
    }

    /// <summary>
    /// Determines whether a run removes all of its required items, whether it succeeds or fails.
    /// </summary>
    /// <returns><c>true</c>, if a run removes all of its required items by both outcomes.</returns>
    private bool RunRemovesItsItems()
    {
        var referencedItemsMayBeProtected = this._settings.RequiredItems.Any(r => r.FailResult == MixResult.DisappearAndProtectReferencedItems);
        return this._settings.RequiredItems.All(r => RemovesItems(r.SuccessResult) && RemovesItems(r.FailResult) && !(referencedItemsMayBeProtected && r.Reference > 0));
    }

    /// <summary>
    /// Gets the definitions of the results which are created, not referenced required items.
    /// </summary>
    /// <returns>The definitions of the new results.</returns>
    private List<ItemDefinition> GetNewResultDefinitions()
    {
        return this._settings.ResultItems
            .Where(r => r.Reference == 0)
            .Select(r => r.ItemDefinition)
            .OfType<ItemDefinition>()
            .ToList();
    }

    /// <summary>
    /// Determines whether one result is selected randomly out of more than one.
    /// </summary>
    /// <returns><c>true</c>, if one result is selected randomly out of more than one.</returns>
    private bool SelectsOneOfMoreResults()
    {
        return this._settings.ResultItemSelect != ResultItemSelection.All && this.GetNewResultDefinitions().Count > 1;
    }

    private bool GetsSockets(Item resultItem)
    {
        return this._settings.ResultItemSocketCountTable is not null && resultItem.Definition is { MaximumSockets: > 0 };
    }

    /// <summary>
    /// Adds excellent options to the <paramref name="resultItem"/>, if it gets them by the <paramref name="excellentOptionChance"/>,
    /// as many as selected from the <paramref name="countTable"/>, up to the number of options of the definition.
    /// </summary>
    private void AddExcellentOptionsByTable(Item resultItem, Player player, ItemOptionDefinition optionDefinition, WeightedValueTable countTable, byte excellentOptionChance)
    {
        if (!this.Randomizer.NextRandomBool(excellentOptionChance))
        {
            return;
        }

        var optionCount = countTable.SelectRandomValue(this.Randomizer, 1, optionDefinition.PossibleOptions.Count) ?? 1;
        for (int j = 0; j < optionCount; j++)
        {
            var remainingOptions = optionDefinition.PossibleOptions.Except(resultItem.ItemOptions.Select(io => io.ItemOption)).ToList();
            if (remainingOptions.Count == 0)
            {
                break;
            }

            var link = player.PersistenceContext.CreateNew<ItemOptionLink>();
            link.ItemOption = remainingOptions.SelectRandom(this.Randomizer);
            resultItem.ItemOptions.Add(link);
        }

        if (resultItem.Definition!.Skill != null)
        {
            // Excellent items always have skill.
            resultItem.HasSkill = true;
        }
    }

    private async ValueTask<List<Item>> CreateResultItemsAsync(Player player, IList<CraftingRequiredItemLink> referencedItems, ItemCraftingResultItem craftingResultItem, byte successRate)
    {
        int resultItemCount = this._settings.MultipleAllowed
            ? referencedItems.FirstOrDefault(r => r.ItemRequirement.Reference > 0)?.PieceCount ?? 1
            : 1;

        var resultList = new List<Item>(resultItemCount);
        for (int i = 0; i < resultItemCount; i++)
        {
            // Create new Item
            var resultItem = player.PersistenceContext.CreateNew<Item>();
            resultItem.Definition = craftingResultItem.ItemDefinition ?? throw Error.NotInitializedProperty(craftingResultItem, nameof(craftingResultItem.ItemDefinition));
            resultItem.Level = (byte)(this._settings.ResultItemLevelTable?.SelectRandomValue(this.Randomizer, craftingResultItem.RandomMinimumLevel, craftingResultItem.RandomMaximumLevel)
                ?? this.Randomizer.NextInt(craftingResultItem.RandomMinimumLevel, craftingResultItem.RandomMaximumLevel + 1));

            this.AddRandomLuckOption(resultItem, player, successRate);
            this.AddRandomItemOption(resultItem, player, successRate);
            this.AddRandomSkill(resultItem, successRate);
            if (craftingResultItem.ExcellentOptionChance is { } excellentOptionChance)
            {
                this.AddRandomExcellentOptions(resultItem, player, excellentOptionChance);
            }
            else
            {
                this.AddRandomExcellentOptions(resultItem, player);
            }

            this.AddRandomSockets(resultItem);

            resultItem.Durability = craftingResultItem.Durability ?? resultItem.GetMaximumDurabilityOfOnePiece();

            // A dropped result is a result as well; the base handler shows only the ones in the dialog.
            if (await player.TemporaryStorage!.AddItemAsync(resultItem).ConfigureAwait(false)
                || await DropResultItemAsync(player, resultItem).ConfigureAwait(false))
            {
                resultList.Add(resultItem);
            }
        }

        return resultList;
    }

    /// <summary>
    /// Tries to get the required items of all runs. The amounts of the required items are multiplied by the
    /// number of runs. The success rate of each run comes from <see cref="GetSuccessRateOfRun"/>.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="runCount">The number of runs.</param>
    /// <param name="items">The required items of all runs.</param>
    /// <param name="successRateByItems">The success rate by the items, if there is one run; otherwise, 0.</param>
    /// <returns><c>null</c>, if the required items could be get; Otherwise, the corresponding error is returned.</returns>
    private CraftingResult? TryGetRequiredItemsOfRuns(Player player, byte runCount, out IList<CraftingRequiredItemLink> items, out byte successRateByItems)
    {
        successRateByItems = 0;
        items = new List<CraftingRequiredItemLink>(this._settings.RequiredItems.Count);
        var storage = player.TemporaryStorage?.Items.ToList() ?? new List<Item>();
        foreach (var requiredItem in this._settings.RequiredItems.OrderByDescending(i => i.MinimumAmount))
        {
            var foundItems = storage.Where(item => this.RequiredItemMatches(item, requiredItem)).ToList();
            var itemCount = foundItems.Sum(i => i.IsStackable() ? i.Durability : 1);
            if (itemCount < requiredItem.MinimumAmount * runCount)
            {
                player.Logger.LogDebug("LackingMixItems: player {0}, missing item(s): {1}", player.Name, requiredItem);
                return CraftingResult.LackingMixItems;
            }

            if (itemCount > requiredItem.MaximumAmount * runCount && requiredItem.MaximumAmount > 0)
            {
                player.Logger.LogDebug("TooManyItems: player {0}, item count: {1}, required: {2}", player.Name, itemCount, requiredItem);
                return CraftingResult.TooManyItems;
            }

            foundItems.ForEach(i => storage.Remove(i));
            items.Add(new CraftingRequiredItemLink(foundItems, requiredItem));
        }

        // The list of unprocessed items must be empty now; otherwise, something is wrong.
        if (storage.Any())
        {
            return CraftingResult.IncorrectMixItems;
        }

        if (runCount == 1)
        {
            successRateByItems = this.CalculateSuccessRate(items, new ItemPriceCalculator(player.GameContext.Configuration));
        }

        return default;
    }

    /// <summary>
    /// Gets the success rate of one run by its own items, capped by the <see cref="SimpleCraftingSettings.MaximumSuccessPercent"/>.
    /// </summary>
    /// <param name="itemsOfRun">The required items of the run.</param>
    /// <param name="priceCalculator">The price calculator.</param>
    /// <returns>The success rate of the run.</returns>
    private byte CalculateSuccessRate(IList<CraftingRequiredItemLink> itemsOfRun, ItemPriceCalculator priceCalculator)
    {
        int rate = this._settings.SuccessPercent;
        int addedRateByFixedPercentage = 0;
        long totalCraftingPrice = 0;
        foreach (var link in itemsOfRun)
        {
            var requiredItem = link.ItemRequirement;
            var itemCount = link.PieceCount;
            if (this._settings.NpcPriceDivisor > 0)
            {
                // An item which adds a fixed percentage per piece, like the Talisman of Luck, adds it on top
                // of the rate which is based on the price of the other items.
                if (requiredItem.AddPercentage > 0)
                {
                    addedRateByFixedPercentage += requiredItem.AddPercentage * (itemCount - requiredItem.MinimumAmount);
                }
                else
                {
                    totalCraftingPrice += link.Items.Sum(item => GetShareOfPrice(link, item, priceCalculator.CalculateFinalOldBuyingPrice(item)));
                }
            }
            else
            {
                rate = this.AddRateOfItems(rate, link, priceCalculator);
            }
        }

        if (totalCraftingPrice > 0)
        {
            // The rate is a byte; an expensive item (e.g. an excellent weapon with options) can be worth more
            // than 255 times the divisor, which wrapped the rate around to a small value instead of capping it.
            rate = (byte)Math.Min(byte.MaxValue, totalCraftingPrice / this._settings.NpcPriceDivisor);
        }

        rate += addedRateByFixedPercentage;
        if (this._settings.MaximumSuccessPercent > 0)
        {
            rate = Math.Min(this._settings.MaximumSuccessPercent, rate);
        }

        return (byte)Math.Min(100, rate);
    }

    /// <summary>
    /// Adds the rate of the items of a requirement to the <paramref name="rate"/>, when the crafting has no
    /// <see cref="SimpleCraftingSettings.NpcPriceDivisor"/>: the added percentage per piece, the rate by their price and
    /// the additions for luck, excellent, ancient, guardian and socket items.
    /// </summary>
    /// <param name="rate">The rate so far.</param>
    /// <param name="link">The items of the requirement.</param>
    /// <param name="priceCalculator">The price calculator.</param>
    /// <returns>The rate with the rate of the items.</returns>
    private int AddRateOfItems(int rate, CraftingRequiredItemLink link, ItemPriceCalculator priceCalculator)
    {
        var requiredItem = link.ItemRequirement;
        rate += (byte)(requiredItem.AddPercentage * (link.PieceCount - requiredItem.MinimumAmount));
        if (requiredItem.NpcPriceDivisor > 0)
        {
            // Clamp before casting: high-value items would otherwise overflow the byte and wrap around to a low rate.
            var totalBuyingPrice = link.Items.Sum(item => GetShareOfPrice(link, item, priceCalculator.CalculateFinalBuyingPrice(item)));
            rate += (byte)Math.Min(byte.MaxValue, totalBuyingPrice / requiredItem.NpcPriceDivisor);
        }

        if (this.GetAddedRateByItems(link.Items) is { } addedRateByItems)
        {
            rate = (byte)(rate + addedRateByItems);
        }

        return rate;
    }

    /// <summary>
    /// Gets the rate which luck, excellent, ancient, guardian and socket items add by the settings.
    /// </summary>
    /// <param name="items">The items.</param>
    /// <returns>The added rate; <c>null</c>, if no item adds any.</returns>
    private int? GetAddedRateByItems(IEnumerable<Item> items)
    {
        // An item is only looked at for an addition which the settings define.
        static int? Add(int? sum, int addition, Item item, Func<Item, bool> applies) => addition != default && applies(item) ? (sum ?? 0) + addition : sum;

        int? added = null;
        foreach (var item in items)
        {
            added = Add(added, this._settings.SuccessPercentageAdditionForLuck, item, static i => i.ItemOptions.Any(o => o.ItemOption?.OptionType == ItemOptionTypes.Luck));
            added = Add(added, this._settings.SuccessPercentageAdditionForExcellentItem, item, static i => i.IsExcellent());
            added = Add(added, this._settings.SuccessPercentageAdditionForAncientItem, item, static i => i.IsAncient());
            added = Add(added, this._settings.SuccessPercentageAdditionForGuardianItem, item, static i => i.IsGuardian());
            added = Add(added, this._settings.SuccessPercentageAdditionForSocketItem, item, static i => i.SocketCount > 0);
        }

        return added;
    }
}