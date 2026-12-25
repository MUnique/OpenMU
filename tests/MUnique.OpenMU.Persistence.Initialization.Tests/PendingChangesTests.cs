// <copyright file="PendingChangesTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.EntityFrameworkCore;
using MUnique.OpenMU.Persistence.EntityFramework;
using MUnique.OpenMU.Persistence.EntityFramework.Model;

/// <summary>
/// Tests how the unsaved changes of the configuration are read and discarded. It works without a database,
/// because only the change tracker is used.
/// </summary>
[TestFixture]
internal class PendingChangesTests
{
    private EntityDataContext _context = null!;
    private GameConfiguration _configuration = null!;
    private MonsterDefinition _monster = null!;
    private MonsterAttribute _attribute = null!;

    /// <summary>
    /// Creates a context with an unchanged configuration.
    /// </summary>
    [SetUp]
    public void SetUp()
    {
        this._context = new EntityDataContext();
        this._configuration = new GameConfiguration { Id = Guid.NewGuid() };
        this._monster = new MonsterDefinition { Id = Guid.NewGuid(), Number = 3, Designation = "Spider", RespawnDelay = TimeSpan.FromSeconds(3) };
        this._attribute = new MonsterAttribute { Id = Guid.NewGuid(), Value = 30 };
        this._monster.RawAttributes.Add(this._attribute);
        this._configuration.RawMonsters.Add(this._monster);
        this._context.Attach(this._configuration);
    }

    /// <summary>
    /// Disposes the context.
    /// </summary>
    [TearDown]
    public void TearDown() => this._context.Dispose();

    /// <summary>
    /// The changed values are listed at the object to which they belong.
    /// </summary>
    [Test]
    public void ReadsChangedValues()
    {
        Assert.That(this.Read(), Is.Empty);
        this._monster.RespawnDelay = TimeSpan.FromSeconds(10);
        this._attribute.Value = 45;

        var changes = this.Read();
        Assert.That(changes, Has.Count.EqualTo(2));
        Assert.That(changes.Select(change => (change.Kind, change.RootId, change.RootType, change.RootName)), Is.All.EqualTo((PendingChangeKind.Modified, this._monster.Id, typeof(DataModel.Configuration.MonsterDefinition), this._monster.GetName())));
        var respawn = changes.Single(change => change.IsRoot);
        Assert.That((respawn.Property, respawn.Before, respawn.After), Is.EqualTo((nameof(MonsterDefinition.RespawnDelay), TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(10))));
        var attribute = changes.Single(change => !change.IsRoot);
        Assert.That((attribute.Property, attribute.Before, attribute.After, attribute.Key), Is.EqualTo((nameof(MonsterAttribute.Value), 30f, 45f, new PendingValueKey(this._attribute.Id, nameof(MonsterAttribute.Value)))));
    }

    /// <summary>
    /// A value which is set to the same one again is no change.
    /// </summary>
    [Test]
    public void IgnoresRestoredValue()
    {
        this._attribute.Value = 45;
        this._attribute.Value = 30;
        Assert.That(this.Read(), Is.Empty);
    }

    /// <summary>
    /// The members of an added object are only counted.
    /// </summary>
    [Test]
    public void CountsMembersOfAddedObject()
    {
        var added = new MonsterDefinition { Id = Guid.NewGuid(), Number = 4, Designation = "Hound" };
        added.RawAttributes.Add(new MonsterAttribute { Id = Guid.NewGuid(), Value = 1 });
        added.RawAttributes.Add(new MonsterAttribute { Id = Guid.NewGuid(), Value = 2 });
        this._configuration.RawMonsters.Add(added);
        this._context.AddRange(added.RawAttributes);
        this._context.Add(added);

        var change = this.Read().Single();
        Assert.That((change.Kind, change.RootId, change.IsRoot, change.MemberCount, change.Key), Is.EqualTo((PendingChangeKind.Added, added.Id, true, 2, (PendingValueKey?)null)));
    }

    /// <summary>
    /// A removed member is listed at the object to which it belonged.
    /// </summary>
    [Test]
    public void ReadsRemovedMember()
    {
        this._context.Remove(this._attribute);
        var change = this.Read().Single();
        Assert.That((change.Kind, change.RootId, change.IsRoot, change.ObjectType), Is.EqualTo((PendingChangeKind.Removed, this._monster.Id, false, typeof(DataModel.Configuration.MonsterAttribute))));
    }

