// <copyright file="TradeOpenResult.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

/// <summary>
/// The outcome of <see cref="TradeSession.TryOpenAsync"/>.
/// </summary>
internal enum TradeOpenResult
{
    /// <summary>
    /// This call opened the trade. Both participants may answer that they accepted it.
    /// </summary>
    Opened,

    /// <summary>
    /// This call owned the attempt, but it failed. The caller has to cancel the trade.
    /// </summary>
    Failed,

    /// <summary>
    /// Another call owns the attempt, or the trade already ended. The caller must neither answer nor cancel,
    /// because the call which owns the attempt announces its outcome.
    /// </summary>
    ClaimLost,
}
