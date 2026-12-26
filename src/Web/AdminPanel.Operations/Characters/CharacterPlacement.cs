// <copyright file="CharacterPlacement.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Characters;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.PlayerActions;
using MUnique.OpenMU.Persistence;

/// <summary>Determines where an offline character can be placed.</summary>
internal static class CharacterPlacement
{
    /// <summary>Determines whether the game keeps characters on the map when they log in.</summary>
    /// <param name="configuration">The configuration.</param>
    /// <param name="map">The map.</param>
    /// <returns><c>false</c> for inactive maps and maps of mini games, from which characters are moved away.</returns>
    internal static bool IsPossibleMap(GameConfiguration configuration, GameMapDefinition map)
        => map.IsActive && configuration.MiniGameDefinitions?.Any(definition => Equals(definition.Entrance?.Map, map)) is not true;

    /// <summary>Refuses a place at which the character couldn't enter the game.</summary>
    /// <param name="configuration">The configuration.</param>
    /// <param name="map">The map.</param>
    /// <param name="x">The horizontal coordinate.</param>
    /// <param name="y">The vertical coordinate.</param>
    internal static void Validate(GameConfiguration configuration, GameMapDefinition? map, byte x, byte y)
    {
        if (map is null)
        {
            throw new AdminOperationException("The map doesn't exist.", AdminOperationErrorKind.InvalidInput);
        }

        if (!IsPossibleMap(configuration, map))
        {
            throw new AdminOperationException("The map is inactive or belongs to an event. The game would move the character away at the next login.", AdminOperationErrorKind.InvalidInput);
        }

        if (map.TerrainData is not null && !new GameMapTerrain(map).WalkMap[x, y])
        {
            throw new AdminOperationException("The coordinates are not walkable on this map.", AdminOperationErrorKind.InvalidInput);
        }
    }

    /// <summary>Gets the safe zone to which a stuck character can be moved.</summary>
    /// <param name="configuration">The configuration.</param>
    /// <param name="character">The character.</param>
    /// <returns>The map and coordinates, which are the same for each call; <c>null</c>, if there is no safe zone.</returns>
    internal static (GameMapDefinition Map, byte X, byte Y)? GetRescueTarget(GameConfiguration configuration, Character character)
    {
        var fallbacks = configuration.Maps.OrderBy(candidate => candidate.Number).ThenBy(candidate => candidate.Discriminator);
        var candidates = new[] { character.CurrentMap?.SafezoneMap, character.CurrentMap, character.CharacterClass?.HomeMap }
            .Concat(fallbacks)
            .Where(candidate => candidate is not null && IsPossibleMap(configuration, candidate))
            .ToArray();
        if (configuration.GetActiveSpawnMap(candidates) is not { } map || !IsPossibleMap(configuration, map))
        {
            return null;
        }

        var terrain = new GameMapTerrain(map);
        if (map.GetSafezoneGate(terrain) is not { } gate)
        {
            return null;
        }

        var (centerX, centerY) = ((gate.X1 + gate.X2) / 2, (gate.Y1 + gate.Y2) / 2);
        var (x, y) = Enumerable.Range(gate.X1, Math.Max(gate.X2 - gate.X1, 0) + 1)
            .SelectMany(x => Enumerable.Range(gate.Y1, Math.Max(gate.Y2 - gate.Y1, 0) + 1).Select(y => (X: x, Y: y)))
            .OrderByDescending(tile => terrain.WalkMap[tile.X, tile.Y])
            .ThenBy(tile => Math.Abs(tile.X - centerX) + Math.Abs(tile.Y - centerY))
            .First();
        return (map, (byte)x, (byte)y);
    }

    /// <summary>Gets the name and number of a map.</summary>
    /// <param name="map">The map.</param>
    /// <returns>The description.</returns>
    internal static string Describe(GameMapDefinition? map) => map is null ? string.Empty : $"{map.Name} ({map.Number})";
}
