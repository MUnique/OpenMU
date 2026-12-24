// <copyright file="InitialItem.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns.InitialItems;

using MUnique.OpenMU.DataModel.Configuration.Items;

/// <summary>
/// An item which a newly created character gets.
/// </summary>
public class InitialItem
{
    /// <summary>
    /// Gets or sets the character class which gets the item.
    /// When it's <c>null</c>, every created character gets it.
    /// </summary>
    [Display(Name = nameof(PlugInResources.InitialItem_CharacterClass_Name), Description = nameof(PlugInResources.InitialItem_CharacterClass_Description), ResourceType = typeof(PlugInResources))]
    public CharacterClass? CharacterClass { get; set; }

    /// <summary>
    /// Gets or sets the definition of the item.
    /// </summary>
    [Display(Name = nameof(PlugInResources.InitialItem_Item_Name), ResourceType = typeof(PlugInResources))]
    public ItemDefinition? Item { get; set; }

    /// <summary>
    /// Gets or sets the slot of the item.
    /// When it's <c>null</c>, the item is put into the first free place of the inventory.
    /// </summary>
    /// <remarks>
    /// The slots 0 to 11 are the equipment slots, e.g. 0 is the left hand, 1 the right hand.
    /// </remarks>
    [Display(Name = nameof(PlugInResources.InitialItem_ItemSlot_Name), Description = nameof(PlugInResources.InitialItem_ItemSlot_Description), ResourceType = typeof(PlugInResources))]
    public byte? ItemSlot { get; set; }

    /// <summary>
    /// Gets or sets the level of the item.
    /// </summary>
    [Display(Name = nameof(PlugInResources.InitialItem_Level_Name), ResourceType = typeof(PlugInResources))]
    public byte Level { get; set; }

    /// <summary>
    /// Gets or sets the durability of the item, which is the quantity for stackable items like potions or arrows.
    /// When it's 0, the default of the item definition is used.
    /// </summary>
    [Display(Name = nameof(PlugInResources.InitialItem_Durability_Name), Description = nameof(PlugInResources.InitialItem_Durability_Description), ResourceType = typeof(PlugInResources))]
    public byte Durability { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the item has its skill.
    /// </summary>
    [Display(Name = nameof(PlugInResources.InitialItem_Skill_Name), ResourceType = typeof(PlugInResources))]
    public bool Skill { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the item has luck.
    /// </summary>
    [Display(Name = nameof(PlugInResources.InitialItem_Luck_Name), ResourceType = typeof(PlugInResources))]
    public bool Luck { get; set; }

    /// <summary>
    /// Gets or sets the level of the item option (0 to 4).
    /// </summary>
    [Display(Name = nameof(PlugInResources.InitialItem_OptionLevel_Name), ResourceType = typeof(PlugInResources))]
    public byte OptionLevel { get; set; }

    /// <summary>
    /// Gets or sets the excellent options as bit mask, where bit 0 is the first excellent option.
    /// </summary>
    [Display(Name = nameof(PlugInResources.InitialItem_ExcellentOptions_Name), Description = nameof(PlugInResources.InitialItem_ExcellentOptions_Description), ResourceType = typeof(PlugInResources))]
    public byte ExcellentOptions { get; set; }

    /// <summary>
    /// Gets or sets the duration for which the item is usable, starting when the character is created.
    /// </summary>
    /// <remarks>
    /// <see cref="TimeSpan.Zero"/> means, that the item isn't limited. A time-limited item can't be traded, stored
    /// in the vault or sold in a personal store, and it stays in the inventory without effect when it expired.
    /// Like in the cash shop, only an item which is equipped, isn't consumed, and can be dropped or sold once it
    /// expired can be time-limited; the duration of another item is ignored.
    /// </remarks>
    [Display(Name = nameof(PlugInResources.InitialItem_Duration_Name), Description = nameof(PlugInResources.InitialItem_Duration_Description), ResourceType = typeof(PlugInResources))]
    public TimeSpan Duration { get; set; }

    /// <summary>
    /// Creates a copy of this item, e.g. to edit it without changing the original until the changes are accepted.
    /// </summary>
    /// <returns>The copy, which references the same character class and item definition.</returns>
    public InitialItem Clone()
    {
        return (InitialItem)this.MemberwiseClone();
    }

    /// <inheritdoc />
    public override string ToString()
    {
        var target = this.CharacterClass?.ToString() ?? "*";
        return $"{target}: {this.Item?.ToString() ?? "?"} +{this.Level}";
    }
}
