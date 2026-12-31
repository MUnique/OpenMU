// <copyright file="BaseItemCraftingHandler.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Items;

using MUnique.OpenMU.DataModel.Configuration.ItemCrafting;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.CastleSiege;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameLogic.Views.Inventory;
using MUnique.OpenMU.GameLogic.Views.NPC;

/// <summary>
/// An abstract item crafting handler which can be overwritten to handle specific crafting requirements.
/// </summary>
public abstract class BaseItemCraftingHandler : IItemCraftingHandler
{
    private readonly CastleSiegeTaxProvider _castleSiegeTaxProvider = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="BaseItemCraftingHandler"/> class.
    /// </summary>
    protected BaseItemCraftingHandler()
        : this(Rand.GetRandomizer())
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="BaseItemCraftingHandler"/> class.
    /// </summary>
    /// <param name="randomizer">The randomizer which decides the random outcomes.</param>
    protected BaseItemCraftingHandler(IRandomizer randomizer)
    {
        this.Randomizer = randomizer ?? throw new ArgumentNullException(nameof(randomizer));
    }

    /// <inheritdoc/>
    public virtual byte MaximumRunCount => 1;

    /// <summary>
    /// Gets the randomizer which decides the random outcomes of the crafting.
    /// </summary>
    protected IRandomizer Randomizer { get; }

    /// <inheritdoc/>
    public ValueTask<(CraftingResult Result, Item? Item)> DoMixAsync(Player player, byte socketSlot)
    {
        return this.DoMixAsync(player, socketSlot, 1);
    }

    /// <inheritdoc/>
    public async ValueTask<(CraftingResult Result, Item? Item)> DoMixAsync(Player player, byte socketSlot, byte runCount)
    {
        using var loggerScope = player.Logger.BeginScope(this.GetType());
        if (player.TemporaryStorage is null)
        {
            return (CraftingResult.Failed, null);
        }

        if (runCount == 0)
        {
            return (CraftingResult.IncorrectMixItems, null);
        }

        if (await this.CheckPreconditionsAsync(player).ConfigureAwait(false) is { } preconditionError)
        {
            return (preconditionError, null);
        }

        var (error, items, itemsOfRuns, successRates, price) = this.GetRuns(player, runCount);
        if (error is not null)
        {
            if (error is CraftingResult.LackingMixItems or CraftingResult.TooManyItems)
            {
                // Only here: previews and other probes match the items too, but only a mix request with wrong items is suspicious.
                player.Logger.LogWarning("{Error}: Suspicious action for player with name: {Name}, could be hack attempt.", error, player.Name);
            }

            return (error.Value, null);
        }

        if (!this.ResultItemsFit(player, items, runCount))
        {
            // Before anything is paid or consumed. A result which still doesn't fit is dropped (SimpleItemCraftingHandler).
            return (CraftingResult.TooManyItems, null);
        }

        var successRate = string.Join(", ", successRates);
        player.Logger.LogInformation("Crafting success chance: {successRate} %", successRate);

        if (!await this._castleSiegeTaxProvider.TryPayChaosCostAsync(player, price).ConfigureAwait(false))
        {
            return (CraftingResult.NotEnoughMoney, null);
        }

        await player.InvokeViewPlugInAsync<IUpdateMoneyPlugIn>(p => p.UpdateMoneyAsync()).ConfigureAwait(false);

        var successfulRuns = Enumerable.Range(0, runCount).Where(run => this.Randomizer.NextRandomBool(successRates[run])).ToList();

        // From here on, the outcome changes the items: the backup would restore consumed items after a sudden disconnect,
        // next to created or dropped results which it doesn't know. The restore mechanism of the temporary storage
        // returns what stays in the crafting dialog.
        player.BackupInventory = null;
        var (item, hasResults) = await this.DoTheMixAsync(itemsOfRuns, player, socketSlot, successRates, successfulRuns).ConfigureAwait(false);
        if (successfulRuns.Count == 0)
        {
            player.Logger.LogInformation("Crafting failed with success chance: {SuccessRate} %", successRate);
            return (CraftingResult.Failed, null);
        }

        player.Logger.LogInformation("Crafting succeeded in {SuccessfulRuns} of {RunCount} runs with success chance: {SuccessRate} %", successfulRuns.Count, runCount, successRate);
        if (!hasResults)
        {
            player.Logger.LogInformation("Crafting handler failed to mix the items.");
            return (CraftingResult.Failed, null);
        }

        // Without an item, when the results were dropped because they didn't fit, the mix still succeeded.
        player.Logger.LogInformation("Crafted item: {Item}", item);
        return (CraftingResult.Success, item);
    }

