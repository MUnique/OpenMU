// <copyright file="MossRewardGenerator.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns.MossMerchant;

using MUnique.OpenMU.DataModel.Configuration.Items;

/// <summary>
/// Generates the rewards of a <see cref="MossRewardGroup"/>: it selects one by weight and lets the
/// <see cref="MossRewardEnhancer"/> roll its properties.
/// </summary>
/// <remarks>
/// All balancing values come from the selected <see cref="MossRewardItem"/> and the defaults. Items which can have
/// sockets are skipped, because their sockets would be missing.
/// </remarks>
/// <param name="randomizer">The randomizer. Passing it explicitly keeps tests deterministic.</param>
public sealed class MossRewardGenerator(IRandomizer randomizer)
{
    private readonly MossRewardEnhancer _enhancer = new(randomizer);

    /// <summary>
    /// Generates a reward of the specified group and returns it together with the selected reward entry.
    /// </summary>
    /// <param name="configuration">The game configuration which contains the item definitions.</param>
    /// <param name="group">The reward group.</param>
    /// <param name="defaults">The default values of the rewards.</param>
    /// <returns>The generated item and its selected reward entry, or <c>null</c> if no reward could be resolved.</returns>
    public (Item Item, MossRewardItem SelectedReward)? GenerateReward(GameConfiguration configuration, MossRewardGroup group, MossRewardProfile defaults)
    {
        var activeItems = BuildActiveRewardItemLookup(configuration);
        var candidates = new List<(MossRewardItem Reward, int Weight, ItemDefinition Definition)>();
        foreach (var reward in group.Rewards)
        {
            var weight = reward.Weight ?? defaults.Weight;
            if (weight > 0 && activeItems.TryGetValue((reward.ItemGroup, reward.ItemNumber), out var definition))
            {
                candidates.Add((reward, weight, definition));
            }
        }

        if (candidates.Count == 0)
        {
            return null;
        }

        var selected = candidates.SelectWeightedRandom(candidates.Select(candidate => candidate.Weight), randomizer);
        if (selected.Definition is not { } selectedDefinition)
        {
            return null;
        }

        var item = new TemporaryItem
        {
            Definition = selectedDefinition,
            Durability = selectedDefinition.Durability,
        };

        this._enhancer.Enhance(item, selected.Reward.Resolve(defaults));
        return (item, selected.Reward);
    }

    private static Dictionary<(byte Group, short Number), ItemDefinition> BuildActiveRewardItemLookup(GameConfiguration configuration)
    {
        var result = new Dictionary<(byte Group, short Number), ItemDefinition>();
        foreach (var item in configuration.Items)
        {
            // Items which need sockets are no valid rewards, because sockets are never generated.
            if (item.IsActive && item.MaximumSockets == 0)
            {
                result.TryAdd((item.Group, item.Number), item);
            }
        }

        return result;
    }
}
