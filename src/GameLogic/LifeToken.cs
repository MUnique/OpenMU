// <copyright file="LifeToken.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using System.Threading;

/// <summary>
/// Immutable identity for a single player death and its pending respawn lifecycle.
/// Respawn timers, map-change handoffs, and interaction cleanups bind to this token so
/// a stale continuation cannot complete a newer death.
/// </summary>
internal sealed class LifeToken
{
    /// <summary>
    /// Initializes a new instance of the <see cref="LifeToken"/> class.
    /// </summary>
    /// <param name="death">The death information associated with this life end, if any.</param>
    /// <param name="cancellationToken">The cancellation token for this death's respawn.</param>
    public LifeToken(DeathInformation? death, CancellationToken cancellationToken)
    {
        this.Death = death;
        this.CancellationToken = cancellationToken;
    }

    /// <summary>
    /// Gets the death information associated with this token, if any.
    /// </summary>
    public DeathInformation? Death { get; }

    /// <summary>
    /// Gets the cancellation token for this death's pending respawn.
    /// </summary>
    public CancellationToken CancellationToken { get; }
}