    /// <inheritdoc/>
    public abstract CraftingResult? TryGetRequiredItems(Player player, out IList<CraftingRequiredItemLink> items, out byte successRateByItems);

    /// <summary>
    /// Gets the required items, the success rate including the <see cref="Stats.CraftingBonusPercentage"/>
    /// of the player, and the price of this crafting, without changing anything.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <returns>
    /// The error, if the required items couldn't be get; Otherwise, <c>null</c> with the required items,
    /// the success rate including the crafting bonus of the player and the price without taxes.
    /// </returns>
    public (CraftingResult? Error, IList<CraftingRequiredItemLink> Items, byte SuccessRate, int Price) GetRequiredItemsAndPrice(Player player)
    {
        return this.GetRequiredItemsAndPrice(player, 1);
    }

    /// <summary>
    /// Gets the required items of all runs, the lowest success rate of the runs including the <see cref="Stats.CraftingBonusPercentage"/>
    /// of the player, and the price of all runs, without changing anything.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="runCount">The number of runs.</param>
    /// <returns>
    /// The error, if the required items couldn't be get; Otherwise, <c>null</c> with the required items,
    /// the lowest success rate of the runs including the crafting bonus of the player and the price without taxes.
    /// </returns>
    public (CraftingResult? Error, IList<CraftingRequiredItemLink> Items, byte SuccessRate, int Price) GetRequiredItemsAndPrice(Player player, byte runCount)
    {
        var (error, items, _, successRates, price) = this.GetRuns(player, runCount);
        return (error, items, successRates.Length > 0 ? successRates.Min() : (byte)0, price);
    }

    /// <inheritdoc/>
    public virtual (byte SuccessRate, int Price)? GetPreview(Player player)
    {
        return this.GetPreview(player, 1);
    }

    /// <inheritdoc/>
    public virtual (byte SuccessRate, int Price)? GetPreview(Player player, byte runCount)
    {
        return this.GetRequiredItemsAndPrice(player, runCount) is (null, _, var successRate, var price) ? (successRate, price) : null;
    }

    /// <summary>
    /// Determines whether a <see cref="MixResult"/> removes the required items.
    /// </summary>
    /// <param name="result">The result.</param>
    /// <returns><c>true</c>, if the result removes the items.</returns>
    internal static bool RemovesItems(MixResult result) => result is MixResult.Disappear or MixResult.DisappearAndProtectReferencedItems;

    /// <summary>
    /// Applies the <see cref="Stats.CraftingBonusPercentage"/> of the player to the success rate of a crafting.
    /// </summary>
    /// <remarks>
    /// A success rate of 0 or 100 percent is kept, because such craftings either can't fail or
    /// can't succeed by design. Otherwise, the result stays between 1 and 100 percent.
    /// </remarks>
    /// <param name="successRate">The success rate, which is defined by the required items.</param>
    /// <param name="bonusPercentage">The bonus in percentage points.</param>
    /// <returns>The resulting success rate.</returns>
    internal static byte ApplyCraftingBonus(byte successRate, float bonusPercentage)
    {
        var bonus = (int)bonusPercentage;
        if (successRate is 0 or >= 100 || bonus == 0)
        {
            return successRate;
        }

        return (byte)Math.Clamp(successRate + bonus, 1, 100);
    }

