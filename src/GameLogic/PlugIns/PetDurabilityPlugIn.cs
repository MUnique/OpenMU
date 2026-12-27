// <copyright file="PetDurabilityPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns;

using System.Runtime.InteropServices;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.Pet;
using MUnique.OpenMU.GameLogic.PlayerActions.Items;
using MUnique.OpenMU.GameLogic.Views.Inventory;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Decreases the durability of the pet of a player who got hit.
/// </summary>
/// <remarks>
/// A pet which runs out of durability is destroyed, except the dark horse, which loses a part of its
/// experience. A flying pet which can't fly anymore may move a spare dinorant back into the pet slot,
/// or the player is moved to the safezone.
/// </remarks>
[PlugIn]
[Display(Name = nameof(PlugInResources.PetDurabilityPlugIn_Name), Description = nameof(PlugInResources.PetDurabilityPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("148E1DA1-2E4B-497B-9BEE-75D66377071D")]
public class PetDurabilityPlugIn : IAttackableGotHitPlugIn, ISupportCustomConfiguration<PetDurabilityConfiguration>, ISupportDefaultCustomConfiguration
{
    private readonly MoveItemAction _moveAction = new();

    /// <inheritdoc />
    public PetDurabilityConfiguration? Configuration { get; set; }

    /// <inheritdoc />
    public object CreateDefaultConfig() => new PetDurabilityConfiguration();

    /// <inheritdoc />
    public async ValueTask AttackableGotHitAsync(IAttackable attackable, IAttacker attacker, HitInfo hitInfo)
    {
        if (attackable is not Player player
            || player.Inventory?.GetItem(InventoryConstants.PetSlot) is not { Durability: > 0.0 } pet
            || !ItemWear.IsWearRelevant(hitInfo))
        {
            return;
        }

        await this.DecreasePetDurabilityAsync(player, pet, hitInfo.PetDamage).ConfigureAwait(false);
    }

    private static bool CanLoseFlyingAbility(ItemIdentifier identifier, Player player, ItemAwareAttributeSystem attributes)
    {
        return (identifier == ItemConstants.Dinorant || identifier == ItemConstants.DarkHorse || identifier == ItemConstants.Fenrir)
            && (player.CurrentMap?.Definition.MapRequirements.Any(req => req.Attribute == Stats.CanFly) ?? false)
            && attributes[Stats.CanFly] < 1;
    }

    /// <summary>
    /// Decreases the durability of the pet and applies its consequences when it ran out of durability.
    /// </summary>
    /// <param name="player">The player who owns the pet.</param>
    /// <param name="pet">The pet.</param>
    /// <param name="damage">The pet damage of the hit.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    private async ValueTask DecreasePetDurabilityAsync(Player player, Item pet, float damage)
    {
        if (pet.Durability == 0 || pet.Definition is not { } definition || player.Attributes is not { } attributes)
        {
            return;
        }

        var identifier = new ItemIdentifier(definition.Number, definition.Group);
        var configuration = this.Configuration ??= new PetDurabilityConfiguration();
        var decrement = ItemWear.DeterminePetWearDecrement(
            pet,
            attributes,
            damage,
            player.GameContext.Configuration.DamagePerOnePetDurability,
            configuration);
        await player.DecreaseItemDurabilityAsync(pet, decrement).ConfigureAwait(false);

        if (pet.Durability == 0.0)
        {
            await this.HandleBrokenPetAsync(player, pet, identifier, attributes).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Applies the consequences of a pet which ran out of durability.
    /// </summary>
    /// <param name="player">The player who owns the pet.</param>
    /// <param name="pet">The pet.</param>
    /// <param name="identifier">The identifier of the pet.</param>
    /// <param name="attributes">The attributes of the player.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    private async ValueTask HandleBrokenPetAsync(
        Player player,
        Item pet,
        ItemIdentifier identifier,
        ItemAwareAttributeSystem attributes)
    {
        if (identifier == ItemConstants.DarkHorse)
        {
            PlayerItemDurability.ReducePetExperienceAfterDurabilityLoss(pet);
        }
        else
        {
            await player.DestroyInventoryItemAsync(pet).ConfigureAwait(false);
        }

        // The death is announced after the hit plugins, so a lethal hit has already claimed the life.
        // A dead player must not start a map change before the death is handled.
        if (CanLoseFlyingAbility(identifier, player, attributes) && !player.Vitals.IsDeathOwned)
        {
            await this.HandleLostFlyingAbilityAsync(player).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Moves a spare dinorant into the pet slot, or moves the player to the safezone when there is none.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    private async ValueTask HandleLostFlyingAbilityAsync(Player player)
    {
        if (await this.TryReplaceFlyingPetAsync(player).ConfigureAwait(false))
        {
            await player.InvokeViewPlugInAsync<IUpdateInventoryListPlugIn>(p => p.UpdateInventoryListAsync()).ConfigureAwait(false);
            await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.EquipmentHasChangedMessage)).ConfigureAwait(false);
            return;
        }

        await player.StopWalkingAsync().ConfigureAwait(false);
        await player.WarpToSafezoneAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Moves a spare dinorant from the inventory into the empty pet slot.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <returns><c>true</c>, if a dinorant is now in the pet slot; otherwise, <c>false</c>.</returns>
    private async ValueTask<bool> TryReplaceFlyingPetAsync(Player player)
    {
        if (player.Inventory?.GetItem(InventoryConstants.PetSlot) is not null
            || player.GameContext.Configuration.Items.FirstOrDefault(i =>
                i.Group == ItemConstants.Dinorant.Group && i.Number == ItemConstants.Dinorant.Number) is not { } dinorantDefinition
            || player.Inventory?.FindItemsByDefinition(dinorantDefinition).FirstOrDefault() is not { } dinorantItem)
        {
            return false;
        }

        await this._moveAction.MoveItemAsync(
            player,
            dinorantItem.ItemSlot,
            Storages.Inventory,
            InventoryConstants.PetSlot,
            Storages.Inventory).ConfigureAwait(false);

        return player.Inventory?.GetItem(InventoryConstants.PetSlot) == dinorantItem;
    }
}
