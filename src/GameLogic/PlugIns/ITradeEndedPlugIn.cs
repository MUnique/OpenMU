// <copyright file="ITradeEndedPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns;

using System.Runtime.InteropServices;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// A plugin interface which is called when a trade ended after it was opened, whether it was completed, cancelled or failed.
/// </summary>
/// <remarks>
/// It's called once per trade, after the inventories and the zen are settled. A trade request which was declined, or
/// which timed out before the trade window was opened, doesn't end a trade, so it isn't reported.
/// An error of a plugin is logged and doesn't affect the trade.
/// </remarks>
[PlugInPoint("Trade ended", "Is called when a trade ended, whether it was completed, cancelled or failed.")]
[Guid("1EF7EC8D-F920-4F04-816D-A7BC6EC66ED2")]
public interface ITradeEndedPlugIn
{
    /// <summary>
    /// Is called when a trade ended.
    /// </summary>
    /// <param name="args">The result of the trade and the offers of both participants.</param>
    /// <returns>The task.</returns>
    ValueTask TradeEndedAsync(TradeEndedArgs args);
}