    /// <summary>
    /// Gets the required items of all runs, and the success rate by the items if there is one run.
    /// </summary>
    /// <remarks>
    /// A handler which supports more than one run overrides this method. The rate of each run of more than one run comes
    /// from <see cref="GetSuccessRateOfRun"/>.
    /// An override may allow more than one run only when a failed run removes its required items as well
    /// (<see cref="RemovesItems"/> of the success and the fail result of every required item): the check of the space before
    /// a mix (ItemCraftAction.ResultItemsFit) counts the items which a success removes and the results of all runs succeeding,
    /// which is the most a mix can leave in the dialog only then.
    /// </remarks>
    /// <param name="player">The player.</param>
    /// <param name="runCount">The number of runs.</param>
    /// <returns>
    /// The error, if the required items couldn't be get; Otherwise, <c>null</c> with the required items of all runs and the
    /// success rate by the items of one run, which is the default of <see cref="GetSuccessRateOfRun"/> for more runs.
    /// </returns>
    protected virtual (CraftingResult? Error, IList<CraftingRequiredItemLink> Items, byte SuccessRateByItems) GetRequiredItemsOfRuns(Player player, byte runCount)
    {
        if (runCount == 1)
        {
            var error = this.TryGetRequiredItems(player, out var items, out var successRateByItems);
            return (error, items, successRateByItems);
        }

        return (CraftingResult.IncorrectMixItems, [], 0);
    }

    /// <summary>
    /// Gets the success rate of one run by its own items, when a crafting runs more than once.
    /// </summary>
    /// <remarks>
    /// A handler which supports more than one run overrides this method, so that each run is rolled with its own rate.
    /// A derived handler which enables more than one run must override it, if its <see cref="TryGetRequiredItems(Player, out IList{CraftingRequiredItemLink}, out byte)"/>
    /// adds own rate logic; otherwise its runs get the rate of the base handler.
    /// </remarks>
    /// <param name="player">The player.</param>
    /// <param name="itemsOfRun">The required items of the run.</param>
    /// <param name="successRateOfAllRuns">The success rate which <see cref="GetRequiredItemsOfRuns"/> returned for all runs.</param>
    /// <returns>The success rate of the run by its items.</returns>
    protected virtual byte GetSuccessRateOfRun(Player player, IList<CraftingRequiredItemLink> itemsOfRun, byte successRateOfAllRuns)
    {
        return successRateOfAllRuns;
    }

    /// <summary>
    /// Determines whether the results of all runs would fit into the crafting dialog, before anything is paid or consumed.
    /// </summary>
    /// <remarks>
    /// Only the handler knows its results in advance; by default, they aren't checked.
    /// </remarks>
    /// <param name="player">The player.</param>
    /// <param name="requiredItems">The required items of all runs.</param>
    /// <param name="runCount">The number of runs.</param>
    /// <returns><c>true</c>, if the results would fit.</returns>
    protected virtual bool ResultItemsFit(Player player, IList<CraftingRequiredItemLink> requiredItems, byte runCount)
    {
        return true;
    }

    /// <summary>
    /// Checks the preconditions of the crafting which don't depend on the items, before the price is paid,
    /// e.g. whether the player is allowed to use it at all.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <returns>The error, if the player can't do the crafting; otherwise, <c>null</c>.</returns>
    protected virtual ValueTask<CraftingResult?> CheckPreconditionsAsync(Player player)
    {
        return ValueTask.FromResult<CraftingResult?>(null);
    }

    /// <summary>
    /// Gets the price based on the success rate and the required items.
    /// </summary>
    /// <param name="successRate">The success rate.</param>
    /// <param name="requiredItems">The required items.</param>
    /// <returns>The calculated price of the crafting.</returns>
    protected abstract int GetPrice(byte successRate, IList<CraftingRequiredItemLink> requiredItems);

    /// <summary>
    /// Creates the result items or modifies referenced required items as a result.
    /// </summary>
    /// <param name="requiredItems">The required items.</param>
    /// <param name="player">The player.</param>
    /// <param name="socketSlot">The slot of the socket.</param>
    /// <param name="successRate">The success rate of the combination.</param>
    /// <returns>The created or modified items.</returns>
    protected abstract ValueTask<List<Item>> CreateOrModifyResultItemsAsync(IList<CraftingRequiredItemLink> requiredItems, Player player, byte socketSlot, byte successRate);

