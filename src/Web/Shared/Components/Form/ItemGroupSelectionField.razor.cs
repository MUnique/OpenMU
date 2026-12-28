// <copyright file="ItemGroupSelectionField.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Shared.Components.Form;

using MUnique.OpenMU.DataModel.Configuration.Items;

/// <summary>
/// Selection field for a list of <see cref="ItemGroups"/>. Shows every selectable item group with its caption.
/// </summary>
public partial class ItemGroupSelectionField
{
    /// <summary>
    /// Gets the item groups which can be selected. The <see cref="ItemGroups.Weapon"/> marker is not a real item group.
    /// </summary>
    private IEnumerable<ItemGroups> GetSelectableGroups()
    {
        return Enum.GetValues<ItemGroups>()
            .Where(group => group != ItemGroups.Weapon)
            .OrderBy(group => (int)group);
    }

    private bool IsSelected(ItemGroups group)
    {
        return this.CurrentValue?.Contains(group) == true;
    }

    private void OnToggled(ItemGroups group, bool isSelected)
    {
        var selection = this.CurrentValue?.ToList() ?? new List<ItemGroups>();
        if (isSelected && !selection.Contains(group))
        {
            selection.Add(group);
        }
        else if (!isSelected)
        {
            selection.Remove(group);
        }
        else
        {
            // Already selected, nothing to do.
        }

        selection.Sort((left, right) => ((int)left).CompareTo((int)right));
        this.CurrentValue = selection;
    }

    private string GetCheckboxId(ItemGroups group)
    {
        return $"{this.FieldIdentifier.FieldName}_{(int)group}";
    }
}
