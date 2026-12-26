// <copyright file="IMiniGameContextFactoryPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.MiniGames;

using System.Runtime.InteropServices;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// A strategy which creates the <see cref="MiniGameContext"/> for the mini games of a <see cref="MiniGameType"/>.
/// </summary>
/// <remarks>
/// A mini game whose type has no active strategy is hosted by a plain <see cref="MiniGameContext"/>, which has no
/// event-specific rules. Only one strategy per type is effective, so to replace a strategy, it has to be deactivated.
/// </remarks>
[Guid("9333E5EA-4CF1-4FCB-8FAB-6B3FF31811A0")]
[PlugInPoint("Mini game context factories", "Strategies which create the context with the rules of a mini game, selected by the type of the mini game.")]
public interface IMiniGameContextFactoryPlugIn : IStrategyPlugIn<MiniGameType>
{
    /// <summary>
    /// Creates the context of a mini game.
    /// </summary>
    /// <param name="key">The key of the mini game.</param>
    /// <param name="definition">The definition of the mini game.</param>
    /// <param name="gameContext">The game context to which the mini game belongs.</param>
    /// <param name="mapInitializer">The map initializer, which creates the map of the mini game.</param>
    /// <returns>The created context.</returns>
    MiniGameContext CreateContext(MiniGameMapKey key, MiniGameDefinition definition, IGameContext gameContext, IMapInitializer mapInitializer);
}
