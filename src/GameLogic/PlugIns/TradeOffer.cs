// <copyright file="TradeOffer.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns;

using MUnique.OpenMU.GameLogic.Views.Trade;

/// <summary>
/// What one participant had put into a trade when it ended.
/// </summary>
/// <param name="Trader">The participant. Its current <see cref="ITrader.Money"/> and inventory are those after the trade ended.</param>
/// <param name="Money">The zen which the participant offered. It was given to the partner only when the result is <see cref="TradeResult.Success"/>.</param>
/// <param name="Items">The items which the participant offered. They belong to the partner only when the result is <see cref="TradeResult.Success"/>.</param>
public record TradeOffer(ITrader Trader, int Money, IReadOnlyList<Item> Items);
