// <copyright file="BotShoppingHandler.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Bots;

using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.Offline;
using MUnique.OpenMU.GameLogic.PlayerActions;
using MUnique.OpenMU.GameLogic.PlayerActions.Items;
using MUnique.OpenMU.Pathfinding;

/// <summary>
/// Lets a bot trade with town merchants like a real player: when the backpack silts up or the potions
/// run low, the bot visits a merchant, sells its junk loot for Zen, repairs its gear and buys refills
/// with it - closing the economic loop (materializing supplies out of thin air stays only as an
/// emergency fallback, see the low threshold in <see cref="BotNavigator"/>). The trade uses the regular
/// player actions (<see cref="TalkNpcAction"/>, <see cref="SellItemToNpcAction"/>,
/// <see cref="BuyNpcItemAction"/>, <see cref="ItemRepairAction"/>), and while the dialog is open the
/// player state pauses the combat AI - the bot visibly "shops".
/// </summary>
internal static class BotShoppingHandler
{
    /// <summary>Start a shopping trip when fewer free backpack slots than this remain.</summary>
    private const int FreeSlotPressure = 20;

    /// <summary>Go restocking once a potion kind holds less than this share of the target stock.</summary>
    private const int PotionLowThresholdPercent = 66;

    /// <summary>Maximum purchases per potion kind per trip - a safety bound, the stock target is the real limit.</summary>
    private const int MaxPurchasesPerKind = 20;

    /// <summary>Maximum jewels bought per trip: a player buys one now and then, not a hoard at once.</summary>
    private const int MaxJewelPurchasesPerTrip = 3;

    /// <summary>Zen the bot keeps in reserve - it stops buying rather than spend its last coin.</summary>
    private const int MinZenReserve = 10000;

    /// <summary>
    /// Zen below which a trip for potions alone is pointless - the cheapest healing item a stock
    /// merchant sells still costs more than this, so the bot would walk there and buy nothing.
    /// </summary>
    private const int MinPotionMoney = 1000;

    /// <summary>
    /// Zen a bot keeps back before it spends anything on jewels. Jewels are a luxury next to potions and
    /// repairs, which keep the bot alive and fighting, so it only buys them out of real surplus.
    /// </summary>
    private const int JewelPurchaseReserve = 10_000_000;

    private static readonly TalkNpcAction TalkAction = new();
    private static readonly SellItemToNpcAction SellAction = new();
    private static readonly BuyNpcItemAction BuyAction = new();
    private static readonly ItemRepairAction RepairAction = new();
    private static readonly CloseNpcDialogAction CloseAction = new();

    /// <summary>
    /// Determines whether the bot should go shopping: the backpack is filling up with sellable junk,
    /// or a potion stack is running low (and there is Zen to restock with).
    /// </summary>
    /// <param name="player">The bot player.</param>
    /// <param name="getFareReserve">Gets the Zen the bot keeps for the warp to its hunting ground (see <see cref="HasPotionMoney"/>).
    /// Only called while a potion stack runs low - judging the hunting grounds of every map is not free.</param>
    public static bool NeedsShopping(OfflinePlayer player, Func<long> getFareReserve)
    {
        if (player.Inventory is not { } inventory)
        {
            return false;
        }

        if (IsUnderSlotPressure(inventory) && GetSellableJunk(player, inventory).Count > 0)
        {
            return true;
        }

        // A potion trip needs something to pay with: Zen, or loot to turn into Zen once it is there.
        // A broke bot buys nothing, so the trigger still stands when it gets back - and it sets off
        // again, and again, and never hunts, which is the only way it could have earned the money.
        // The emergency refill (see BotNavigator) keeps it alive meanwhile, at a stock deliberately
        // below this target - which is exactly what made the loop permanent rather than occasional.
        if (GetLowPotionKinds(player).Any()
            && (HasPotionMoney(player.Money, getFareReserve()) || GetSellableJunk(player, inventory).Count > 0))
        {
            return true;
        }

        // Both remaining triggers exist because a merchant trip is the ONLY moment a bot can turn its
        // loot into anything: selling and jewel spending both happen there. A filling backpack alone is
        // not enough of a trigger - it is exactly what the rest of this class stops happening, so a
        // tidy bot would sit on a hoard it can neither sell nor spend, forever.
        return BotJewelHandler.HasSurplus(player)
               || BotJewelHandler.HasPendingUpgrade(player);
    }

