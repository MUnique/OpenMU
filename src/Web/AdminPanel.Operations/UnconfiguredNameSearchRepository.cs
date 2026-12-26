// <copyright file="UnconfiguredNameSearchRepository.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations;

using System.Threading;
using MUnique.OpenMU.Persistence.Search;

/// <summary>Finds nothing when a host has no database, e.g. in the demo mode.</summary>
internal sealed class UnconfiguredNameSearchRepository : INameSearchRepository
{
    /// <inheritdoc />
    public ValueTask<IReadOnlyList<NameMatch>> SearchAsync(string text, int limit, CancellationToken cancellationToken = default) => ValueTask.FromResult<IReadOnlyList<NameMatch>>([]);
}
