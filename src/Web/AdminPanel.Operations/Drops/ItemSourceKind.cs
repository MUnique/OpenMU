// <copyright file="ItemSourceKind.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Drops;

/// <summary>The kind of place which provides an item.</summary>
public enum ItemSourceKind
{
    /// <summary>A monster drops the item.</summary>
    Monster,

    /// <summary>A box contains the item, e.g. a Box of Kundun.</summary>
    Box,

    /// <summary>A merchant sells the item.</summary>
    Merchant,

    /// <summary>The cash shop sells the item.</summary>
    CashShop,

    /// <summary>The item is the result of a crafting recipe.</summary>
    Crafting,

    /// <summary>The item is needed for a crafting recipe.</summary>
    CraftingIngredient,

    /// <summary>The item is a part of an ancient set.</summary>
    AncientSet,

    /// <summary>A quest rewards the item.</summary>
    Quest,

    /// <summary>A mini game rewards the item.</summary>
    MiniGame,
}
