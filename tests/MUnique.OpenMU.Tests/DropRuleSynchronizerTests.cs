// <copyright file="DropRuleSynchronizerTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// Tests that the saved drop rules are applied to the configuration of a running game.
/// </summary>
[TestFixture]
public class DropRuleSynchronizerTests
{
    private static readonly Guid ItemId = Guid.NewGuid();
    private static readonly Guid MonsterId = Guid.NewGuid();
    private static readonly Guid MapId = Guid.NewGuid();
    private static readonly Guid ChangedGroupId = Guid.NewGuid();
    private static readonly Guid RemovedGroupId = Guid.NewGuid();
    private static readonly Guid AddedGroupId = Guid.NewGuid();

    /// <summary>
    /// Changed, removed and added groups are applied, and they refer to the objects of the running configuration.
    /// </summary>
    [Test]
    public void AppliesTheSavedDropRules()
    {
        var running = CreateConfiguration(0.1, RemovedGroupId);
        var saved = CreateConfiguration(0.5, AddedGroupId);
        saved.Items.Single().DropLevel = 50;
        saved.Monsters.Single().NumberOfMaximumItemDrops = 3;
        var changedGroup = running.DropItemGroups.First();

        DropRuleSynchronizer.Synchronize(running, saved);

        var monster = running.Monsters.Single();
        Assert.Multiple(() =>
        {
            Assert.That(changedGroup.Chance, Is.EqualTo(0.5));
            Assert.That(running.DropItemGroups.Select(GetId), Is.EquivalentTo(new[] { ChangedGroupId, AddedGroupId }));
            Assert.That(monster.DropItemGroups.Select(GetId), Is.EquivalentTo(new[] { ChangedGroupId, AddedGroupId }));
            Assert.That(running.Maps.Single().DropItemGroups.Select(GetId), Is.EquivalentTo(new[] { ChangedGroupId, AddedGroupId }));
            Assert.That(monster.DropItemGroups.First(), Is.SameAs(changedGroup));
            Assert.That(monster.DropItemGroups.Last(), Is.SameAs(running.DropItemGroups.Last()));
            Assert.That(running.DropItemGroups.Last().PossibleItems.Single(), Is.SameAs(running.Items.Single()));
            Assert.That(running.Items.Single().DropLevel, Is.EqualTo(50));
            Assert.That(monster.NumberOfMaximumItemDrops, Is.EqualTo(3));
        });
    }

    /// <summary>
    /// Other saved changes aren't applied, because they need a reload of the whole configuration.
    /// </summary>
    [Test]
    public void KeepsEverythingElse()
    {
        var running = CreateConfiguration(0.1, RemovedGroupId);
        var saved = CreateConfiguration(0.1, RemovedGroupId);
        saved.ExperienceRate = 99;
        saved.Monsters.Add(new BasicModel.MonsterDefinition { Id = Guid.NewGuid() });

        DropRuleSynchronizer.Synchronize(running, saved);

        Assert.That(running.ExperienceRate, Is.Not.EqualTo(99));
        Assert.That(running.Monsters, Has.Count.EqualTo(1));
    }

    private static Guid GetId(DropItemGroup group) => ((BasicModel.DropItemGroup)group).Id;

    private static GameConfiguration CreateConfiguration(double chance, Guid secondGroupId)
    {
        var configuration = new BasicModel.GameConfiguration();
        var item = new BasicModel.ItemDefinition { Id = ItemId, DropsFromMonsters = true, DropLevel = 10 };
        var monster = new BasicModel.MonsterDefinition { Id = MonsterId };
        var map = new BasicModel.GameMapDefinition { Id = MapId };
        configuration.Items.Add(item);
        configuration.Monsters.Add(monster);
        configuration.Maps.Add(map);
        foreach (var id in new[] { ChangedGroupId, secondGroupId })
        {
            var group = new BasicModel.DropItemGroup { Id = id, Chance = chance };
            group.PossibleItems.Add(item);
            configuration.DropItemGroups.Add(group);
            monster.DropItemGroups.Add(group);
            map.DropItemGroups.Add(group);
        }

        return configuration;
    }
}