    /// <summary>
    /// Finds the position of a merchant NPC on the map, preferring the one which sells what the bot
    /// needs right now. The search runs over the map's LIVE objects, not the spawn configuration:
    /// wandering merchants exist in the configuration but are only spawned now and then (their spawn
    /// trigger is not automatic) - a bot walking to a configured but unspawned merchant would wait at an
    /// empty spot and give up its trip, forever.
    /// </summary>
    /// <param name="player">The bot player, whose current needs rank the merchants.</param>
    /// <param name="map">The game map.</param>
    public static Point? FindMerchantPosition(OfflinePlayer player, GameMap map)
    {
        // Covers the whole 256x256 map from its center.
        var merchants = map.GetNpcsInRange(new Point(128, 128), 256)
            .Where(n => n.Definition is { ObjectKind: NpcObjectKind.PassiveNpc, MerchantStore.Items.Count: > 0 })
            .ToList();

        // A map can have a merchant and still be useless for what the bot came for: Crywolf has a
        // blacksmith and a wandering merchant, neither of which stocks a single potion. Reporting "none
        // here" sends the bot home to a real town instead of walking it to a shop that cannot help it,
        // every cooldown, forever.
        if (GetLowPotionKinds(player).Any()
            && !merchants.Any(m => SellsPotions(m.Definition.MerchantStore!)))
        {
            return null;
        }

        var best = merchants
            .OrderByDescending(m => ScoreMerchant(player, m.Definition.MerchantStore!))
            .FirstOrDefault();
        return best?.Position;
    }

    /// <summary>
    /// Performs the actual trade with the merchant standing near the given position: opens the dialog,
    /// sells the junk loot, repairs the gear, buys refills and closes the dialog again.
    /// </summary>
    /// <param name="player">The bot player.</param>
    /// <param name="map">The game map.</param>
    /// <param name="merchantPosition">The position of the merchant.</param>
    /// <param name="fareReserve">The Zen the potion purchases leave untouched (see <see cref="HasPotionMoney"/>).</param>
    /// <returns>True, if a merchant was found and the trade ran; false if no merchant is there.</returns>
    public static async ValueTask<bool> TryTradeAsync(OfflinePlayer player, GameMap map, Point merchantPosition, long fareReserve)
    {
        var merchant = map.GetNpcsInRange(merchantPosition, 4)
            .FirstOrDefault(n => n.Definition is { ObjectKind: NpcObjectKind.PassiveNpc, MerchantStore.Items.Count: > 0 });
        if (merchant is null || player.Inventory is not { } inventory)
        {
            // Kept as a diagnostic: this exact case (a configured but unspawned merchant) hid the
            // wandering-merchant bug for a long time. At Debug it stays out of the default log but
            // surfaces the moment bot logging is turned up.
            player.Logger.LogDebug("Bot '{Name}' found no merchant near {Position} and gives up the trip.", player.Name, merchantPosition);
            return false;
        }

        // The goods worth a stall on the market go into the own store instead of to the NPC (see
        // BotMerchantPlugIn) - before the dialog opens, because the game moves nothing into a store
        // during an NPC dialog. Nothing happens while the plugin is off.
        await DiscardBackpackWingsAsync(player, inventory).ConfigureAwait(false);
        var stocked = await BotMerchandise.StockStoreAsync(player, GetSellableJunk(player, inventory)).ConfigureAwait(false);

        await TalkAction.TalkToNpcAsync(player, merchant).ConfigureAwait(false);
        if (player.OpenedNpc is null)
        {
            player.Logger.LogDebug("Bot '{Name}' could not open the dialog of '{Merchant}'.", player.Name, merchant.Definition.Designation);
            return false;
        }

        try
        {
            // Repairing first is not cosmetic: it is the one purchase the bot always makes, and for a
            // bot sitting at the money limit the Zen it spends is the only headroom its sales will
            // have. Selling first meant every sale was refused and the junk was destroyed instead,
            // while the repair a moment later freed enough room to have sold a good part of it.
            var repaired = await RepairGearAsync(player).ConfigureAwait(false);
            var (sold, unsold) = await SellJunkAsync(player, inventory).ConfigureAwait(false);

            var store = player.OpenedNpc.Definition.MerchantStore;
            var boughtPotions = store is null ? 0 : await BuyPotionsAsync(player, store, fareReserve).ConfigureAwait(false);
            var boughtJewels = store is null ? 0 : await BuyJewelsAsync(player, store).ConfigureAwait(false);

            // Only now, with every purchase of this visit paid for, is it settled how much room the
            // money limit really leaves: each Zen spent above buys back the chance to sell one more
            // piece instead of destroying it.
            var (soldLate, discarded) = await ClearUnsoldAsync(player, inventory, unsold).ConfigureAwait(false);
            sold += soldLate;

            // Logged even for a 0/0 visit: at Debug this is the bot's per-trip audit trail, telling
            // "went and had nothing to do" apart from a silently failed trip. Every counter reports
            // what REALLY happened - a sale which the money limit refused is not a sale.
            player.Logger.LogDebug(
                "Bot '{Name}' traded with '{Merchant}': stocked {Stocked} item(s) for the market, sold {Sold} item(s), discarded {Discarded}, repaired {Repaired}, bought {Potions} potion stack(s) and {Jewels} jewel(s), {Money} zen left.",
                player.Name,
                merchant.Definition.Designation,
                stocked,
                sold,
                discarded,
                repaired,
                boughtPotions,
                boughtJewels,
                player.Money);
        }
        finally
        {
            await CloseAction.CloseNpcDialogAsync(player).ConfigureAwait(false);
        }

        return true;
    }

