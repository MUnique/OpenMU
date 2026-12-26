// <copyright file="INameSearchRepository.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Search;

using System.Threading;

/// <summary>Finds accounts, characters and guilds by a part of their name.</summary>
public interface INameSearchRepository
{
    /// <summary>
    /// Finds the names which contain the text, regardless of the case and accents. Names which start with it come first.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="limit">The maximum number of matches of each kind.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The matches, ordered by their kind.</returns>
    ValueTask<IReadOnlyList<NameMatch>> SearchAsync(string text, int limit, CancellationToken cancellationToken = default);
}
