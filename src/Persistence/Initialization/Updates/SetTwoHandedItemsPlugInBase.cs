// <copyright file="SetTwoHandedItemsPlugInBase.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.Persistence.Initialization.Items;
using MUnique.OpenMU.Persistence.Initialization.Properties;

/// <summary>
/// This update sets <see cref="ItemDefinition.IsTwoHanded"/>. Before, the server code detected two-handed items by their width.
/// </summary>
public abstract class SetTwoHandedItemsPlugInBase : UpdatePlugInBase
{
    /// <inheritdoc />
    public override string Name => PlugInResources.SetTwoHandedItemsPlugIn_Name;

    /// <inheritdoc />
    public override string Description => PlugInResources.SetTwoHandedItemsPlugIn_Description;

    /// <inheritdoc />
    public override bool IsMandatory => true;

    /// <inheritdoc />
    public override DateTime CreatedAt => new(2026, 12, 27, 0, 0, 0, DateTimeKind.Utc);

    /// <inheritdoc />
    protected override ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
    {
        // The width was checked for all items of the hands. Shields are as wide, but they never needed the other hand.
        foreach (var item in gameConfiguration.Items.Where(i => i.Width > 1 && i.Group != (byte)ItemGroups.Shields && IsHandItem(i)))
        {
            item.IsTwoHanded = true;
        }

        return ValueTask.CompletedTask;
    }

    private static bool IsHandItem(ItemDefinition item)
    {
        return item.ItemSlot is { } slotType
            && (slotType.ItemSlots.Contains(InventoryConstants.LeftHandSlot) || slotType.ItemSlots.Contains(InventoryConstants.RightHandSlot));
    }
}
