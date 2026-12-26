// <copyright file="TradeEndedArgs.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns;

using MUnique.OpenMU.GameLogic.Views.Trade;

/// <summary>
/// The arguments of <see cref="ITradeEndedPlugIn"/>.
/// </summary>
/// <param name="Result">The result of the trade.</param>
/// <param name="Requester">The offer of the participant which requested the trade.</param>
/// <param name="Responder">The offer of the participant which got requested.</param>
public record TradeEndedArgs(TradeResult Result, TradeOffer Requester, TradeOffer Responder);
