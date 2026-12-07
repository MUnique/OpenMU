// <copyright file="ObjectFilterMatch.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Map.Map;

/// <summary>
/// A monster or player which matches the object filter of the live map.
/// </summary>
/// <param name="Id">The id of the object on the map.</param>
/// <param name="Name">The name of the object.</param>
/// <param name="X">The x coordinate of the object.</param>
/// <param name="Y">The y coordinate of the object.</param>
/// <param name="IsPlayer">A value indicating whether the object is a player; otherwise it's a monster.</param>
public sealed record ObjectFilterMatch(int Id, string Name, int X, int Y, bool IsPlayer);
