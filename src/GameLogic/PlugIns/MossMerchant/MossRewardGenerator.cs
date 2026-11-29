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
    /// Generates a reward of the specified group.
    /// </summary>
    /// <param name="configuration">The game configuration which contains the item definitions.</param>
    /// <param name="group">The reward group.</param>
    /// <param name="defaults">The default values of the rewards.</param>
    /// <returns>The generated item, or <c>null</c> if no reward could be resolved.</returns>
    public Item? Generate(GameConfiguration configuration, MossRewardGroup group, MossRewardProfile defaults)
    {
        return this.Generate(configuration, group, defaults, out _);
    }

    /// <summary>
    /// Generates a reward of the specified group.
    /// </summary>
    /// <param name="configuration">The game configuration which contains the item definitions.</param>
    /// <param name="group">The reward group.</param>
    /// <param name="defaults">The default values of the rewards.</param>
    /// <param name="selectedReward">The selected reward entry; <c>null</c> if nothing could be generated.</param>
    /// <returns>The generated item, or <c>null</c> if no reward could be resolved.</returns>
    public Item? Generate(GameConfiguration configuration, MossRewardGroup group, MossRewardProfile defaults, out MossRewardItem? selectedReward)
    {
        var candidates = group.Rewards
            .Select(reward => (Reward: reward, Profile: reward.Resolve(defaults), Definition: FindDefinition(configuration, reward)))
            .Where(candidate => candidate.Profile.Weight > 0 && candidate.Definition is not null)
            .ToList();

        selectedReward = null;
        if (candidates.Count == 0)
        {
            return null;
        }

        var selected = candidates.SelectWeightedRandom(candidates.Select(candidate => candidate.Profile.Weight), randomizer);
        if (selected.Definition is not { } definition)
        {
            return null;
        }

        selectedReward = selected.Reward;
        var item = new TemporaryItem
        {
            Definition = definition,
            Durability = definition.Durability,
        };

        this._enhancer.Enhance(item, selected.Profile);
        return item;
    }

    private static ItemDefinition? FindDefinition(GameConfiguration configuration, MossRewardItem reward)
    {
        // Items which need sockets are no valid rewards, because sockets are never generated.
        return configuration.Items.FirstOrDefault(item => item.IsActive && item.MaximumSockets == 0 && item.Group == reward.ItemGroup && item.Number == reward.ItemNumber);
    }
}