    /// <summary>
    /// After accepting the changes of a dependency, only the next ones are read, compared with the accepted values.
    /// </summary>
    [Test]
    public void ReadsChangesSinceAcceptedOnes()
    {
        this._monster.RespawnDelay = TimeSpan.FromSeconds(5);
        this._attribute.Value = 45;
        PendingChangesReader.Accept(this._context, new HashSet<object>());
        Assert.That(this.Read(), Is.Empty);

        this._monster.RespawnDelay = TimeSpan.FromSeconds(10);
        var change = this.Read().Single();
        Assert.That((change.Before, change.After), Is.EqualTo((TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10))));
    }

    /// <summary>
    /// The values of an object which was added by a dependency can't be kept, because it gets another identifier when
    /// the dependency is really applied. The ones of existing objects can.
    /// </summary>
    [Test]
    public void ValuesOfAcceptedAdditionsCannotBeKept()
    {
        var added = new MonsterDefinition { Id = Guid.NewGuid(), Number = 4, Designation = "Hound" };
        this._configuration.RawMonsters.Add(added);
        this._context.Add(added);
        var additions = new HashSet<object>();
        PendingChangesReader.Accept(this._context, additions);

        added.RespawnDelay = TimeSpan.FromSeconds(10);
        this._monster.RespawnDelay = TimeSpan.FromSeconds(10);
        var changes = new PendingChangesReader(this._context, additions).Read();
        Assert.That(changes.Select(change => (change.RootId, change.Kind, change.Key is not null)), Is.EquivalentTo(new[] { (added.Id, PendingChangeKind.Modified, false), (this._monster.Id, PendingChangeKind.Modified, true) }));
    }

    /// <summary>
    /// A kept value isn't saved, but the others are.
    /// </summary>
    [Test]
    public void DiscardsOnlyKeptValues()
    {
        this._monster.RespawnDelay = TimeSpan.FromSeconds(10);
        this._attribute.Value = 45;
        PendingChangesReader.Discard(this._context, [new PendingValueKey(this._attribute.Id, nameof(MonsterAttribute.Value))]);

        Assert.That(this._attribute.Value, Is.EqualTo(30));
        Assert.That(this._context.Entry(this._attribute).State, Is.EqualTo(EntityState.Unchanged));
        Assert.That(this._monster.RespawnDelay, Is.EqualTo(TimeSpan.FromSeconds(10)));
        Assert.That(this._context.Entry(this._monster).State, Is.EqualTo(EntityState.Modified));
    }

    /// <summary>
    /// A changed reference can only be kept when its previous target isn't deleted, because the changes couldn't be
    /// saved otherwise.
    /// </summary>
    /// <param name="isDeleted">If set to <c>true</c>, the previous target is deleted by the same changes.</param>
    [TestCase(false)]
    [TestCase(true)]
    public void ReferenceToDeletedObjectCannotBeKept(bool isDeleted)
    {
        var previous = new Skill { Id = Guid.NewGuid(), Number = 1, Name = "Previous" };
        var next = new Skill { Id = Guid.NewGuid(), Number = 2, Name = "Next" };
        this._configuration.RawSkills.Add(previous);
        this._configuration.RawSkills.Add(next);
        this._monster.RawAttackSkill = previous;
        this._context.ChangeTracker.DetectChanges();
        this._context.ChangeTracker.AcceptAllChanges();

        this._monster.RawAttackSkill = next;
        this._context.ChangeTracker.DetectChanges();
        if (isDeleted)
        {
            this._context.Remove(previous);
        }

        var change = this.Read().Single(change => change.Kind == PendingChangeKind.Modified);
        Assert.That((change.Property, change.Before, change.After), Is.EqualTo((nameof(MonsterDefinition.AttackSkill), previous.GetName(), next.GetName())));
        Assert.That(change.Key is null, Is.EqualTo(isDeleted));

        PendingChangesReader.Discard(this._context, [new PendingValueKey(this._monster.Id, nameof(MonsterDefinition.AttackSkillId))]);
        Assert.That(this._monster.AttackSkillId, Is.EqualTo(isDeleted ? next.Id : previous.Id));
    }

    private IReadOnlyList<PendingChange> Read() => new PendingChangesReader(this._context).Read();
}
