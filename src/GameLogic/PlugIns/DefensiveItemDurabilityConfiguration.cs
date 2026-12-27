// <copyright file="DefensiveItemDurabilityConfiguration.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns;

using MUnique.OpenMU.DataModel.Composition;

/// <summary>
/// Configuration for the <see cref="DefensiveItemDurabilityPlugIn"/>.
/// </summary>
/// <remarks>The default values come from the original implementation.</remarks>
public class DefensiveItemDurabilityConfiguration
{
    /// <summary>
    /// Gets or sets the factor by which the defense of a shield counts against its wear. With a higher factor, it wears slower.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.DefensiveItemDurabilityConfiguration_ShieldDefenseFactor_Name))]
    [Range(0.01, 100_000)]
    public double ShieldDefenseFactor { get; set; } = 5;

    /// <summary>
    /// Gets or sets the factor by which the defense of an armor item counts against its wear. With a higher factor, it wears slower.
    /// It applies to all character classes which are not part of <see cref="ArmorDefenseFactorsOfClasses"/>.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.DefensiveItemDurabilityConfiguration_ArmorDefenseFactor_Name))]
    [Range(0.01, 100_000)]
    public double ArmorDefenseFactor { get; set; } = 3;

    /// <summary>
    /// Gets or sets the character classes which use another factor than <see cref="ArmorDefenseFactor"/>.
    /// </summary>
    [MemberOfAggregate]
    [ScaffoldColumn(true)]
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.DefensiveItemDurabilityConfiguration_ArmorDefenseFactorsOfClasses_Name))]
    public ICollection<ClassFactor> ArmorDefenseFactorsOfClasses { get; set; } = new List<ClassFactor>
    {
        new() { CharacterClassNumber = 8, Factor = 2 },
        new() { CharacterClassNumber = 10, Factor = 2 },
        new() { CharacterClassNumber = 11, Factor = 2 },
        new() { CharacterClassNumber = 12, Factor = 7 },
        new() { CharacterClassNumber = 13, Factor = 7 },
        new() { CharacterClassNumber = 16, Factor = 6 },
        new() { CharacterClassNumber = 17, Factor = 6 },
    };

    /// <summary>
    /// Gets or sets the percentage of its remaining durability which a random item loses when the player is hit by the skill of a fenrir.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.DefensiveItemDurabilityConfiguration_FenrirDurabilityLossPercent_Name))]
    [Range(0, 100)]
    public double FenrirDurabilityLossPercent { get; set; } = 50;

    /// <summary>
    /// The factor of a character class.
    /// </summary>
    public class ClassFactor
    {
        /// <summary>
        /// Gets or sets the number of the character class.
        /// </summary>
        [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.DefensiveItemDurabilityConfiguration_ClassFactor_CharacterClassNumber_Name))]
        public byte CharacterClassNumber { get; set; }

        /// <summary>
        /// Gets or sets the factor by which the defense of an armor item counts against its wear.
        /// </summary>
        [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.DefensiveItemDurabilityConfiguration_ClassFactor_Factor_Name))]
        [Range(0.01, 100_000)]
        public double Factor { get; set; } = 1;
    }
}
