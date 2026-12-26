// <copyright file="CompensationGiftType.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Compensation;

/// <summary>The type of a gift. The names are stored with each delivery.</summary>
public enum CompensationGiftType
{
    /// <summary>Money for the inventory of a character.</summary>
    Zen,

    /// <summary>An item for the inventory of a character.</summary>
    Item,

    /// <summary>WCoin (C) for an account.</summary>
    WCoinC,

    /// <summary>WCoin (P) for an account.</summary>
    WCoinP,

    /// <summary>Goblin points for an account.</summary>
    GoblinPoints,
}
