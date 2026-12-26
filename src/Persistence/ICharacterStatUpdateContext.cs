// <copyright file="ICharacterStatUpdateContext.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence;

using MUnique.OpenMU.DataModel.Entities;

/// <summary>
/// A context that can load only characters and stats affected by a data update.
/// </summary>
public interface ICharacterStatUpdateContext
{
    /// <summary>
    /// Gets tracked characters with the relevant stat values without loading unrelated character data.
    /// </summary>
    /// <param name="definitionIds">The affected attribute definition identifiers.</param>
    /// <param name="maximum">The threshold which must be exceeded.</param>
    /// <returns>The affected characters with their matching stats.</returns>
    ValueTask<IReadOnlyList<Character>> GetCharactersWithStatsAboveAsync(IReadOnlyCollection<Guid> definitionIds, float maximum);
}
