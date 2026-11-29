// <copyright file="MossMerchantItemConstants.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

/// <summary>
/// The item identifiers of the moss merchant: the shop items, which only stand for a category, and the rare rewards.
/// </summary>
public static class MossMerchantItemConstants
{
    /// <summary>
    /// Gets the shop item of the category "Sword/Mace/Spear"; it is never handed out.
    /// </summary>
    public static ItemIdentifier MossSwordMaceSpear => new(71, 13);

    /// <summary>
    /// Gets the shop item of the category "Staff"; it is never handed out.
    /// </summary>
    public static ItemIdentifier MossStaff => new(72, 13);

    /// <summary>
    /// Gets the shop item of the category "Bow/Crossbow"; it is never handed out.
    /// </summary>
    public static ItemIdentifier MossBowCrossbow => new(73, 13);

    /// <summary>
    /// Gets the shop item of the category "Scepter"; it is never handed out.
    /// </summary>
    public static ItemIdentifier MossScepter => new(74, 13);

    /// <summary>
    /// Gets the shop item of the category "Stick"; it is never handed out.
    /// </summary>
    public static ItemIdentifier MossStick => new(75, 13);

    /// <summary>
    /// Gets the Brova, the rare reward of the category "Sword/Mace/Spear".
    /// </summary>
    public static ItemIdentifier Brova => new(11, 3);

    /// <summary>
    /// Gets the Chromatic Staff, the rare reward of the category "Staff".
    /// </summary>
    public static ItemIdentifier ChromaticStaff => new(33, 5);

    /// <summary>
    /// Gets the Aileen Bow, the rare reward of the category "Bow/Crossbow".
    /// </summary>
    public static ItemIdentifier AileenBow => new(24, 4);

    /// <summary>
    /// Gets the Striker Scepter, the rare reward of the category "Scepter".
    /// </summary>
    public static ItemIdentifier StrikerScepter => new(18, 2);

    /// <summary>
    /// Gets the Raven Stick, the rare reward of the category "Stick".
    /// </summary>
    public static ItemIdentifier RavenStick => new(34, 5);
}
