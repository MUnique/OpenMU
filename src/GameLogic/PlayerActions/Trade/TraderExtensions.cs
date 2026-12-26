// <copyright file="TraderExtensions.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Trade;

/// <summary>
/// Extensions for <see cref="ITrader"/>.
/// </summary>
internal static class TraderExtensions
{
    /// <summary>
    /// Determines whether the trader has an open personal store, which excludes it from taking part in a trade.
    /// </summary>
    /// <param name="trader">The trader.</param>
    /// <returns><c>true</c>, if the trader has an open personal store; otherwise, <c>false</c>.</returns>
    /// <remarks>
    /// See <see cref="PlayerState.AllowsPersonalStoreTransactions"/> why a store and a trade exclude each other.
    /// </remarks>
    internal static bool HasOpenStore(this ITrader trader)
    {
        return trader is Player { ShopStorage.StoreOpen: true };
    }
}
