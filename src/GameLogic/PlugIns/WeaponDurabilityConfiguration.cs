// <copyright file="WeaponDurabilityConfiguration.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns;

/// <summary>
/// Configuration for the <see cref="WeaponDurabilityPlugIn"/>.
/// </summary>
/// <remarks>The default values come from the original implementation.</remarks>
public class WeaponDurabilityConfiguration
{
    /// <summary>
    /// Gets or sets the factor by which the defense of the target counts for the wear of a physical weapon. With a higher factor, it wears faster.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.WeaponDurabilityConfiguration_PhysicalWeaponDefenseFactor_Name))]
    [Range(0, 100_000)]
    public double PhysicalWeaponDefenseFactor { get; set; } = 2;

    /// <summary>
    /// Gets or sets the factor by which the damage of a physical weapon counts against its wear. With a higher factor, it wears slower.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.WeaponDurabilityConfiguration_PhysicalWeaponDamageFactor_Name))]
    [Range(0.01, 100_000)]
    public double PhysicalWeaponDamageFactor { get; set; } = 1.5;

    /// <summary>
    /// Gets or sets the factor by which bows and crossbows survive more hits per point of durability than other physical weapons.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.WeaponDurabilityConfiguration_RangedWeaponHitsFactor_Name))]
    [Range(0.01, 100_000)]
    public double RangedWeaponHitsFactor { get; set; } = 780.0 / 564;

    /// <summary>
    /// Gets or sets the factor by which the defense of the target counts for the wear of a staff or a book. With a higher factor, it wears faster.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.WeaponDurabilityConfiguration_MagicWeaponDefenseFactor_Name))]
    [Range(0, 100_000)]
    public double MagicWeaponDefenseFactor { get; set; } = 1;

    /// <summary>
    /// Gets or sets the factor by which the rise value of a staff or a book counts against its wear. With a higher factor, it wears slower.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.WeaponDurabilityConfiguration_MagicWeaponDamageFactor_Name))]
    [Range(0.01, 100_000)]
    public double MagicWeaponDamageFactor { get; set; } = 1.33;

    /// <summary>
    /// Gets or sets the factor by which staffs and books survive more hits per point of durability than physical weapons.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.WeaponDurabilityConfiguration_MagicWeaponHitsFactor_Name))]
    [Range(0.01, 100_000)]
    public double MagicWeaponHitsFactor { get; set; } = 1056.0 / 564;
}
