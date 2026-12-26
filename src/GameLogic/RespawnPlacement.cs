// <copyright file="RespawnPlacement.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using MUnique.OpenMU.AttributeSystem;

/// <summary>
/// Holds the state of one respawn placement: the attributes changed when the next life started,
/// whether it already started, and whether the respawn token was released. It also builds the
/// <see cref="ForcedPlacementPlan"/> which the map transition invokes, so the respawn method doesn't
/// have to keep that state in mutable locals and closures.
/// </summary>
internal sealed class RespawnPlacement
{
    private readonly RespawnCoordinator _coordinator;
    private readonly Player _player;
    private readonly LifeToken _life;

    private IReadOnlyList<IAttribute> _changes = Array.Empty<IAttribute>();
    private bool _prepared;
    private bool _tokenReleased;

    /// <summary>
    /// Initializes a new instance of the <see cref="RespawnPlacement"/> class.
    /// </summary>
    /// <param name="coordinator">The coordinator which owns the life.</param>
    /// <param name="player">The player which is placed.</param>
    /// <param name="life">The life which this placement belongs to.</param>
    public RespawnPlacement(RespawnCoordinator coordinator, Player player, LifeToken life)
    {
        this._coordinator = coordinator;
        this._player = player;
        this._life = life;
        this.Plan = new ForcedPlacementPlan
        {
            IsCurrent = this.IsCurrent,
            TryPrepare = this.TryPrepare,
            PublishPreparedAttributes = () => this._player.PublishStatChangesAsync(this._changes),
            Complete = this.Complete,
            ClearsRespawnToken = false,
        };
    }

    /// <summary>
    /// Gets a value indicating whether the next life already started, i.e. the vitals were revived.
    /// </summary>
    public bool IsPrepared => this._prepared;

    /// <summary>
    /// Gets a value indicating whether the respawn token was released and its source has to be disposed.
    /// </summary>
    public bool TokenReleased => this._tokenReleased;

    /// <summary>
    /// Gets the plan which the map transition executes for this placement.
    /// </summary>
    public ForcedPlacementPlan Plan { get; }

    /// <summary>
    /// Releases the respawn token if the placement is still responsible for it. Safe to call more than
    /// once: the first successful release wins and the flag never goes back to <c>false</c>.
    /// </summary>
    internal void Complete()
    {
        // The token may already have been released by an earlier callback, so never downgrade the flag.
        this._tokenReleased |= this._coordinator.TryCompleteDeathRespawn(this._life);
    }

    private bool IsCurrent()
        => this._prepared
            ? this._coordinator.IsPlacementContinuationValid(this._life)
            : this._coordinator.IsLifeStillClaimed(this._life);

    private bool TryPrepare()
    {
        if (!this._coordinator.TryPrepareForRespawn(this._life, out var changes))
        {
            return false;
        }

        this._changes = changes;
        this._prepared = true;
        return true;
    }
}
