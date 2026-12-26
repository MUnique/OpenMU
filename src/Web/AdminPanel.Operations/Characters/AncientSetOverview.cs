// <copyright file="AncientSetOverview.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Characters;

/// <summary>The pieces of an ancient set which a character owns.</summary>
/// <param name="SetId">The identifier of the set.</param>
/// <param name="Name">The name of the set.</param>
/// <param name="Pieces">All pieces of the set.</param>
public sealed record AncientSetOverview(Guid SetId, string Name, IReadOnlyList<AncientSetPiece> Pieces)
{
    /// <summary>Gets the number of different pieces which the character owns.</summary>
    public int OwnedPieces => this.Pieces.Count(piece => piece.Equipped + piece.InInventory + piece.InVault > 0);
}
