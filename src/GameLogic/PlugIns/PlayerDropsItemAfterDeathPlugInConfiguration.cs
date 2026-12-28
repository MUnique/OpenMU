// <copyright file="PlayerDropsItemAfterDeathPlugInConfiguration.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns;

using System.ComponentModel.DataAnnotations;
using System.Globalization;
using MUnique.OpenMU.DataModel.Composition;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;

/// <summary>
/// Configuration for the <see cref="PlayerDropsItemAfterDeathPlugIn"/>.
/// </summary>
public class PlayerDropsItemAfterDeathPlugInConfiguration : IValidatableObject
{
    private ICollection<DropChance> _dropChances = [];

    private ICollection<ItemDefinition> _excludedItems = [];

    private IList<ItemGroups> _excludedItemGroups = [ItemGroups.Orbs, ItemGroups.Misc1, ItemGroups.Misc2, ItemGroups.Scrolls];

    /// <summary>
    /// Gets or sets the drop chances per hero state.
    /// </summary>
    [Display(Order = 2, ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.PlayerDropsItemAfterDeathPlugInConfiguration_DropChances_Name), GroupName = nameof(PlugInResources.PlayerDropsItemAfterDeathPlugInConfiguration_General_GroupName))]
    [MemberOfAggregate]
    [ScaffoldColumn(true)]
    public ICollection<DropChance> DropChances
    {
        get => this._dropChances;
        set => this._dropChances = value ?? [];
    }

    /// <summary>
    /// Gets or sets the items which are excluded from the drop.
    /// </summary>
    [Display(Order = 8, ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.PlayerDropsItemAfterDeathPlugInConfiguration_ExcludedItems_Name))]
    public ICollection<ItemDefinition> ExcludedItems
    {
        get => this._excludedItems;
        set => this._excludedItems = value ?? [];
    }

    /// <summary>
    /// Gets or sets the maximum item level which can be dropped.
    /// </summary>
    [Display(Order = 1, ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.PlayerDropsItemAfterDeathPlugInConfiguration_MaximumItemLevel_Name), Description = nameof(PlugInResources.PlayerDropsItemAfterDeathPlugInConfiguration_MaximumItemLevel_Description), GroupName = nameof(PlugInResources.PlayerDropsItemAfterDeathPlugInConfiguration_General_GroupName))]
    public byte MaximumItemLevel { get; set; } = 6;

    /// <summary>
    /// Gets or sets the item groups which are excluded from the drop.
    /// The default groups contain orbs, wings, capes, pets, jewelry, potions, jewels, scrolls and other miscellaneous items.
    /// </summary>
    [Display(Order = 3, ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.PlayerDropsItemAfterDeathPlugInConfiguration_ExcludedItemGroups_Name), Description = nameof(PlugInResources.PlayerDropsItemAfterDeathPlugInConfiguration_ExcludedItemGroups_Description), GroupName = nameof(PlugInResources.PlayerDropsItemAfterDeathPlugInConfiguration_ItemFilters_GroupName))]
    public IList<ItemGroups> ExcludedItemGroups
    {
        get => this._excludedItemGroups;
        set => this._excludedItemGroups = value ?? [];
    }

    /// <summary>
    /// Gets or sets a value indicating whether excellent items can be dropped.
    /// </summary>
    [Display(Order = 4, ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.PlayerDropsItemAfterDeathPlugInConfiguration_AllowExcellentItems_Name), Description = nameof(PlugInResources.PlayerDropsItemAfterDeathPlugInConfiguration_AllowExcellentItems_Description), GroupName = nameof(PlugInResources.PlayerDropsItemAfterDeathPlugInConfiguration_ItemFilters_GroupName))]
    public bool AllowExcellentItems { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether ancient items can be dropped.
    /// </summary>
    [Display(Order = 5, ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.PlayerDropsItemAfterDeathPlugInConfiguration_AllowAncientItems_Name), Description = nameof(PlugInResources.PlayerDropsItemAfterDeathPlugInConfiguration_AllowAncientItems_Description), GroupName = nameof(PlugInResources.PlayerDropsItemAfterDeathPlugInConfiguration_ItemFilters_GroupName))]
    public bool AllowAncientItems { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether items with a harmony option can be dropped.
    /// </summary>
    [Display(Order = 6, ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.PlayerDropsItemAfterDeathPlugInConfiguration_AllowHarmonyOptionItems_Name), Description = nameof(PlugInResources.PlayerDropsItemAfterDeathPlugInConfiguration_AllowHarmonyOptionItems_Description), GroupName = nameof(PlugInResources.PlayerDropsItemAfterDeathPlugInConfiguration_ItemFilters_GroupName))]
    public bool AllowHarmonyOptionItems { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether time-limited items can be dropped.
    /// </summary>
    [Display(Order = 7, ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.PlayerDropsItemAfterDeathPlugInConfiguration_AllowTimeLimitedItems_Name), Description = nameof(PlugInResources.PlayerDropsItemAfterDeathPlugInConfiguration_AllowTimeLimitedItems_Description), GroupName = nameof(PlugInResources.PlayerDropsItemAfterDeathPlugInConfiguration_ItemFilters_GroupName))]
    public bool AllowTimeLimitedItems { get; set; }

    /// <summary>
    /// Creates the default configuration.
    /// </summary>
    /// <returns>The default configuration.</returns>
    public static PlayerDropsItemAfterDeathPlugInConfiguration CreateDefault()
    {
        return new()
        {
            DropChances =
            [
                new(HeroState.New, 0),
                new(HeroState.Hero, 0),
                new(HeroState.LightHero, 0),
                new(HeroState.Normal, 6.25),
                new(HeroState.PlayerKillWarning, 12.5),
                new(HeroState.PlayerKiller1stStage, 25),
                new(HeroState.PlayerKiller2ndStage, 50),
            ],
        };
    }

    /// <inheritdoc/>
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var states = new HashSet<HeroState>();
        foreach (var chance in this.DropChances)
        {
            if (chance is null)
            {
                yield return new ValidationResult(
                    PlugInResources.PlayerDropsItemAfterDeathPlugInConfiguration_DropChances_NullEntry,
                    [nameof(this.DropChances)]);
                continue;
            }

            if (!states.Add(chance.State))
            {
                yield return new ValidationResult(
                    string.Format(
                        CultureInfo.CurrentCulture,
                        PlugInResources.PlayerDropsItemAfterDeathPlugInConfiguration_DuplicateState,
                        chance.State),
                    [nameof(this.DropChances)]);
            }

            var results = new List<ValidationResult>();
            if (!Validator.TryValidateObject(chance, new ValidationContext(chance), results, validateAllProperties: true))
            {
                foreach (var result in results)
                {
                    yield return result;
                }
            }
        }
    }

    /// <summary>
    /// Defines the drop chance for a hero state.
    /// </summary>
    public class DropChance
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="DropChance"/> class.
        /// </summary>
        public DropChance()
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="DropChance"/> class.
        /// </summary>
        /// <param name="state">The state.</param>
        /// <param name="chancePercentage">The drop chance in percent.</param>
        public DropChance(HeroState state, double chancePercentage)
        {
            this.State = state;
            this.ChancePercentage = chancePercentage;
        }

        /// <summary>
        /// Gets or sets the state.
        /// </summary>
        [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.PlayerDropsItemAfterDeathPlugInConfiguration_State_Name))]
        public HeroState State { get; set; }

        /// <summary>
        /// Gets or sets the drop chance in percent.
        /// </summary>
        [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.PlayerDropsItemAfterDeathPlugInConfiguration_ChancePercentage_Name))]
        [Range(0.0, 100.0)]
        public double ChancePercentage { get; set; }
    }
}
