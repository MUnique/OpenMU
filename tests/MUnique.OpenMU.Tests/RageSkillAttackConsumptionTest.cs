// <copyright file="RageSkillAttackConsumptionTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.PlayerActions.Skills;
using MUnique.OpenMU.GameLogic.Views.World;
using MUnique.OpenMU.Pathfinding;
using AttributeRequirement = MUnique.OpenMU.Persistence.BasicModel.AttributeRequirement;
using MonsterAttribute = MUnique.OpenMU.Persistence.BasicModel.MonsterAttribute;
using MonsterDefinition = MUnique.OpenMU.Persistence.BasicModel.MonsterDefinition;
using Skill = MUnique.OpenMU.Persistence.BasicModel.Skill;

/// <summary>
/// Tests that the rage fighter area skills (Dark Side) consume their configured costs, like the other skills.
/// </summary>
[TestFixture]
internal class RageSkillAttackConsumptionTest
{
    private const ushort DarkSideNumber = 263;

    private const float ManaCost = 70;

    /// <summary>
    /// Tests that a Dark Side which hits consumes its mana.
    /// </summary>
    [Test]
    public async ValueTask AttackConsumesManaAsync()
    {
        var (player, monster) = await CreatePlayerAndMonsterAsync(currentMana: 100).ConfigureAwait(false);

        await new RageSkillAttackAction().AttackAsync(player, monster.Id, DarkSideNumber).ConfigureAwait(false);

        Assert.That(player.Attributes![Stats.CurrentMana], Is.EqualTo(100 - ManaCost));
        Mock.Get(player.ViewPlugIns.GetPlugIn<IShowRageAttackPlugIn>()!)
            .Verify(v => v.ShowAttackAsync(It.IsAny<IAttacker>(), It.IsAny<IAttackable>(), It.IsAny<ushort>()), Times.Never);
    }

    /// <summary>
    /// Tests that a Dark Side without enough mana doesn't attack and takes no mana.
    /// </summary>
    [Test]
    public async ValueTask AttackWithoutEnoughManaIsRefusedAsync()
    {
        var (player, monster) = await CreatePlayerAndMonsterAsync(currentMana: ManaCost - 1).ConfigureAwait(false);

        await new RageSkillAttackAction().AttackAsync(player, monster.Id, DarkSideNumber).ConfigureAwait(false);
        await Task.Delay(500).ConfigureAwait(false);

        Assert.That(player.Attributes![Stats.CurrentMana], Is.EqualTo(ManaCost - 1));
        Assert.That(monster.Attributes[Stats.CurrentHealth], Is.EqualTo(100));
    }

    private static async ValueTask<(Player Player, Monster Monster)> CreatePlayerAndMonsterAsync(float currentMana)
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        player.Position = new Point(10, 10);
        player.Attributes![Stats.CurrentMana] = currentMana;
        var skill = new Skill { Number = (short)DarkSideNumber, Range = 5 };
        skill.ConsumeRequirements.Add(new AttributeRequirement { Attribute = Stats.CurrentMana, MinimumValue = (int)ManaCost });
        await player.SkillList!.AddLearnedSkillAsync(skill).ConfigureAwait(false);

        var monster = CreateMonster(player, new Point(12, 10));
        await player.CurrentMap!.AddAsync(monster).ConfigureAwait(false);
        return (player, monster);
    }

    private static Monster CreateMonster(Player player, Point position)
    {
        var def = new MonsterDefinition { ObjectKind = NpcObjectKind.Monster };
        def.Attributes.Add(new MonsterAttribute { AttributeDefinition = Stats.MaximumHealth, Value = 100 });
        var map = player.CurrentMap!;
        var spawnArea = new MonsterSpawnArea
        {
            MonsterDefinition = def,
            GameMap = map.Definition,
            X1 = position.X,
            Y1 = position.Y,
            X2 = position.X,
            Y2 = position.Y,
            Quantity = 1,
        };
        var monster = new Monster(
            spawnArea,
            def,
            map,
            NullDropGenerator.Instance,
            new Mock<INpcIntelligence>().Object,
            player.GameContext.PlugInManager,
            player.GameContext.PathFinderPool);
        monster.Initialize();
        monster.Attributes[Stats.CurrentHealth] = 100;
        return monster;
    }
}