    /// <summary>
    /// Removes an option from an item and deletes it.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="item">The item.</param>
    /// <param name="optionLink">The option link which should be removed.</param>
    /// <remarks>
    /// Just removing the option from the item doesn't delete its row on the database.
    /// The row would stay there without an item.
    /// </remarks>
    private static async ValueTask RemoveOptionAsync(Player player, Item item, ItemOptionLink optionLink)
    {
        item.ItemOptions.Remove(optionLink);
        await player.PersistenceContext.DeleteAsync(optionLink).ConfigureAwait(false);
    }

    /// <summary>
    /// Splits the required items of all runs into the ones of each run, so that a run changes and creates its results
    /// only from its own items. The pieces of each requirement are split: run r gets total / n of them, plus one if
    /// r &lt; total % n, so a stack may be shared by consecutive runs.
    /// </summary>
    /// <param name="requiredItems">The required items of all runs.</param>
    /// <param name="runCount">The number of runs.</param>
    /// <returns>The required items of each run.</returns>
    private static IList<CraftingRequiredItemLink>[] SplitIntoRuns(IList<CraftingRequiredItemLink> requiredItems, byte runCount)
    {
        var itemsOfRuns = Enumerable.Range(0, runCount).Select(_ => new List<CraftingRequiredItemLink>(requiredItems.Count)).ToArray();
        foreach (var link in requiredItems)
        {
            var total = link.PieceCount;
            var extra = total % runCount;
            var remaining = link.Items.Select(item => (Item: item, Pieces: link.GetPieces(item))).ToList();
            var index = 0;
            for (var run = 0; run < runCount; run++)
            {
                var share = (total / runCount) + (run < extra ? 1 : 0);
                itemsOfRuns[run].Add(TakeShare(link.ItemRequirement, remaining, ref index, share));
            }
        }

        return itemsOfRuns.Select(links => (IList<CraftingRequiredItemLink>)links).ToArray();
    }

    /// <summary>
    /// Takes the <paramref name="share"/> of pieces of one run from the <paramref name="remaining"/> items, beginning at
    /// <paramref name="index"/>. An item without pieces goes along with the run that reaches it, so that it isn't left over.
    /// </summary>
    /// <param name="requirement">The item requirement.</param>
    /// <param name="remaining">The items with their remaining pieces; a partly taken item keeps its rest.</param>
    /// <param name="index">The index of the first item which has remaining pieces; advanced over the taken items.</param>
    /// <param name="share">The number of pieces of the run.</param>
    /// <returns>The link of the run's items and their pieces.</returns>
    private static CraftingRequiredItemLink TakeShare(ItemCraftingRequiredItem requirement, List<(Item Item, int Pieces)> remaining, ref int index, int share)
    {
        var items = new List<Item>();
        var pieces = new Dictionary<Item, int>(ReferenceEqualityComparer.Instance);
        while (index < remaining.Count && (share > 0 || remaining[index].Pieces == 0))
        {
            var (item, left) = remaining[index];
            var taken = Math.Min(share, left);
            items.Add(item);
            pieces[item] = taken;
            share -= taken;
            if (taken == left)
            {
                index++;
            }
            else
            {
                remaining[index] = (item, left - taken);
            }
        }

        return new CraftingRequiredItemLink(items, requirement, pieces);
    }

