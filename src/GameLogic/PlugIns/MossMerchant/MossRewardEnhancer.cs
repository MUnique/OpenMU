// <copyright file="MossRewardEnhancer.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns.MossMerchant;

using MUnique.OpenMU.DataModel.Configuration.Items;

/// <summary>
/// Rolls the properties of a reward: level, skill, luck, additional and excellent options, as far as the profile and
/// the item allow.
/// </summary>
/// <remarks>
/// An item with excellent options is always reset to level +0; ancient and socket options are never added.
/// </remarks>
/// <param name="randomizer">The randomizer.</param>
internal sealed class MossRewardEnhancer(IRandomizer randomizer)
{
    private const byte ExcellentItemLevel = 0;

    /// <summary>
    /// Rolls the properties of the item and adds them to it.
    /// </summary>
    /// <param name="item">The item, which needs to have its definition set.</param>
    /// <param name="profile">The values of the reward which was selected for the item.</param>
    public void Enhance(Item item, MossRewardProfile profile)
    {
        var definition = item.Definition!;
        var hasExcellentOptions = this.TryAddExcellentOptions(item, definition, profile);

        item.Level = hasExcellentOptions ? ExcellentItemLevel : this.RollLevel(profile, definition);
        item.HasSkill = definition.Skill is not null && (hasExcellentOptions || this.Roll(profile.SkillChancePercentage));

        this.TryAddLuck(item, definition, profile);
        this.TryAddAdditionalOption(item, definition, profile);

        // Like for dropped items, the durability depends on the level and the excellent options.
        item.Durability = item.GetMaximumDurabilityOfOnePiece();
    }

    private static IList<IncreasableItemOption> GetPossibleOptions(ItemDefinition definition, ItemOptionType optionType, out ItemOptionDefinition? optionDefinition)
    {
        optionDefinition = definition.PossibleItemOptions
            .FirstOrDefault(option => option.PossibleOptions.Any(possible => object.Equals(possible.OptionType, optionType)));

        return optionDefinition?.PossibleOptions
            .Where(option => object.Equals(option.OptionType, optionType))
            .ToList() ?? [];
    }

    private byte RollLevel(MossRewardProfile profile, ItemDefinition definition)
    {
        return (byte)Math.Min(this.NextInRange(profile.MinimumLevel, profile.MaximumLevel), definition.MaximumItemLevel);
    }

    private bool TryAddExcellentOptions(Item item, ItemDefinition definition, MossRewardProfile profile)
    {
        if (!this.Roll(profile.ExcellentChancePercentage))
        {
            return false;
        }

        var possibleOptions = GetPossibleOptions(definition, ItemOptionTypes.Excellent, out var optionDefinition);
        if (optionDefinition is null)
        {
            return false;
        }

        var count = this.NextInRange(profile.MinimumExcellentOptions, profile.MaximumExcellentOptions);
        count = Math.Min(count, Math.Min(optionDefinition.MaximumOptionsPerItem, possibleOptions.Count));
        for (var i = 0; i < count; i++)
        {
            var option = possibleOptions.SelectRandom(randomizer)!;
            possibleOptions.Remove(option);
            item.ItemOptions.Add(new ItemOptionLink { ItemOption = option, Level = 0 });
        }

        return item.ItemOptions.Count > 0;
    }

    private void TryAddLuck(Item item, ItemDefinition definition, MossRewardProfile profile)
    {
        if (this.Roll(profile.LuckChancePercentage)
            && GetPossibleOptions(definition, ItemOptionTypes.Luck, out _).FirstOrDefault() is { } luck)
        {
            item.ItemOptions.Add(new ItemOptionLink { ItemOption = luck, Level = 0 });
        }
    }

    private void TryAddAdditionalOption(Item item, ItemDefinition definition, MossRewardProfile profile)
    {
        if (!this.Roll(profile.AdditionalOptionChancePercentage)
            || GetPossibleOptions(definition, ItemOptionTypes.Option, out _).SelectRandom(randomizer) is not { } additionalOption)
        {
            return;
        }

        var level = this.NextInRange(profile.MinimumAdditionalOptionLevel, profile.MaximumAdditionalOptionLevel);
        if (additionalOption.LevelDependentOptions.Count > 0)
        {
            level = Math.Min(level, additionalOption.LevelDependentOptions.Max(levelOption => levelOption.Level));
        }

        if (level > 0)
        {
            item.ItemOptions.Add(new ItemOptionLink { ItemOption = additionalOption, Level = level });
        }
    }

    /// <summary>
    /// Gets a random number between the minimum and the maximum, both inclusive.
    /// </summary>
    private int NextInRange(int minimum, int maximum)
    {
        return randomizer.NextInt(minimum, Math.Max(minimum, maximum) + 1);
    }

    /// <summary>
    /// Rolls the chance; 0 and 100 percent are decided without consuming a random number.
    /// </summary>
    private bool Roll(int chancePercentage)
    {
        return chancePercentage switch
        {
            <= 0 => false,
            >= MossRewardLimits.MaximumPercentage => true,
            _ => randomizer.NextRandomBool(chancePercentage),
        };
    }
}
