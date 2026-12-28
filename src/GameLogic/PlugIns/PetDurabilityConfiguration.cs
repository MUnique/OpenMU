// <copyright file="PetDurabilityConfiguration.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns;

using MUnique.OpenMU.DataModel.Composition;

/// <summary>
/// Configuration for the <see cref="PetDurabilityPlugIn"/>.
/// </summary>
/// <remarks>The default values come from the original implementation.</remarks>
public class PetDurabilityConfiguration
{
    /// <summary>
    /// Gets or sets how the pets wear. A pet which is not part of it uses the default values of <see cref="PetWear"/>.
    /// </summary>
    [MemberOfAggregate]
    [ScaffoldColumn(true)]
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.PetDurabilityConfiguration_Pets_Name))]
    public ICollection<PetWear> Pets { get; set; } = new List<PetWear>
    {
        new() { ItemGroup = 13, ItemNumber = 0, DamageFactor = 3 }, // Guardian Angel
        new() { ItemGroup = 13, ItemNumber = 1, DamageFactor = 2 }, // Imp
        new() { ItemGroup = 13, ItemNumber = 3, DamageFactor = 10 }, // Horn of Dinorant
        new() { ItemGroup = 13, ItemNumber = 4, DamageFactor = 2, BaseWear = 1, Divisor = 1500, ArcherDivisor = 1500 }, // Dark Horse
        new() { ItemGroup = 13, ItemNumber = 37, DamageFactor = 2, BaseWear = 1, Divisor = 200, ArcherDivisor = 160 }, // Horn of Fenrir
        new() { ItemGroup = 13, ItemNumber = 64, DamageFactor = 1.5, IgnoresDurationIncrease = true }, // Demon
        new() { ItemGroup = 13, ItemNumber = 65, IgnoresDurationIncrease = true }, // Spirit of Guardian
        new() { ItemGroup = 13, ItemNumber = 67, DamageFactor = 3, IgnoresDurationIncrease = true }, // Pet Rudolf
        new() { ItemGroup = 13, ItemNumber = 80, IgnoresDurationIncrease = true }, // Pet Panda
        new() { ItemGroup = 13, ItemNumber = 106, IgnoresDurationIncrease = true }, // Pet Unicorn
        new() { ItemGroup = 13, ItemNumber = 123, IgnoresDurationIncrease = true }, // Pet Skeleton
    };

    /// <summary>
    /// Defines how a pet wears.
    /// </summary>
    public class PetWear
    {
        /// <summary>
        /// Gets or sets the group of the item.
        /// </summary>
        [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.PetDurabilityConfiguration_PetWear_ItemGroup_Name))]
        public byte ItemGroup { get; set; } = 13;

        /// <summary>
        /// Gets or sets the number of the item.
        /// </summary>
        [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.PetDurabilityConfiguration_PetWear_ItemNumber_Name))]
        public short ItemNumber { get; set; }

        /// <summary>
        /// Gets or sets the factor by which the damage of a hit counts for the wear. With a higher factor, the pet wears faster.
        /// </summary>
        [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.PetDurabilityConfiguration_PetWear_DamageFactor_Name))]
        [Range(0, 100_000)]
        public double DamageFactor { get; set; } = 1;

        /// <summary>
        /// Gets or sets the wear of each hit which doesn't depend on its damage. It's divided by the divisor, too.
        /// </summary>
        [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.PetDurabilityConfiguration_PetWear_BaseWear_Name))]
        [Range(0, 100_000)]
        public double BaseWear { get; set; }

        /// <summary>
        /// Gets or sets the divisor of the whole wear. With a higher divisor, the pet wears slower.
        /// </summary>
        [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.PetDurabilityConfiguration_PetWear_Divisor_Name))]
        [Range(0.01, 100_000)]
        public double Divisor { get; set; } = 1;

        /// <summary>
        /// Gets or sets the divisor which is used instead of <see cref="Divisor"/>, if the owner is an archer.
        /// </summary>
        [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.PetDurabilityConfiguration_PetWear_ArcherDivisor_Name))]
        [Range(0.01, 100_000)]
        public double ArcherDivisor { get; set; } = 1;

        /// <summary>
        /// Gets or sets a value indicating whether the pet ignores <see cref="Attributes.Stats.PetDurationIncrease"/>, like the pets of the cash shop.
        /// </summary>
        [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.PetDurabilityConfiguration_PetWear_IgnoresDurationIncrease_Name))]
        public bool IgnoresDurationIncrease { get; set; }
    }
}
