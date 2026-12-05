// <copyright file="MossRewardDefaults.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns.MossMerchant;

/// <summary>
/// Provides the default reward groups of the moss merchant.
/// </summary>
/// <remarks>
/// The common rewards of a group are the socket-less weapons of its category, without the excluded ones; they use the
/// default values of the <see cref="MossRewardProfile"/>. The rare item (Brova, Chromatic Staff, Aileen Bow, Striker
/// Scepter, Raven Stick) is a common reward, too, but that entry never gets excellent options: the rare entry with its
/// own values, excellent options and announcement has a chance of about one percent. The number ranges are inclusive;
/// items are referenced by group and number, because the default configuration has no <see cref="GameConfiguration"/>.
/// </remarks>
internal static class MossRewardDefaults
{
    /// <summary>
    /// The weight of the rare reward for each common reward of its group. With the default weight of the common
    /// rewards (<see cref="MossRewardProfile.DefaultWeight"/>), this makes a chance of about one percent.
    /// </summary>
    internal const int RareWeightPerCommonReward = 1;

    /// <summary>
    /// The item group of swords.
    /// </summary>
    private const byte SwordsGroup = 0;

    /// <summary>
    /// The item group of axes.
    /// </summary>
    private const byte AxesGroup = 1;

    /// <summary>
    /// The item group of maces and scepters.
    /// </summary>
    private const byte MaceAndScepterGroup = 2;

    /// <summary>
    /// The item group of spears.
    /// </summary>
    private const byte SpearsGroup = 3;

    /// <summary>
    /// The item group of bows and crossbows.
    /// </summary>
    private const byte BowsGroup = 4;

    /// <summary>
    /// The item group of staves, sticks and books.
    /// </summary>
    private const byte StaffGroup = 5;

    /// <summary>
    /// The minimum number of excellent options of the rare reward.
    /// </summary>
    private const byte RareMinimumExcellentOptions = 2;

    /// <summary>
    /// The maximum number of excellent options of the rare reward, limited by the excellent option definition of the item.
    /// </summary>
    private const byte RareMaximumExcellentOptions = 3;

    private static readonly CategoryDefinition[] Categories =
    [
        // Swords, axes, maces and spears.
        new(
            MossMerchantItemConstants.MossSwordMaceSpear,
            MossMerchantItemConstants.Brova,
            [
                (SwordsGroup, [(0, 18), (20, 25), (31, 31)]),
                (AxesGroup, [(0, 8)]),
                (MaceAndScepterGroup, [(0, 5), (7, 7)]),
                (SpearsGroup, [(0, 10)]),
            ],
            [(SwordsGroup, 22), (SwordsGroup, 23)]), // Bone Blade, Explosion Blade

        // Staves.
        new(
            MossMerchantItemConstants.MossStaff,
            MossMerchantItemConstants.ChromaticStaff,
            [
                (StaffGroup, [(0, 6), (8, 9), (11, 13)]),
            ],
            [(StaffGroup, 12), (StaffGroup, 13)]), // Grand Viper Staff, Platina Staff

        // Bows and crossbows.
        new(
            MossMerchantItemConstants.MossBowCrossbow,
            MossMerchantItemConstants.AileenBow,
            [
                (BowsGroup, [(0, 5), (8, 14), (16, 17), (19, 22)]),
            ],
            [(BowsGroup, 21)]), // Sylph Wind Bow

        // Scepters.
        new(
            MossMerchantItemConstants.MossScepter,
            MossMerchantItemConstants.StrikerScepter,
            [
                (MaceAndScepterGroup, [(8, 12), (14, 15)]),
            ],
            [(MaceAndScepterGroup, 14)]), // Soleil Scepter

        // Sticks and books.
        new(
            MossMerchantItemConstants.MossStick,
            MossMerchantItemConstants.RavenStick,
            [
                (StaffGroup, [(14, 19), (21, 23)]),
            ],
            [(StaffGroup, 19)]), // Storm Blitz Stick
    ];

    /// <summary>
    /// Gets the weapons which are never handed out, although their item number is inside the range of their category.
    /// </summary>
    internal static IEnumerable<ItemIdentifier> ExcludedWeapons =>
        Categories.SelectMany(category => category.Excluded.Select(excluded => new ItemIdentifier(excluded.Number, excluded.Group)));

    /// <summary>
    /// Creates the default reward groups, one for each moss shop item.
    /// </summary>
    /// <returns>The default reward groups.</returns>
    internal static IList<MossRewardGroup> CreateRewardGroups()
    {
        return Categories.Select(CreateRewardGroup).ToList();
    }

    private static MossRewardGroup CreateRewardGroup(CategoryDefinition category)
    {
        var group = new MossRewardGroup
        {
            MossItemGroup = category.ShopItem.Group,
            MossItemNumber = category.ShopItem.Number!.Value,
        };

        foreach (var (itemGroup, ranges) in category.Pools)
        {
            foreach (var number in ranges.SelectMany(range => Enumerable.Range(range.First, range.Last - range.First + 1)))
            {
                if (!category.Excluded.Contains((itemGroup, (short)number)))
                {
                    group.Rewards.Add(new MossRewardItem { ItemGroup = itemGroup, ItemNumber = (short)number });
                }
            }
        }

        group.Rewards.Add(new MossRewardItem
        {
            ItemGroup = category.Rare.Group,
            ItemNumber = category.Rare.Number!.Value,
            ExcellentChancePercentage = 0,
        });

        group.Rewards.Add(CreateRareReward(category.Rare, group.Rewards.Count));
        return group;
    }

    private static MossRewardItem CreateRareReward(ItemIdentifier item, int commonRewardCount)
    {
        return new MossRewardItem
        {
            ItemGroup = item.Group,
            ItemNumber = item.Number!.Value,
            Announce = true,
            Weight = commonRewardCount * RareWeightPerCommonReward,
            SkillChancePercentage = MossRewardLimits.MaximumPercentage,
            ExcellentChancePercentage = MossRewardLimits.MaximumPercentage,
            MinimumExcellentOptions = RareMinimumExcellentOptions,
            MaximumExcellentOptions = RareMaximumExcellentOptions,
        };
    }

    /// <summary>
    /// A category: its shop item, its rare reward, the ranges of the common rewards and the excluded weapons.
    /// </summary>
    /// <remarks>
    /// A weapon is excluded if it has no excellent version (level 380) or if its excellent version is stronger than
    /// the rare reward.
    /// </remarks>
    /// <param name="ShopItem">The shop item which stands for the category.</param>
    /// <param name="Rare">The rare reward of the category.</param>
    /// <param name="Pools">The ranges of the item numbers of the common rewards, per item group.</param>
    /// <param name="Excluded">The weapons which are never handed out, although their number is inside a range.</param>
    private sealed record CategoryDefinition(
        ItemIdentifier ShopItem,
        ItemIdentifier Rare,
        (byte Group, (short First, short Last)[] Ranges)[] Pools,
        (byte Group, short Number)[] Excluded);
}
