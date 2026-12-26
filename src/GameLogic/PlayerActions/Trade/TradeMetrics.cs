// <copyright file="TradeMetrics.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Trade;

using System.Diagnostics.Metrics;

/// <summary>
/// The metrics of the trade, kept apart from the actions so that the session can count without depending on them.
/// </summary>
internal static class TradeMetrics
{
    private static readonly Meter TradeMeter = new(MeterName);

    /// <summary>
    /// Gets the name of the meter of the trades.
    /// </summary>
    internal static string MeterName => typeof(TradeMetrics).Namespace ?? nameof(TradeMetrics);

    /// <summary>
    /// Gets the counter for finished trades.
    /// </summary>
    internal static Counter<int> FinishedTrades { get; } = TradeMeter.CreateCounter<int>("FinishedTradesCount");

    /// <summary>
    /// Gets the counter for cancelled trades. It is incremented once per participant.
    /// </summary>
    internal static Counter<int> CancelledTrades { get; } = TradeMeter.CreateCounter<int>("CancelledTradesCount");
}
