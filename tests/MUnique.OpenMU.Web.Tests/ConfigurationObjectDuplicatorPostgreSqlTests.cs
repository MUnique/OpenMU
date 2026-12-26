// <copyright file="ConfigurationObjectDuplicatorPostgreSqlTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests;

using System.Collections;
using System.Reflection;
using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Composition;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.EntityFramework;
using MUnique.OpenMU.Tests.PostgreSql;
using MUnique.OpenMU.Web.AdminPanel.Services;

/// <summary>
/// Tests the <see cref="ConfigurationObjectDuplicator"/> with a PostgreSQL database.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class ConfigurationObjectDuplicatorPostgreSqlTests
{
    private PostgreSqlTestDatabase? _database;
    private PersistenceContextProvider _provider = null!;

    /// <summary>Creates the database with the configuration of season 6.</summary>
    [OneTimeSetUp]
    public async Task CreateDatabaseAsync()
    {
        this._database = await PostgreSqlTestDatabase.CreateAsync().ConfigureAwait(false);
        this._provider = new PersistenceContextProvider(NullLoggerFactory.Instance, null);
        await new MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix.DataInitialization(this._provider, NullLoggerFactory.Instance)
            .CreateInitialDataAsync(1, false).ConfigureAwait(false);
    }

    /// <summary>Drops the database.</summary>
    [OneTimeTearDown]
    public async Task DropDatabaseAsync()
    {
        if (this._database is { } database)
        {
            await database.DisposeAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Tests that the duplicate has the same content, and that the original keeps its own.
    /// </summary>
    /// <param name="type">The type of the object which is shown in the grid of the admin panel.</param>
    /// <param name="memberName">The name of the property with members, which the duplicated object should have.</param>
    [TestCase(typeof(MonsterDefinition), nameof(MonsterDefinition.Attributes))]
    [TestCase(typeof(MonsterDefinition), nameof(MonsterDefinition.Buffs))]
    [TestCase(typeof(MonsterDefinition), nameof(MonsterDefinition.MerchantStore))]
    [TestCase(typeof(MonsterDefinition), nameof(MonsterDefinition.ItemCraftings))]
    [TestCase(typeof(MonsterDefinition), nameof(MonsterDefinition.Quests))]
    [TestCase(typeof(CharacterClass), nameof(CharacterClass.StatAttributes))]
    [TestCase(typeof(CharacterClass), nameof(CharacterClass.ComboDefinition))]
    [TestCase(typeof(Skill), nameof(Skill.AreaSkillSettings))]
    [TestCase(typeof(Skill), nameof(Skill.MasterDefinition))]
    [TestCase(typeof(Skill), nameof(Skill.ConsumeRequirements))]
    [TestCase(typeof(ItemDefinition), nameof(ItemDefinition.BasePowerUpAttributes))]
    [TestCase(typeof(ItemDefinition), nameof(ItemDefinition.DropItems))]
    [TestCase(typeof(ItemOptionDefinition), nameof(ItemOptionDefinition.PossibleOptions))]
    [TestCase(typeof(ItemOptionType), null)]
    [TestCase(typeof(ItemSetGroup), nameof(ItemSetGroup.Items))]
    [TestCase(typeof(DropItemGroup), null)]
    [TestCase(typeof(GameMapDefinition), nameof(GameMapDefinition.EnterGates))]
    [TestCase(typeof(GameMapDefinition), nameof(GameMapDefinition.BattleZone))]
    [TestCase(typeof(MiniGameDefinition), nameof(MiniGameDefinition.ChangeEvents))]
    [TestCase(typeof(JewelMix), null)]
    public async Task OriginalAndDuplicateHaveSameContentAsync(Type type, string? memberName)
    {
        var before = await this.LoadAsync().ConfigureAwait(false);
        var ids = before.GetObjectsOf(type).Select(item => item.GetId()).ToHashSet();
        var original = before.GetObjectsOf(type).First(item => memberName is null || GetValues(type.GetProperty(memberName)!.GetValue(item)).Any());
        var expected = Describe(original, type);

        // It's saved in the same context as in the admin panel.
        using (var context = this._provider.CreateNewTypedContext(type, true, before))
        {
            await ConfigurationObjectDuplicator.DuplicateAsync(original.GetId(), type, this._provider, context).ConfigureAwait(false);
            Assert.That(await context.SaveChangesAsync().ConfigureAwait(false), Is.True);
        }

        var after = await this.LoadAsync().ConfigureAwait(false);
        var duplicate = after.GetObjectsOf(type).Single(item => !ids.Contains(item.GetId()));
        Assert.That(Describe(after.GetObjectsOf(type).Single(item => item.GetId() == original.GetId()), type), Is.EqualTo(expected), "original");
        Assert.That(Describe(duplicate, type), Is.EqualTo(expected), "duplicate");
    }

    /// <summary>
    /// Tests that changes of another editor, which aren't saved yet, are neither part of the duplicate nor saved.
    /// </summary>
    [Test]
    public async Task UnsavedChangesAreNotDuplicatedAsync()
    {
        using var dataSource = new GameConfigurationDataSource(NullLogger<GameConfigurationDataSource>.Instance, this._provider);
        var configuration = await dataSource.GetOwnerAsync().ConfigureAwait(false);
        var edited = (JewelMix)dataSource.GetAll(typeof(JewelMix)).Cast<object>().First();
        var savedNumber = edited.Number;
        edited.Number = 99;

        using var context = this._provider.CreateNewTypedContext(typeof(JewelMix), true, (GameConfiguration)configuration);
        var duplicate = await ConfigurationObjectDuplicator.DuplicateAsync(edited.GetId(), typeof(JewelMix), this._provider, context).ConfigureAwait(false);
        await context.SaveChangesAsync().ConfigureAwait(false);

        Assert.That(((JewelMix)duplicate!).Number, Is.EqualTo(savedNumber));
        var saved = await this.LoadAsync().ConfigureAwait(false);
        Assert.That(saved.JewelMixes.Select(mix => mix.Number), Has.None.EqualTo(99));
    }

    /// <summary>
    /// Tests that an unknown object isn't duplicated.
    /// </summary>
    [Test]
    public async Task UnknownObjectIsNotDuplicatedAsync()
    {
        using var context = this._provider.CreateNewTypedContext(typeof(JewelMix), true, await this.LoadAsync().ConfigureAwait(false));
        Assert.That(await ConfigurationObjectDuplicator.DuplicateAsync(Guid.NewGuid(), typeof(JewelMix), this._provider, context).ConfigureAwait(false), Is.Null);
    }

    /// <summary>
    /// Tests that only types are supported which can be duplicated completely.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <returns><c>true</c>, if it's supported.</returns>
    [TestCase(typeof(MonsterDefinition), ExpectedResult = true)]
    [TestCase(typeof(GameClientDefinition), ExpectedResult = true)]
    [TestCase(typeof(GameServerDefinition), ExpectedResult = false)]
    public bool OnlyCompleteDuplicatesAreSupported(Type type) => ConfigurationObjectDuplicator.IsSupported(type);

    private static IEnumerable<object> GetValues(object? value)
        => value switch
        {
            null => [],
            string or byte[] => [value],
            IEnumerable items => items.OfType<object>(),
            _ => [value],
        };

    /// <summary>
    /// Describes all values of the object and its members. References to other objects are described by their id,
    /// and the ones to members by the position of the member.
    /// </summary>
    private static IReadOnlyList<string> Describe(object root, Type rootType)
    {
        var members = new List<(object Item, Type Type, string Path, string Content)>();
        Collect(root, rootType, string.Empty);
        var positions = members.Where(m => m.Item is IIdentifiable).ToDictionary(m => m.Item.GetId(), m => $"{m.Path} {m.Content}");
        return members
            .SelectMany(m => GetProperties(m.Type)
                .Where(property => !IsMember(property))
                .Select(property => $"{m.Path} {m.Content} {property.Name}: {string.Join(", ", GetValues(property.GetValue(m.Item)).Select(DescribeValue).Order(StringComparer.Ordinal))}"))
            .Order(StringComparer.Ordinal)
            .ToList();

        void Collect(object item, Type type, string path)
        {
            // The members of a collection aren't sorted, so they are identified by their own simple values.
            var content = string.Join("|", GetProperties(type)
                .Where(property => property.PropertyType.IsValueType || property.PropertyType == typeof(string))
                .Select(property => property.GetValue(item)));
            members.Add((item, type, path, content));
            foreach (var property in GetProperties(type).Where(IsMember))
            {
                var memberType = property.PropertyType.IsGenericType ? property.PropertyType.GetGenericArguments()[0] : property.PropertyType;
                foreach (var member in GetValues(property.GetValue(item)))
                {
                    Collect(member, memberType, $"{path}/{property.Name}");
                }
            }
        }

        string DescribeValue(object value)
            => value switch
            {
                byte[] bytes => Convert.ToHexString(bytes),
                IIdentifiable identifiable => positions.GetValueOrDefault(identifiable.Id) ?? identifiable.Id.ToString(),
                _ => value.ToString()!,
            };
    }

    private static IEnumerable<PropertyInfo> GetProperties(Type type)
        => type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.Name != nameof(IIdentifiable.Id) && property.GetIndexParameters().Length == 0);

    private static bool IsMember(PropertyInfo property) => property.GetCustomAttribute<MemberOfAggregateAttribute>() is not null;

    private async ValueTask<GameConfiguration> LoadAsync()
    {
        using var context = new PersistenceContextProvider(NullLoggerFactory.Instance, null).CreateNewConfigurationContext();
        return (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
    }
}
