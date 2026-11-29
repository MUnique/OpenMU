// <copyright file="MossRewardLimits.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns.MossMerchant;

/// <summary>
/// The limits of the values of the <see cref="MossRewardItem"/>.
/// </summary>
public static class MossRewardLimits
{
    /// <summary>
    /// The maximum percentage. A chance of this value always succeeds.
    /// </summary>
    public const int MaximumPercentage = 100;

    /// <summary>
    /// The maximum item group. The item group is stored in four bits of the item identifier of the client.
    /// </summary>
    public const byte MaximumItemGroup = 15;

    /// <summary>
    /// The maximum item level which an item can have.
    /// </summary>
    public const byte MaximumItemLevel = 15;

    /// <summary>
    /// The maximum level of the additional option (+4, +8, +12, +16).
    /// </summary>
    public const byte MaximumAdditionalOptionLevel = 4;

    /// <summary>
    /// The number of different excellent options of an item.
    /// </summary>
    public const byte MaximumExcellentOptions = 6;
}
