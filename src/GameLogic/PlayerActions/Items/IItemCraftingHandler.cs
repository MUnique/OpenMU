// <copyright file="IItemCraftingHandler.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Items;

using MUnique.OpenMU.GameLogic.PlayerActions.Craftings;
using MUnique.OpenMU.GameLogic.Views.NPC;

/// <summary>
/// Interface for an item crafting handler.
/// </summary>
public interface IItemCraftingHandler
{
    /// <summary>
    /// Gets the most runs this handler can check and execute at once. A crafting runs up to the smaller of this and
    /// its <see cref="DataModel.Configuration.ItemCrafting.ItemCrafting.MaximumRunCount"/>.
    /// </summary>
    /// <remarks>
    /// A handler which doesn't support more than one run keeps this default implementation.
    /// </remarks>
    byte MaximumRunCount => 1;

    /// <summary>
    /// Mixes the items of the <see cref="Player.TemporaryStorage"/> with this crafting handler.
    /// </summary>
    /// <param name="player">The mixing player.</param>
    /// <param name="socketSlot">The socket slot index for the <see cref="MountSeedSphereCrafting"/> and <see cref="RemoveSeedSphereCrafting"/>. It's a 0-based index.</param>
    /// <returns>The crafting result and the resulting item; if there are multiple, only the last one is returned.</returns>
    ValueTask<(CraftingResult Result, Item? Item)> DoMixAsync(Player player, byte socketSlot);

    /// <summary>
    /// Tries to get the required items for this crafting.
    /// If they can't be get or something is wrong, a <see cref="CraftingResult"/> with the
    /// corresponding error is returned. Otherwise, it's <c>null</c>.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="items">The items.</param>
    /// <param name="successRateByItems">The success rate by items.</param>
    /// <returns><c>null</c>, if the required items could be get; Otherwise, the corresponding error is returned.</returns>
    CraftingResult? TryGetRequiredItems(Player player, out IList<CraftingRequiredItemLink> items, out byte successRateByItems);

    /// <summary>
    /// Gets the success rate and price of this crafting for the items in the crafting dialog, without changing anything.
    /// </summary>
    /// <remarks>
    /// A handler which doesn't know its success rate and price in advance keeps this default implementation.
    /// It returns 0 for both when the required items are there, so that the client still knows the crafting
    /// and allows to start it.
    /// </remarks>
    /// <param name="player">The player.</param>
    /// <returns>
    /// The success rate including the crafting bonus of the player and the price without taxes;
    /// <c>null</c>, if the items in the crafting dialog don't match this crafting.
    /// </returns>
    (byte SuccessRate, int Price)? GetPreview(Player player)
    {
        return this.TryGetRequiredItems(player, out _, out _) is null ? (0, 0) : null;
    }

    /// <summary>
    /// Mixes the items of the <see cref="Player.TemporaryStorage"/> with this crafting handler, in more than one run.
    /// The dialog contains the items of all runs.
    /// </summary>
    /// <remarks>
    /// A handler which doesn't support more than one run keeps this default implementation.
    /// </remarks>
    /// <param name="player">The mixing player.</param>
    /// <param name="socketSlot">The socket slot index, see <see cref="DoMixAsync(Player, byte)"/>.</param>
    /// <param name="runCount">The number of runs.</param>
    /// <returns>The crafting result, which is a success when at least one run succeeded, and the resulting item; if there are multiple, only the last one is returned.</returns>
    ValueTask<(CraftingResult Result, Item? Item)> DoMixAsync(Player player, byte socketSlot, byte runCount)
    {
        return runCount == 1
            ? this.DoMixAsync(player, socketSlot)
            : ValueTask.FromResult<(CraftingResult, Item?)>((CraftingResult.IncorrectMixItems, null));
    }

    /// <summary>
    /// Gets the lowest success rate of the runs and the price of all runs, when the items in the crafting dialog are
    /// the ones of the specified number of runs, without changing anything.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="runCount">The number of runs.</param>
    /// <returns>
    /// The lowest success rate of the runs including the crafting bonus of the player and the price of all runs without taxes;
    /// <c>null</c>, if the items in the crafting dialog don't match this crafting with this number of runs.
    /// </returns>
    (byte SuccessRate, int Price)? GetPreview(Player player, byte runCount)
    {
        return runCount == 1 ? this.GetPreview(player) : null;
    }
}