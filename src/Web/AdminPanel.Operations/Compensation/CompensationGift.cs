// <copyright file="CompensationGift.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Compensation;

using MUnique.OpenMU.Interfaces;

/// <summary>The gift which each recipient of a campaign gets.</summary>
/// <param name="Type">The type.</param>
/// <param name="Amount">The amount of money or coins. It's ignored for items.</param>
/// <param name="Item">The item; <c>null</c> for money and coins.</param>
public sealed record CompensationGift(CompensationGiftType Type, int Amount = 0, ItemSpecification? Item = null)
{
    /// <summary>Gets a value indicating whether the account gets the gift, and not a character.</summary>
    internal bool IsForAccount => this.Type is not (CompensationGiftType.Zen or CompensationGiftType.Item);
}