    /// <summary>
    /// Gets the required items of all runs and of each run, the success rate of each run including the
    /// <see cref="Stats.CraftingBonusPercentage"/> of the player, and the price of all runs, without changing anything.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="runCount">The number of runs.</param>
    /// <returns>
    /// The error, if the required items couldn't be get; Otherwise, <c>null</c> with the required items of all runs and of each run,
    /// the success rate of each run including the crafting bonus of the player and the price of all runs without taxes.
    /// </returns>
    private (CraftingResult? Error, IList<CraftingRequiredItemLink> Items, IList<CraftingRequiredItemLink>[] ItemsOfRuns, byte[] SuccessRates, int Price) GetRuns(Player player, byte runCount)
    {
        var (runsError, items, successRate) = this.GetRequiredItemsOfRuns(player, runCount);
        if (runsError is { } error)
        {
            return (error, items, [], [], 0);
        }

        IList<CraftingRequiredItemLink>[] itemsOfRuns = runCount == 1 ? [items] : SplitIntoRuns(items, runCount);
        byte[] successRates = runCount == 1 ? [successRate] : itemsOfRuns.Select(run => this.GetSuccessRateOfRun(player, run, successRate)).ToArray();

        // The price is based on the success rate of the items, so a bonus doesn't make the crafting more expensive.
        var price = itemsOfRuns.Select((run, index) => (long)this.GetPrice(successRates[index], run)).Sum();
        if (price > int.MaxValue)
        {
            return (CraftingResult.NotEnoughMoney, items, [], [], 0);
        }

        var bonus = player.Attributes?[Stats.CraftingBonusPercentage] ?? 0;
        return (null, items, itemsOfRuns, successRates.Select(rate => ApplyCraftingBonus(rate, bonus)).ToArray(), (int)price);
    }

    /// <summary>
    /// Performs the crafting with the specified items: each run changes its own items by its success or failure,
    /// and each successful run creates its result items.
    /// </summary>
    /// <param name="itemsOfRuns">The required items of each run.</param>
    /// <param name="player">The player.</param>
    /// <param name="socketSlot">The slot of the socket.</param>
    /// <param name="successRates">The success rate of each run.</param>
    /// <param name="successfulRuns">The indexes of the successful runs, which create their result items.</param>
    /// <returns>
    /// The created or modified item which is in the crafting dialog; if there are multiple, only the last one.
    /// And whether a run created or modified any item, including ones which were dropped.
    /// </returns>
    private async ValueTask<(Item? Item, bool HasResults)> DoTheMixAsync(IList<CraftingRequiredItemLink>[] itemsOfRuns, Player player, byte socketSlot, byte[] successRates, IList<int> successfulRuns)
    {
        for (var run = 0; run < itemsOfRuns.Length; run++)
        {
            var success = successfulRuns.Contains(run);
            var referencedItemsProtected = !success && itemsOfRuns[run].Any(link => link.ItemRequirement.FailResult == MixResult.DisappearAndProtectReferencedItems && link.Items.Any());
            foreach (var requiredItemLink in itemsOfRuns[run])
            {
                await this.RequiredItemChangeAsync(player, requiredItemLink, success, referencedItemsProtected).ConfigureAwait(false);
            }
        }

        Item? lastItem = null;
        var hasResults = false;
        foreach (var run in successfulRuns)
        {
            var resultItems = await this.CreateOrModifyResultItemsAsync(itemsOfRuns[run], player, socketSlot, successRates[run]).ConfigureAwait(false);
            hasResults |= resultItems.Count > 0;
            lastItem = resultItems.LastOrDefault(item => player.TemporaryStorage!.Items.Any(stored => ReferenceEquals(stored, item))) ?? lastItem;
        }

        return (lastItem, hasResults);
    }