    /// <summary>
    /// Whether the bot has Zen to spend on potions beyond the fare to its hunting ground.
    /// </summary>
    /// <param name="money">The Zen the bot holds.</param>
    /// <param name="fareReserve">The fare of the warp to the bot's hunting ground; 0 if it needs none.</param>
    /// <returns>True, if a potion trip can buy anything.</returns>
    /// <remarks>
    /// Spending the fare on potions trapped the bot in town: a potion trip from a map without a
    /// merchant takes it home for free, the purchase left it a few dozen Zen, and the warp back to its
    /// hunting ground became unaffordable. On the starter map it could not earn the fare either -
    /// the next trip spent whatever it had picked up. High-level bots ended up farming level 1
    /// monsters in Lorencia and Noria for good. Below the reserve the free emergency refill
    /// (see BotNavigator) keeps the bot supplied until its loot pays for the next trip.
    /// </remarks>
    internal static bool HasPotionMoney(long money, long fareReserve) => money >= MinPotionMoney + fareReserve;

    /// <summary>
    /// Destroys the wings in the backpack of the bot instead of selling them. A bot's wings are granted
    /// for free (see <see cref="BotWingHandler"/>), so like the outgrown pair they must never reach a
    /// player through the bot's store, nor turn into Zen at the NPC. Worn wings never get here; a pair
    /// in the backpack is one the bot could not put on again, and the next level milestone grants a new one.
    /// </summary>
    private static async ValueTask DiscardBackpackWingsAsync(OfflinePlayer player, IStorage inventory)
    {
        var wings = inventory.Items
            .Where(i => i.ItemSlot >= InventoryConstants.EquippableSlotsCount && i.IsWing())
            .ToList();
        foreach (var item in wings)
        {
            await player.DestroyInventoryItemAsync(item).ConfigureAwait(false);
            player.Logger.LogDebug("Bot '{Name}' discarded the wings '{Wings}' from its backpack.", player.Name, item);
        }
    }

    /// <summary>
    /// Collects the backpack items the bot has no use for. Not its potions, not the jewels within its
    /// working stock, and not a piece it would put on - but everything else goes, treasures included.
    /// Unlike a player, a bot cannot trade an excellent piece away, so hoarding one only silts up the
    /// backpack until the loot pickup stops entirely.
    /// </summary>
    private static List<Item> GetSellableJunk(OfflinePlayer player, IStorage inventory)
    {
        var keptJewels = new Dictionary<ItemIdentifier, int>();
        var junk = new List<Item>();

        foreach (var item in inventory.Items)
        {
            if (item.ItemSlot < InventoryConstants.EquippableSlotsCount
                || item.Definition is not { } definition
                || definition.IsAmmunition)
            {
                continue; // equipped, or an archer's arrows - selling those would disarm the bow.
            }

            if (!definition.IsSellableToNpc)
            {
                continue; // the merchant refuses it, and as unsold junk it would be destroyed under slot pressure.
            }

            if (item.IsWing())
            {
                continue; // never goods - see DiscardBackpackWingsAsync.
            }

            var identifier = new ItemIdentifier(definition.Number, definition.Group);
            if (HealingHandler.HealthPotionPriority.Contains(identifier)
                || HealingHandler.ManaPotionPriority.Contains(identifier))
            {
                continue; // the survival kit the offline AI drinks from.
            }

            if (BotJewelHandler.UsableJewels.Contains(identifier))
            {
                // Keep the working stock and sell the surplus, counting per kind while walking the
                // backpack: asking "is the stock full?" for each jewel on its own would answer yes for
                // every one of fifteen Souls at a limit of ten, and the bot would end up with none.
                var kept = keptJewels.GetValueOrDefault(identifier);
                if (kept < BotJewelHandler.GetStockLimit(player, identifier))
                {
                    keptJewels[identifier] = kept + 1;
                    continue;
                }

                junk.Add(item);
                continue;
            }

            // Whatever the bot would wear stays: selling a piece it picked up as an upgrade one tick
            // before it puts it on is pure loss.
            if (!BotEquipmentHandler.IsUpgradeFor(player, item))
            {
                junk.Add(item);
            }
        }

        return junk;
    }

