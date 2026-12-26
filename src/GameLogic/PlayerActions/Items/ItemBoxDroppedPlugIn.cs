// <copyright file="ItemBoxDroppedPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Items;

using System.Runtime.InteropServices;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameLogic.Views.Character;
using MUnique.OpenMU.Pathfinding;
using MUnique.OpenMU.PlugIns;
using static MUnique.OpenMU.GameLogic.PlugIns.IItemDropPlugIn;

/// <summary>
/// This plugin handles the drop of an item box, e.g. box of kundun.
/// </summary>
[PlugIn]
[Display(Name = nameof(MUnique.OpenMU.GameLogic.Properties.PlugInResources.ItemBoxDroppedPlugIn_Name), Description = nameof(MUnique.OpenMU.GameLogic.Properties.PlugInResources.ItemBoxDroppedPlugIn_Description), ResourceType = typeof(MUnique.OpenMU.GameLogic.Properties.PlugInResources))]
[Guid("3D15D55D-EEFE-4B5F-89B1-6934AB3F0BEE")]
public sealed class ItemBoxDroppedPlugIn : IItemDropPlugIn
{
    /// <inheritdoc />
    public async ValueTask HandleItemDropAsync(Player player, Item item, Point target, ItemDropArguments dropArgs)
    {
        // The drop rules may be reloaded in the meantime, so we continue with a copy.
        var itemDropGroups = DropRuleLock.Read(
            player.GameContext.Configuration,
            () => item.Definition!.DropItems.Count > 0
                ? item.Definition.DropItems.Where(di => di.SourceItemLevel == item.Level).ToList()
                : null);
        if (itemDropGroups is null)
        {
            return;
        }

        dropArgs.WasHandled = true;
        if (itemDropGroups.Any(g => g.RequiredCharacterLevel > player.Level))
        {
            dropArgs.Success = false;
            var requiredLevel = itemDropGroups.Max(g => g.RequiredCharacterLevel);
            await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.ItemBoxRequiresLevel), requiredLevel).ConfigureAwait(false);
            return;
        }

        dropArgs.Success = true;
        var (generatedItem, droppedMoneyAmount, dropEffect) = player.GameContext.DropGenerator.GenerateItemDrop(itemDropGroups);
        if (droppedMoneyAmount is not null)
        {
            var droppedMoney = new DroppedMoney(droppedMoneyAmount.Value, player.Position, player.CurrentMap!);
            await player.CurrentMap!.AddAsync(droppedMoney).ConfigureAwait(false);
        }

        if (generatedItem is not null)
        {
            var owners = player.Party?.PartyList.AsEnumerable() ?? player.GetAsEnumerable();
            var droppedItem = new DroppedItem(generatedItem, player.Position, player.CurrentMap!, player, owners);
            await player.CurrentMap!.AddAsync(droppedItem).ConfigureAwait(false);
        }

        if (dropEffect is not ItemDropEffect.Undefined)
        {
            await this.ShowDropEffectAsync(player, dropEffect).ConfigureAwait(false);
        }
    }

    private async ValueTask ShowDropEffectAsync(Player player, ItemDropEffect dropEffect)
    {
        if (dropEffect == ItemDropEffect.Swirl)
        {
            await player.InvokeViewPlugInAsync<IShowEffectPlugIn>(p => p.ShowEffectAsync(player, IShowEffectPlugIn.EffectType.Swirl)).ConfigureAwait(false);
        }
        else
        {
            await player.InvokeViewPlugInAsync<IShowItemDropEffectPlugIn>(p => p.ShowEffectAsync(dropEffect, player.Position)).ConfigureAwait(false);
        }
    }
}