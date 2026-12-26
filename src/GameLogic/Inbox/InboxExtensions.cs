// <copyright file="InboxExtensions.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Inbox;

using System.Globalization;
using MUnique.OpenMU.GameLogic.Views.Inventory;

/// <summary>
/// Extensions for the inbox of the selected character of a player.
/// </summary>
public static class InboxExtensions
{
    /// <summary>
    /// Tells the player what waits in the inbox: one message with the number of entries, and one message per entry.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="maximumEntries">The maximum number of entries which are listed.</param>
    public static async ValueTask ShowInboxAsync(this Player player, int maximumEntries)
    {
        var entries = await player.RunPersistenceExclusiveAsync(() => GetEntriesAsync(player)).ConfigureAwait(false);
        if (entries.Count == 0)
        {
            await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.InboxIsEmpty)).ConfigureAwait(false);
            return;
        }

        await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.InboxEntriesWait), entries.Count).ConfigureAwait(false);
        foreach (var entry in entries.Take(maximumEntries))
        {
            await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.InboxEntryLine), entry.Number, GetContent(entry, player.Culture), entry.SenderName).ConfigureAwait(false);
        }

        if (entries.Count > maximumEntries)
        {
            await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.MoreWaitingItemsNotNamed), entries.Count - maximumEntries).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Moves the items and the money of the inbox into the inventory, as far as they fit there. The rest stays in the inbox.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="number">The number of the entry; <c>null</c>, if everything should be claimed.</param>
    public static async ValueTask ClaimInboxAsync(this Player player, int? number)
    {
        await player.RunPersistenceExclusiveAsync(async () =>
        {
            // E.g. during a trade, the inventory must not change.
            if (player.PlayerState.CurrentState != PlayerState.EnteredWorld || player.Inventory is null || player.ShopStorage is not { } shop)
            {
                await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.InboxCantClaimNow)).ConfigureAwait(false);
                return;
            }

            var entries = await GetEntriesAsync(player).ConfigureAwait(false);
            if (number is not null)
            {
                entries = entries.Where(entry => entry.Number == number).ToList();
            }

            if (entries.Count == 0)
            {
                await player.ShowLocalizedBlueMessageAsync(number is null ? nameof(PlayerMessage.InboxIsEmpty) : nameof(PlayerMessage.InboxEntryNotFound), number).ConfigureAwait(false);
                return;
            }

            // A purchase in the personal store changes the inventory of the seller while holding this lock.
            using (await shop.StoreLock.LockAsync().ConfigureAwait(false))
            {
                foreach (var entry in entries)
                {
                    await ClaimAsync(player, entry).ConfigureAwait(false);
                }
            }

            // What was moved and the change of the inbox are part of the same context, so they are saved together. If this
            // save fails, the next one includes them; and without another save, everything is still in the inbox.
            try
            {
                await player.SaveProgressAsync().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                player.Logger.LogError(ex, "Couldn't save after player {Player} claimed something of the inbox; it's saved with the next save.", player);
            }
        }).ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the short name of an item for the messages about the inbox: its name and level, and the kinds of its options.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <param name="culture">The culture.</param>
    /// <returns>The short name of the item.</returns>
    internal static string GetInboxName(this Item item, CultureInfo culture)
    {
        var parts = new List<string> { item.Definition?.Name.GetTranslation(culture) ?? string.Empty };
        if (item.Level > 0)
        {
            parts.Add($"+{item.Level}");
        }

        if (item.HasSkill && item.Definition?.Skill is { } skill)
        {
            parts.Add($"+{skill.Name.GetTranslation(culture)}");
        }

        parts.AddRange(item.ItemOptions
            .Select(link => link.ItemOption?.OptionType?.Name.GetTranslation(culture))
            .Where(name => !string.IsNullOrEmpty(name))
            .Distinct()
            .Select(name => $"+{name}"));

        // The durability of the mobility talisman is the number of its remaining uses.
        var isStack = item.IsStackable() && item.Definition is { } definition && new ItemIdentifier(definition.Number, definition.Group) != ItemConstants.TalismanOfMobility;
        var pieces = isStack ? (int)item.Durability : 1;
        return (pieces > 1 ? $"{pieces} x " : string.Empty) + string.Join(' ', parts);
    }

    /// <summary>
    /// Gets the text for an amount of money.
    /// </summary>
    /// <param name="money">The amount of money.</param>
    /// <param name="culture">The culture.</param>
    /// <returns>The text.</returns>
    internal static string GetMoneyText(int money, CultureInfo culture) => $"{money.ToString("N0", culture)} Zen";

    private static async ValueTask<IReadOnlyList<InboxEntry>> GetEntriesAsync(Player player)
    {
        return player.SelectedCharacter is { } character
            ? await player.PersistenceContext.GetUnclaimedInboxEntriesAsync(character.Id).ConfigureAwait(false)
            : [];
    }

    private static string GetContent(InboxEntry entry, CultureInfo culture)
    {
        var content = (entry.Attachments?.Items ?? []).Select(item => item.GetInboxName(culture));
        if (entry.Attachments?.Money is > 0 and var money)
        {
            content = content.Append(GetMoneyText(money, culture));
        }

        return string.Join(", ", content);
    }

    private static async ValueTask ClaimAsync(Player player, InboxEntry entry)
    {
        var claimed = new List<string>();
        if (entry.Attachments is { } attachments)
        {
            foreach (var item in attachments.Items.ToList())
            {
                if (await TryTakeItemAsync(player, attachments, item).ConfigureAwait(false))
                {
                    claimed.Add(item.GetInboxName(player.Culture));
                }
            }

            if (attachments.Money is > 0 and var money && player.TryAddMoney(money))
            {
                attachments.Money = 0;
                claimed.Add(GetMoneyText(money, player.Culture));
            }

            if (claimed.Count > 0)
            {
                player.Logger.LogInformation("Player {Player} claimed {Claimed} of the inbox entry {Entry}.", player, claimed, entry);
                await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.InboxClaimed), entry.Number, string.Join(", ", claimed)).ConfigureAwait(false);
            }

            if (attachments.Items.Count > 0 || attachments.Money > 0)
            {
                await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.InboxNoSpace), entry.Number, GetContent(entry, player.Culture)).ConfigureAwait(false);
                return;
            }
        }

        entry.ClaimedAt = DateTime.UtcNow;
        if (entry.Attachments is { } emptyStorage)
        {
            entry.Attachments = null;
            await player.PersistenceContext.DeleteAsync(emptyStorage).ConfigureAwait(false);
        }
    }

    private static async ValueTask<bool> TryTakeItemAsync(Player player, ItemStorage attachments, Item item)
    {
        // An item without a definition is kept until its definition is back.
        if (item.Definition is null || player.Inventory!.CheckInvSpace(item) is null)
        {
            return false;
        }

        attachments.Items.Remove(item);
        if (!await player.Inventory.AddItemAsync(item).ConfigureAwait(false))
        {
            attachments.Items.Add(item);
            return false;
        }

        await player.InvokeViewPlugInAsync<IItemAppearPlugIn>(p => p.ItemAppearAsync(item)).ConfigureAwait(false);
        return true;
    }
}
