// <copyright file="DefaultInitialItems.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.PlugIns.InitialItems;

/// <summary>
/// The items which newly created characters get by default, as configuration of the <see cref="InitialItemsPlugIn"/>.
/// </summary>
internal static class DefaultInitialItems
{
    /// <summary>
    /// Gets the type ids of the removed plug-ins which added the default items before.
    /// </summary>
    public static IEnumerable<Guid> RemovedPlugIns => InitialItemsPlugIn.RemovedPlugIns;

    /// <summary>
    /// Creates the configuration with the default items.
    /// Items and character classes which don't exist in the game version are left out.
    /// </summary>
    /// <param name="gameConfiguration">The game configuration.</param>
    /// <param name="isIncluded">Determines by the type id of the removed plug-in, if its item is included. By default, all are.</param>
    /// <returns>The configuration.</returns>
    public static InitialItemsConfiguration Create(GameConfiguration gameConfiguration, Func<Guid, bool>? isIncluded = null)
        => InitialItemsPlugIn.CreateDefaultItemsConfiguration(gameConfiguration, isIncluded);
}