    /// <summary>
    /// Sells the junk, most valuable piece first, so that a bot which is close to the money limit still
    /// captures as much of its loot as fits. What the limit refuses is handed back to the caller: it is
    /// offered once more after the purchases of this visit have freed some room.
    /// </summary>
    private static async ValueTask<(int Sold, List<Item> Unsold)> SellJunkAsync(OfflinePlayer player, IStorage inventory)
    {
        var junk = GetSellableJunk(player, inventory);

        // A looted orb or scroll waiting for the next learn pass is not an upgrade, so the classifier
        // above files it as junk - pull it back out here, where reading the skill list is safe: this
        // runs on the MU Helper tick, serialized with the learn pass that mutates it (never on the
        // navigator's timer, where NeedsShopping only decides whether a trip is worthwhile). Keeping it
        // out of this list also protects it from being destroyed as unsellable under slot pressure
        // downstream, which only ever sees what is returned here.
        junk.RemoveAll(item => BotSkillHandler.WantsSkillItem(player, item));

        var priceCalculator = new ItemPriceCalculator(player.GameContext.Configuration);
        var pricedJunk = junk
            .Select(i => (Item: i, Price: priceCalculator.CalculateSellingPrice(i, i.Durability())))
            .OrderByDescending(x => x.Price)
            .ToList();

        var sold = 0;
        var unsold = new List<Item>();
        foreach (var (item, _) in pricedJunk)
        {
            if (await SellAction.SellItemAsync(player, item.ItemSlot).ConfigureAwait(false))
            {
                sold++;
            }
            else
            {
                unsold.Add(item);
            }
        }

        return (sold, unsold);
    }

    /// <summary>
    /// Deals with what the money limit refused earlier. The purchases in between have spent Zen, so a
    /// second attempt sells whatever now fits. Only what is still refused is destroyed - there is no
    /// other way out of the backpack for it (a bot cannot trade, and dropping upgraded or excellent gear
    /// is something no player can do either), and a wedged bot is worse.
    /// Gear is only destroyed under slot pressure: a full wallet alone is no reason to burn loot, and it
    /// may well be sellable again next visit. Jewel surplus is not given that benefit of the doubt - a
    /// kind the bot cannot use at all, or the part above its stock limit, has no use to it whatsoever,
    /// and waiting for slot pressure just parks it in the backpack for hours.
    /// </summary>
    private static async ValueTask<(int Sold, int Discarded)> ClearUnsoldAsync(OfflinePlayer player, IStorage inventory, List<Item> unsold)
    {
        if (unsold.Count == 0)
        {
            return (0, 0);
        }

        var maximumMoney = player.GameContext.Configuration.MaximumInventoryMoney;
        var underPressure = IsUnderSlotPressure(inventory);
        var sold = 0;
        var discarded = 0;
        foreach (var item in unsold)
        {
            if (await SellAction.SellItemAsync(player, item.ItemSlot).ConfigureAwait(false))
            {
                sold++;
                continue;
            }

            if (underPressure || IsDeadWeight(item))
            {
                await player.DestroyInventoryItemAsync(item).ConfigureAwait(false);
                discarded++;
            }
        }

        if (discarded > 0)
        {
            player.Logger.LogDebug(
                "Bot '{Name}' destroyed {Count} item(s) it could not sell: its money is at the maximum of {Maximum}.",
                player.Name,
                discarded,
                maximumMoney);
        }

        return (sold, discarded);
    }