    /// <summary>
    /// Changes the <see cref="CraftingRequiredItemLink.Items"/> depending on the success.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="itemLink">The item link.</param>
    /// <param name="success"><c>true</c>, if the crafting was successful; Otherwise, <c>false</c>.</param>
    /// <param name="referencedItemsProtected">
    /// <c>true</c>, if an item with <see cref="MixResult.DisappearAndProtectReferencedItems"/> protects the referenced items,
    /// so that they stay as is.
    /// </param>
    private async ValueTask RequiredItemChangeAsync(Player player, CraftingRequiredItemLink itemLink, bool success, bool referencedItemsProtected)
    {
        var mixResult = success ? itemLink.ItemRequirement.SuccessResult : itemLink.ItemRequirement.FailResult;
        if (referencedItemsProtected && itemLink.ItemRequirement.Reference > 0)
        {
            mixResult = MixResult.StaysAsIs;
        }

        switch (mixResult)
        {
            case MixResult.Disappear:
            case MixResult.DisappearAndProtectReferencedItems:
                var point = player.GameContext.PlugInManager.GetPlugInPoint<IItemDestroyedPlugIn>();
                foreach (var item in itemLink.Items)
                {
                    var pieces = itemLink.GetPieces(item);
                    if (pieces < CraftingRequiredItemLink.GetAllPieces(item))
                    {
                        // The other pieces of the stack belong to another run.
                        player.Logger.LogDebug("{0} pieces of item {1} are getting destroyed.", pieces, item);
                        item.Durability -= pieces;
                        continue;
                    }

                    player.Logger.LogDebug("Item {0} is getting destroyed.", item);
                    await player.TemporaryStorage!.RemoveItemAsync(item).ConfigureAwait(false);
                    await player.PersistenceContext.DeleteAsync(item).ConfigureAwait(false);
                    point?.ItemDestroyed(item);
                }

                break;
            case MixResult.ChaosWeaponAndFirstWingsDowngradedRandom:
                foreach (var item in itemLink.Items)
                {
                    var previousLevel = item.Level;
                    var hadSkill = item.HasSkill;
                    var optionLowered = false;
                    var previousMaxDurability = item.GetMaximumDurabilityOfOnePiece();

                    item.Level = (byte)this.Randomizer.NextInt(0, previousLevel);
                    if (item.HasSkill && !item.IsExcellent() && this.Randomizer.NextRandomBool())
                    {
                        item.HasSkill = false;
                    }

                    if (item.ItemOptions.FirstOrDefault(o => o.ItemOption?.OptionType == ItemOptionTypes.Option) is { } optionLink && this.Randomizer.NextRandomBool())
                    {
                        optionLowered = true;
                        if (optionLink.Level > 1)
                        {
                            optionLink.Level--;
                        }
                        else
                        {
                            await RemoveOptionAsync(player, item, optionLink).ConfigureAwait(false);
                        }
                    }

                    item.Durability = item.GetMaximumDurabilityOfOnePiece() * item.Durability / previousMaxDurability;
                    player.Logger.LogDebug(
                        "Item {0} was downgraded from level {1} to {2}. Skill removed: {3}. Item option lowered by 1 level: {4}.",
                        item,
                        previousLevel,
                        item.Level,
                        hadSkill && !item.HasSkill,
                        optionLowered);
                }

                break;
            case MixResult.ThirdWingsDowngradedRandom:
                foreach (var item in itemLink.Items)
                {
                    var previousLevel = item.Level;
                    item.Level -= (byte)(this.Randomizer.NextRandomBool() ? 2 : 3);
                    if (item.ItemOptions.FirstOrDefault(o => o.ItemOption?.OptionType == ItemOptionTypes.Option) is { } optionLink)
                    {
                        await RemoveOptionAsync(player, item, optionLink).ConfigureAwait(false);
                    }

                    item.Durability = item.GetMaximumDurabilityOfOnePiece();
                    player.Logger.LogDebug("Item {0} was downgraded from level {1} to {2}. Item option was removed.", item, previousLevel, item.Level);
                }

                break;
            case MixResult.LevelLowered:
                foreach (var item in itemLink.Items.Where(i => i.Level > itemLink.ItemRequirement.LevelAfterFail))
                {
                    var previousLevel = item.Level;
                    var previousMaxDurability = item.GetMaximumDurabilityOfOnePiece();
                    item.Level = itemLink.ItemRequirement.LevelAfterFail;
                    item.Durability = item.GetMaximumDurabilityOfOnePiece() * item.Durability / previousMaxDurability;
                    player.Logger.LogDebug("Item {Item} was lowered from level {PreviousLevel} to {Level}.", item, previousLevel, item.Level);
                }

                break;
            default:
                if (player.Logger.IsEnabled(LogLevel.Debug))
                {
                    itemLink.Items.ForEach(item => player.Logger.LogDebug("Item {0} stays as-is.", item));
                }

                // The item stays as is.
                break;
        }
    }
}