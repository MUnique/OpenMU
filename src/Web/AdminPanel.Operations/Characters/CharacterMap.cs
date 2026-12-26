// <copyright file="CharacterMap.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Characters;

/// <summary>A place on a map.</summary>
/// <param name="MapId">The identifier of the map.</param>
/// <param name="Number">The number of the map.</param>
/// <param name="Name">The name of the map.</param>
/// <param name="X">The horizontal coordinate.</param>
/// <param name="Y">The vertical coordinate.</param>
/// <param name="IsPossible">Whether a character stays there when it logs in.</param>
public sealed record CharacterMap(Guid MapId, short Number, string Name, byte X, byte Y, bool IsPossible);