    /// <summary>
    /// Repairs the equipped gear while the merchant dialog is open, which is what earns the NPC discount
    /// (see <see cref="ItemPriceCalculator.CalculateRepairPrice"/>). Repairing in the field without a
    /// dialog - what the MU Helper's own auto repair does, and why it stays off for bots - pays the full
    /// price instead. The cost scales with the missing durability, so repairing on every visit costs
    /// about the same as one big repair later, and never lets an item reach zero, where the price is
    /// multiplied by the destroyed-item penalty on top.
    /// </summary>
    /// <returns>The number of items which were repaired.</returns>
    private static async ValueTask<int> RepairGearAsync(OfflinePlayer player)
    {
        if (player.Inventory is not { } inventory)
        {
            return 0;
        }

        var priceCalculator = new ItemPriceCalculator(player.GameContext.Configuration);
        var damaged = new List<(byte Slot, long Price)>();
        for (var slot = InventoryConstants.FirstEquippableItemSlotIndex; slot <= InventoryConstants.LastEquippableItemSlotIndex; slot++)
        {
            if (slot == InventoryConstants.PetSlot)
            {
                continue; // pets are repaired by the pet trainer, not here.
            }

            if (inventory.GetItem(slot) is { } item
                && item.CanBeRepaired()
                && item.Durability() < item.GetMaximumDurabilityOfOnePiece())
            {
                damaged.Add((slot, priceCalculator.CalculateRepairPrice(item, true)));
            }
        }

        // Cheapest first, and never spend down to nothing: repairing everything a bot owns can cost more
        // than it has, and `RepairAllItemsAsync` would take the money for the first pieces and stop -
        // leaving the rest at zero durability AND the bot too poor to shop again, which is a trap it
        // cannot get out of, because the merchant trip is the only place its gear ever gets repaired.
        var repaired = 0;
        foreach (var (slot, price) in damaged.OrderBy(d => d.Price))
        {
            if (player.Money - price < MinZenReserve)
            {
                continue;
            }

            await RepairAction.RepairItemAsync(player, slot).ConfigureAwait(false);
            if (inventory.GetItem(slot) is { } item
                && item.Durability() >= item.GetMaximumDurabilityOfOnePiece())
            {
                repaired++;
            }
        }

        return repaired;
    }

    /// <summary>
    /// Restocks the potions the offline AI actually drinks, buying the biggest stack the bot can afford
    /// of the best kind the merchant offers. Merchants often carry the same potion as a small and a large
    /// stack; taking the first match would buy the tiny one twenty times over.
    /// </summary>
    private static async ValueTask<int> BuyPotionsAsync(OfflinePlayer player, ItemStorage store, long fareReserve)
    {
        var target = GetPotionStockTarget(player);
        var bought = 0;
        foreach (var priority in GetLowPotionKinds(player))
        {
            for (var i = 0; i < MaxPurchasesPerKind && GetCharges(player, priority) < target; i++)
            {
                if (FindBestOffer(player, store, priority, fareReserve) is not { } offer)
                {
                    break; // the merchant has none of this kind, or none the bot can afford.
                }

                var moneyBefore = player.Money;
                await BuyAction.BuyItemAsync(player, offer.ItemSlot).ConfigureAwait(false);
                if (player.Money >= moneyBefore)
                {
                    break; // purchase failed (no money / no space)
                }

                bought++;
            }
        }

        return bought;
    }

    /// <summary>
    /// Buys the jewels the bot can spend on its own gear, if the merchant happens to sell any. No stock
    /// merchant does, so on a default configuration this simply never fires - it is here for servers
    /// which put jewels into their shops, where it turns a bot's Zen into actual progress instead of
    /// letting it pile up against the money limit.
    /// </summary>
    private static async ValueTask<int> BuyJewelsAsync(OfflinePlayer player, ItemStorage store)
    {
        var bought = 0;
        foreach (var identifier in BotJewelHandler.UsableJewels)
        {
            var stockLimit = BotJewelHandler.GetStockLimit(player, identifier);
            while (bought < MaxJewelPurchasesPerTrip
                   && BotJewelHandler.CountInStock(player, identifier) < stockLimit
                   && FindAffordableOffer(player, store, identifier, JewelPurchaseReserve) is { } offer)
            {
                var moneyBefore = player.Money;
                await BuyAction.BuyItemAsync(player, offer.ItemSlot).ConfigureAwait(false);
                if (player.Money >= moneyBefore)
                {
                    break; // purchase failed (no money / no space)
                }

                bought++;
            }
        }

        return bought;
    }

