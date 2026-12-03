// <copyright file="MossMerchantState.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns.MossMerchant;

using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.PlugIns.PeriodicTasks;

/// <summary>
/// The state of the moss merchant of a game server.
/// </summary>
public class MossMerchantState : PeriodicTaskGameServerState
{
    private readonly List<NonPlayerCharacter> _merchants = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="MossMerchantState"/> class.
    /// </summary>
    /// <param name="context">The context.</param>
    public MossMerchantState(IGameContext context)
        : base(context)
    {
    }

    /// <summary>
    /// Gets the merchants which are currently spawned by the schedule.
    /// </summary>
    public IReadOnlyList<NonPlayerCharacter> Merchants => this._merchants;

    /// <summary>
    /// Adds a spawned merchant to the state.
    /// </summary>
    /// <param name="merchant">The merchant.</param>
    internal void AddMerchant(NonPlayerCharacter merchant) => this._merchants.Add(merchant);

    /// <summary>
    /// Clears all spawned merchants from the state.
    /// </summary>
    internal void ClearMerchants() => this._merchants.Clear();
}
