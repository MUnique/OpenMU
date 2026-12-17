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

    /// <inheritdoc/>
    public async ValueTask<(CraftingResult Result, Item? Item)> DoMixAsync(Player player, byte socketSlot)
    {
        using var loggerScope = player.Logger.BeginScope(this.GetType());
        if (player.TemporaryStorage is null)
        {
            return (CraftingResult.Failed, null);
        }

        if (await this.CheckPreconditionsAsync(player).ConfigureAwait(false) is { } preconditionError)
        {
            return (preconditionError, null);
        }

        var (error, items, successRate, price) = this.GetRequiredItemsAndPrice(player);
        if (error is not null)
        {
            return (error.Value, null);
        }

        player.Logger.LogInformation("Crafting success chance: {successRate} %", successRate);

        if (!await this._castleSiegeTaxProvider.TryPayChaosCostAsync(player, price).ConfigureAwait(false))
        {
            return (CraftingResult.NotEnoughMoney, null);
        }

        await player.InvokeViewPlugInAsync<IUpdateMoneyPlugIn>(p => p.UpdateMoneyAsync()).ConfigureAwait(false);

        var success = Rand.NextRandomBool(successRate);
        if (success)
        {
            player.Logger.LogInformation("Crafting succeeded with success chance: {successRate} %", successRate);
            if (await this.DoTheMixAsync(items, player, socketSlot, successRate).ConfigureAwait(false) is { } item)
            {
                player.Logger.LogInformation("Crafted item: {item}", item);

                // Reset backup inventory to avoid old items are restored after success and sudden disconnect of the client.
                // Newly created items are not in the backup inventory, so they won't be restored in case of a disconnect.
                // So the best solution is to just clear it and rely on the restore mechanism for the temporary storage.
                player.BackupInventory = null;

                return (CraftingResult.Success, item);
            }

            player.Logger.LogInformation("Crafting handler failed to mix the items.");
            return (CraftingResult.Failed, null);
        }

        player.Logger.LogInformation("Crafting failed with success chance: {successRate} %", successRate);

        // Reset backup inventory to avoid items are restored after failure and sudden disconnect of the client.
        player.BackupInventory = null;
        var referencedItemsProtected = items.Any(link => link.ItemRequirement.FailResult == MixResult.DisappearAndProtectReferencedItems && link.Items.Any());
        foreach (var i in items)
        {
            await this.RequiredItemChangeAsync(player, i, false, referencedItemsProtected).ConfigureAwait(false);
        }

        return (CraftingResult.Failed, null);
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
        if (this.TryGetRequiredItems(player, out var items, out var successRate) is { } error)
        {
            return (error, items, successRate, 0);
        }

        // The price is based on the success rate of the items, so a bonus doesn't make the crafting more expensive.
        var price = this.GetPrice(successRate, items);
        return (null, items, ApplyCraftingBonus(successRate, player.Attributes?[Stats.CraftingBonusPercentage] ?? 0), price);
    }

    /// <inheritdoc/>
    public virtual (byte SuccessRate, int Price)? GetPreview(Player player)
    {
        return this.GetRequiredItemsAndPrice(player) is (null, _, var successRate, var price) ? (successRate, price) : null;
    }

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
    /// Performs the crafting with the specified items.
    /// </summary>
    /// <param name="requiredItems">The required items.</param>
    /// <param name="player">The player.</param>
    /// <param name="socketSlot">The slot of the socket.</param>
    /// <param name="successRate">The success rate of the combination.</param>
    /// <returns>
    /// The created or modified item. If there are multiple, only the last one is returned.
    /// </returns>
    private async ValueTask<Item?> DoTheMixAsync(IList<CraftingRequiredItemLink> requiredItems, Player player, byte socketSlot, byte successRate)
    {
        foreach (var requiredItemLink in requiredItems)
        {
            await this.RequiredItemChangeAsync(player, requiredItemLink, true, false).ConfigureAwait(false);
        }

        var resultItems = await this.CreateOrModifyResultItemsAsync(requiredItems, player, socketSlot, successRate).ConfigureAwait(false);
        return resultItems.LastOrDefault();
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

                    item.Level = (byte)Rand.NextInt(0, previousLevel);
                    if (item.HasSkill && !item.IsExcellent() && Rand.NextRandomBool())
                    {
                        item.HasSkill = false;
                    }

                    if (item.ItemOptions.FirstOrDefault(o => o.ItemOption?.OptionType == ItemOptionTypes.Option) is { } optionLink && Rand.NextRandomBool())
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
                    item.Level -= (byte)(Rand.NextRandomBool() ? 2 : 3);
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