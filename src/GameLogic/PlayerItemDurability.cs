// <copyright file="PlayerItemDurability.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.Pet;
using MUnique.OpenMU.GameLogic.Views.Inventory;

/// <summary>
/// Decreases the durability of the items of a <see cref="Player"/> and handles the consequences.
/// </summary>
internal sealed class PlayerItemDurability
{
    private const float RavenHitsFactor = 800f / 564;
    private const double RavenDamageDecrementFactor = 0.02;
    private const double PetExperienceLossFactor = 0.9;

    private readonly Player _player;

    /// <summary>
    /// Initializes a new instance of the <see cref="PlayerItemDurability"/> class.
    /// </summary>
    /// <param name="player">The player.</param>
    public PlayerItemDurability(Player player)
    {
        this._player = player;
    }

    /// <summary>
    /// Decreases the dark raven durability after it has attacked.
    /// </summary>
    /// <remarks>
    /// A raven's durability only decreases after it attacks, or if it's the target of a fenrir skill effect.
    /// In other words, it's more like a weapon than a pet.
    /// </remarks>
    /// <param name="damage">The damage dealt.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public async ValueTask DecreaseRavenDurabilityAfterHitAsync(float damage)
    {
        var item = this._player.Inventory?.GetItem(InventoryConstants.RightHandSlot);
        if (item is null || !item.IsTrainablePet() || item.Durability == 0 || this._player.Attributes is not { } attributes)
        {
            return;
        }

        double hitsPerOneItemDurability = this._player.GameContext.Configuration.HitsPerOneItemDurability;

        // A raven survives more hits than a regular item: the original implementation used 800 hits per
        // point of durability while the configuration default is 564, so the same relative factor keeps
        // the configuration meaningful.
        hitsPerOneItemDurability *= RavenHitsFactor;

        // The original implementation decreases a flat 2% per hit, regardless of the configured damage
        // per durability, and scales it with the trainable pet duration increase instead.
        var decrement = damage * RavenDamageDecrementFactor / (hitsPerOneItemDurability + attributes[Stats.TrainablePetDurationIncrease]);
        await this.DecreaseItemDurabilityAsync(item, decrement).ConfigureAwait(false);

        if (item.Durability == 0.0)
        {
            ReducePetExperienceAfterDurabilityLoss(item);
            await this._player.ResetPetBehaviorAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Decreases an item's durability and raises the <see cref="InventoryStorage.EquippedItemsChanged"/> event, if justified.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <param name="decrement">The decrement.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public async ValueTask DecreaseItemDurabilityAsync(Item item, double decrement)
    {
        if (this._player.Attributes?[Stats.ItemDurabilityProtection] > 0
            && item.ItemSlot != InventoryConstants.PetSlot
            && !item.IsTrainablePet())
        {
            // E.g. the Talisman of Item Protection keeps the durability of all equipped items, except pets.
            return;
        }

        var previousFactor = item.GetCurrentDurabilityFactor();
        if (item.DecreaseDurability(decrement))
        {
            await this._player.InvokeViewPlugInAsync<IItemDurabilityChangedPlugIn>(p => p.ItemDurabilityChangedAsync(item, false)).ConfigureAwait(false);
        }

        if (previousFactor != item.GetCurrentDurabilityFactor())
        {
            await this._player.Inventory!.AsInventoryStorage!.RaiseEquippedItemsChangedAsync(item, true, true).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Lowers the experience of a pet which ran out of durability, but not below the experience of its current level.
    /// </summary>
    /// <param name="pet">The pet.</param>
    internal static void ReducePetExperienceAfterDurabilityLoss(Item pet)
    {
        if (pet.Definition is not { } definition)
        {
            return;
        }

        // A pet which ran out of durability loses a tenth of its experience, but never drops below
        // the experience of its current level.
        var minimumExperience = definition.GetExperienceOfPetLevel(pet.Level, definition.MaximumItemLevel);
        pet.PetExperience = (int)Math.Max((int)(pet.PetExperience * PetExperienceLossFactor), minimumExperience);
    }
}
