// <copyright file="PetDurabilityPlugInTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Moq;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameLogic.Views.World;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// Tests the <see cref="PetDurabilityPlugIn"/>.
/// </summary>
[TestFixture]
public class PetDurabilityPlugInTest
{
    /// <summary>
    /// A lethal hit which breaks the last flying pet must not warp the player to the safezone before
    /// the death is handled. The pet is still destroyed, but the flying-ability handling is skipped.
    /// </summary>
    [Test]
    public async Task LethalHitWhichBreaksLastFlyingPetDoesNotWarpBeforeDeathAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var attacker = await PlayerTestHelper.CreatePlayerAsync(player.GameContext).ConfigureAwait(false);
        var map = player.CurrentMap!;
        map.Definition.BattleZone = new BattleZoneDefinition();
        Mock.Get(map.Definition).Setup(m => m.MapRequirements).Returns(
        [
            new AttributeRequirement { Attribute = Stats.CanFly, MinimumValue = 1 },
        ]);
        map.Definition.ExitGates.Add(new ExitGate
        {
            Map = map.Definition,
            IsSpawnGate = true,
            X1 = 10,
            X2 = 10,
            Y1 = 10,
            Y2 = 10,
        });

        player.GameContext.Configuration.DamagePerOnePetDurability = 100;
        await player.Inventory!.AddItemAsync(InventoryConstants.PetSlot, CreateDinorant()).ConfigureAwait(false);
        player.Attributes![Stats.CurrentShield] = 0;
        player.Attributes[Stats.CurrentHealth] = 1;
        player.GameContext.PlugInManager.RegisterPlugInAtPlugInPoint<IAttackableGotHitPlugIn>(new PetDurabilityPlugIn());

        attacker.Attributes!.AddElement(new SimpleElement(1000, AggregateType.AddRaw), Stats.AttackRatePvp);
        attacker.Attributes.AddElement(new SimpleElement(1000, AggregateType.AddRaw), Stats.MinimumPhysBaseDmg);
        attacker.Attributes.AddElement(new SimpleElement(1000, AggregateType.AddRaw), Stats.MaximumPhysBaseDmg);
        Assert.That(player.Attributes[Stats.CanFly], Is.GreaterThanOrEqualTo(1), "The dinorant has to give the ability to fly.");

        var hit = await player.AttackByAsync(attacker, null, false).ConfigureAwait(false);

        Assert.Multiple(() =>
        {
            Assert.That(hit, Is.Not.Null);
            Assert.That(player.IsAlive, Is.False);
            Assert.That(player.PlayerState.CurrentState, Is.EqualTo(PlayerState.Dead));
            Assert.That(player.CurrentLifeState, Is.EqualTo(LifeState.Dead));
            Assert.That(player.CurrentMap, Is.SameAs(map), "The player must not warp to the safezone before the death is handled.");
            Assert.That(player.Attributes[Stats.CanFly], Is.LessThan(1), "The destroyed dinorant has to take the ability to fly.");
            Assert.That(player.Inventory.GetItem(InventoryConstants.PetSlot), Is.Null);
        });
        Mock.Get(player.ViewPlugIns.GetPlugIn<IMapChangePlugIn>()!).Verify(p => p.MapChangeAsync(), Times.Never);
    }

    private static Item CreateDinorant()
    {
        var slot = new BasicModel.ItemSlotType();
        slot.ItemSlots.Add(InventoryConstants.PetSlot);
        var definition = new BasicModel.ItemDefinition
        {
            Number = ItemConstants.Dinorant.Number ?? 0,
            Group = ItemConstants.Dinorant.Group,
            Durability = 255,
            ItemSlot = slot,
            Width = 1,
            Height = 1,
        };
        definition.BasePowerUpAttributes.Add(new BasicModel.ItemBasePowerUpDefinition
        {
            TargetAttribute = Stats.CanFly,
            BaseValue = 1,
            AggregateType = AggregateType.AddRaw,
        });

        return new BasicModel.Item
        {
            Definition = definition,
            Durability = 0.01,
        };
    }
}
