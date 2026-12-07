// <copyright file="ContextTakeOverTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Composition;
using MUnique.OpenMU.Persistence.EntityFramework;

/// <summary>
/// Tests for <see cref="EntityFrameworkContextBase.TakeOver"/>, which hands items over to the trade context.
/// </summary>
/// <remarks>
/// Before, the trade context attached the items as unchanged. An item which wasn't saved yet was then updated
/// instead of inserted, which failed, and the changes which weren't saved yet got lost.
/// </remarks>
[TestFixture]
public class ContextTakeOverTests
{
    /// <summary>
    /// An item which was never saved is inserted by the context which takes it over.
    /// </summary>
    [Test]
    public void NewItemStaysAdded()
    {
        using var previousDbContext = new TakeOverDbContext();
        using var newDbContext = new TakeOverDbContext();
        using var previous = new TestContext(previousDbContext);
        using var next = new TestContext(newDbContext);
        var item = new TrackedItem();
        item.Options.Add(new TrackedOption());
        previousDbContext.Add(item);

        next.TakeOver(item, previous);

        Assert.That(newDbContext.Entry(item).State, Is.EqualTo(EntityState.Added));
        Assert.That(newDbContext.Entry(item.Options.Single()).State, Is.EqualTo(EntityState.Added));
        Assert.That(previousDbContext.ChangeTracker.Entries(), Is.Empty);
    }

    /// <summary>
    /// The changes of a saved item which weren't saved yet are written by the context which takes it over.
    /// </summary>
    [Test]
    public void ChangedItemStaysModified()
    {
        using var previousDbContext = new TakeOverDbContext();
        using var newDbContext = new TakeOverDbContext();
        using var previous = new TestContext(previousDbContext);
        using var next = new TestContext(newDbContext);
        var item = new TrackedItem { Id = Guid.NewGuid() };
        previousDbContext.Attach(item);
        item.Level = 7;

        next.TakeOver(item, previous);

        Assert.That(newDbContext.Entry(item).State, Is.EqualTo(EntityState.Modified));
        Assert.That(newDbContext.Entry(item).Property(i => i.Level).IsModified, Is.True);
        Assert.That(previousDbContext.ChangeTracker.Entries(), Is.Empty);
    }

    /// <summary>
    /// An unchanged saved item stays unchanged, but a new option of it, which the previous context didn't
    /// detect yet, is inserted.
    /// </summary>
    [Test]
    public void NewOptionOfUnchangedItemIsAdded()
    {
        using var previousDbContext = new TakeOverDbContext();
        using var newDbContext = new TakeOverDbContext();
        using var previous = new TestContext(previousDbContext);
        using var next = new TestContext(newDbContext);
        var savedOption = new TrackedOption { Id = Guid.NewGuid() };
        var item = new TrackedItem { Id = Guid.NewGuid() };
        item.Options.Add(savedOption);
        previousDbContext.Attach(item);
        var newOption = new TrackedOption();
        item.Options.Add(newOption);

        next.TakeOver(item, previous);

        Assert.That(newDbContext.Entry(item).State, Is.EqualTo(EntityState.Unchanged));
        Assert.That(newDbContext.Entry(savedOption).State, Is.EqualTo(EntityState.Unchanged));
        Assert.That(newDbContext.Entry(newOption).State, Is.EqualTo(EntityState.Added));
    }

    /// <summary>
    /// When the transfer is cancelled, the previous context takes the item back with the state it had,
    /// so it still inserts a new item.
    /// </summary>
    [Test]
    public void TakingBackKeepsState()
    {
        using var previousDbContext = new TakeOverDbContext();
        using var newDbContext = new TakeOverDbContext();
        using var previous = new TestContext(previousDbContext);
        using var next = new TestContext(newDbContext);
        var item = new TrackedItem();
        previousDbContext.Add(item);

        next.TakeOver(item, previous);
        previous.TakeOver(item, next);

        Assert.That(previousDbContext.Entry(item).State, Is.EqualTo(EntityState.Added));
        Assert.That(newDbContext.ChangeTracker.Entries(), Is.Empty);
    }

    private sealed class TestContext : EntityFrameworkContextBase
    {
        public TestContext(DbContext context)
            : base(context, null!, false, null, NullLogger.Instance)
        {
        }
    }

    private sealed class TakeOverDbContext : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            // No database calls are made. The deliberately unreachable port prevents
            // the test from connecting to a real PostgreSQL server.
            optionsBuilder.UseNpgsql("Host=127.0.0.1;Port=1;Database=take_over_no_connection;Username=none;Password=none");
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<TrackedItem>().HasKey(i => i.Id);
            modelBuilder.Entity<TrackedOption>().HasKey(o => o.Id);
            modelBuilder.Entity<TrackedOption>().HasOne(o => o.Item).WithMany(i => i.Options);
        }
    }

    private sealed class TrackedItem
    {
        public Guid Id { get; set; }

        public byte Level { get; set; }

        [MemberOfAggregate]
        public ICollection<TrackedOption> Options { get; } = new List<TrackedOption>();
    }

    private sealed class TrackedOption
    {
        public Guid Id { get; set; }

        public TrackedItem? Item { get; set; }
    }
}