    /// <summary>
    /// Gets the potion kinds whose stock is running low, as the priority lists the offline AI drinks by.
    /// The charges are counted over the whole list, not per item number: a bot with a full stack of
    /// medium healing potions is not out of healing just because it holds no large ones.
    /// </summary>
    private static IEnumerable<ItemIdentifier[]> GetLowPotionKinds(Player player)
    {
        var low = GetPotionStockTarget(player) * PotionLowThresholdPercent / 100;
        if (GetCharges(player, HealingHandler.HealthPotionPriority) < low)
        {
            yield return HealingHandler.HealthPotionPriority;
        }

        if (GetCharges(player, HealingHandler.ManaPotionPriority) < low)
        {
            yield return HealingHandler.ManaPotionPriority;
        }
    }

    private static int GetPotionStockTarget(Player player)
        => BotFeaturePlugIn.GetConfiguration(player.GameContext)?.GetEffectivePotionStockCharges() ?? 60;

    private static int GetCharges(Player player, ItemIdentifier[] kinds)
    {
        return (int)(player.Inventory?.Items
            .Where(i => i.Definition is { } definition && kinds.Contains(new ItemIdentifier(definition.Number, definition.Group)))
            .Sum(i => i.Durability) ?? 0);
    }

    /// <summary>
    /// Finds the best offer for a potion list: the highest priority kind the merchant has and the bot can
    /// afford, and of that kind the biggest stack - one purchase of a 255 charge stack beats twenty
    /// purchases of a stack of three, in Zen spent per charge as well as in backpack slots used.
    /// </summary>
    private static Item? FindBestOffer(Player player, ItemStorage store, ItemIdentifier[] priority, long fareReserve)
    {
        foreach (var identifier in priority)
        {
            // Only the fare is held back, no general reserve: potions are what keeps the bot alive and
            // hunting. A general reserve meant a bot which the repair had left just under it walked to
            // the merchant and bought nothing at all - the trip trigger now asks for the same money
            // (see HasPotionMoney), so it can't go shopping for what it may not spend.
            if (FindAffordableOffer(player, store, identifier, fareReserve) is { } offer)
            {
                return offer;
            }
        }

        return null;
    }

    private static Item? FindAffordableOffer(Player player, ItemStorage store, ItemIdentifier identifier, long reserve)
    {
        var priceCalculator = new ItemPriceCalculator(player.GameContext.Configuration);
        return store.Items
            .Where(i => Matches(i, identifier))
            .Where(i => priceCalculator.CalculateFinalBuyingPrice(i) + reserve <= player.Money)
            .OrderByDescending(i => i.Durability)
            .FirstOrDefault();
    }

    /// <summary>
    /// Ranks a merchant by what the bot needs right now: the one which sells its potions wins while they
    /// run low, otherwise a jewel seller is worth the walk. Without this a bot with a full potion stock
    /// still always walked to the potion girl, past the merchant which had what it actually wanted.
    /// </summary>
    private static int ScoreMerchant(OfflinePlayer player, ItemStorage store)
    {
        var needsPotions = GetLowPotionKinds(player).Any();
        var sellsPotions = SellsPotions(store);
        var sellsJewels = BotJewelHandler.UsableJewels
            .Any(identifier => store.Items.Any(i => Matches(i, identifier)));

        var score = 0;
        if (sellsPotions)
        {
            score += needsPotions ? 2 : 1;
        }

        if (sellsJewels)
        {
            score += needsPotions ? 1 : 2;
        }

        return score;
    }

    /// <summary>
    /// A jewel which reached the junk list: either a kind the bot can never spend, or the part of a
    /// usable kind above its stock limit. Unlike a piece of gear it has no second life - the bot cannot
    /// wear it or trade it, and what it mixes with is covered by the stock - so when the money limit
    /// refuses the sale there is nothing left to wait for.
    /// </summary>
    private static bool IsDeadWeight(Item item)
    {
        if (item.Definition is not { } definition)
        {
            return false;
        }

        var identifier = new ItemIdentifier(definition.Number, definition.Group);
        return BotJewelHandler.UsableJewels.Contains(identifier)
               || BotJewelHandler.UnusableJewels.Contains(identifier);
    }

    private static bool SellsPotions(ItemStorage store)
        => HealingHandler.HealthPotionPriority.Concat(HealingHandler.ManaPotionPriority)
            .Any(identifier => store.Items.Any(i => Matches(i, identifier)));

    private static bool Matches(Item item, ItemIdentifier identifier)
        => item.Definition is { } definition && identifier == new ItemIdentifier(definition.Number, definition.Group);

    private static bool IsUnderSlotPressure(IStorage inventory)
        => inventory.FreeSlots.Count() < FreeSlotPressure;
}
