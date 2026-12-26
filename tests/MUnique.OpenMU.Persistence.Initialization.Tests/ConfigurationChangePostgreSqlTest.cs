// <copyright file="ConfigurationChangePostgreSqlTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using System.Collections;
using System.Reflection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Composition;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Quests;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.EntityFramework;
using MUnique.OpenMU.Tests.PostgreSql;

/// <summary>
/// Tests that the configuration of a running server follows the changes which are saved to the PostgreSQL database.
/// </summary>
[TestFixture]
[NonParallelizable]
internal class ConfigurationChangePostgreSqlTest
{
    private PostgreSqlTestDatabase _database = null!;
    private PersistenceContextProvider _provider = null!;
    private HashSet<Guid> _publishedIds = null!;
    private GameConfiguration _running = null!;

    /// <summary>
    /// Creates the database with the data of season 6.
    /// </summary>
    [OneTimeSetUp]
    public async Task CreateDatabaseAsync()
    {
        this._database = await PostgreSqlTestDatabase.CreateAsync().ConfigureAwait(false);
        await new VersionSeasonSix.DataInitialization(CreateProvider(null), NullLoggerFactory.Instance).CreateInitialDataAsync(1, false).ConfigureAwait(false);
    }

    /// <summary>
    /// Deletes the database.
    /// </summary>
    [OneTimeTearDown]
    public async Task DeleteDatabaseAsync()
    {
        if (this._database is not null)
        {
            await this._database.DisposeAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Loads the configuration like a starting server.
    /// </summary>
    [SetUp]
    public async Task LoadRunningConfigurationAsync()
    {
        this._publishedIds = [];
        var publisher = new Mock<IConfigurationChangePublisher>();
        publisher.Setup(p => p.ConfigurationChangedAsync(It.IsAny<Type>(), It.IsAny<Guid>(), It.IsAny<object>()))
            .Callback((Type _, Guid id, object _) => this._publishedIds.Add(id));
        this._provider = CreateProvider(new ConfigurationChangeListener(new Lazy<IPersistenceContextProvider>(() => this._provider), publisher.Object));
        this._running = await LoadAsync(this._provider).ConfigureAwait(false);
    }

    /// <summary>
    /// Tests that changed values of all kinds of configuration objects are applied, whichever object they belong to.
    /// </summary>
    [Test]
    public async Task ChangedValuesAreAppliedAsync()
    {
        using var context = this._provider.CreateNewContext();
        var edited = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        Assert.That(edited, Is.Not.SameAs(this._running));

        var changedObjects = GetObjectOfEachProperty(edited).Where(ChangeValues).ToList();
        Assert.That(changedObjects, Has.Count.GreaterThan(50));
        Assert.That(await context.SaveChangesAsync().ConfigureAwait(false), Is.True);

        await this.AssertRunningConfigurationIsUpToDateAsync().ConfigureAwait(false);
        Assert.That(changedObjects.Where(o => o is IIdentifiable && !this._publishedIds.Contains(o.GetId())), Is.Empty);
    }

    /// <summary>
    /// Tests that changes are applied when they're saved in a context for the type, which only knows a part of the data.
    /// </summary>
    [Test]
    public async Task ChangedValuesOfTypedContextAreAppliedAsync()
    {
        // Constant values can't be loaded on their own, because loading their configuration loads them a second time.
        // That's fine, because they're only edited as part of their character class or the configuration.
        var objects = GetObjectOfEachProperty(this._running)
            .Where(o => o is IIdentifiable and not ConstValueAttribute)
            .Where(o => GameConfigurationHelper.Enumerables.ContainsKey(DataModelDescription.GetModelType(o.GetType())))
            .DistinctBy(o => o.GetType())
            .ToList();
        Assert.That(objects, Has.Count.GreaterThan(30));
        foreach (var type in objects.Select(o => (ModelType: DataModelDescription.GetModelType(o.GetType()), Id: o.GetId())))
        {
            using var context = this._provider.CreateNewTypedContext(type.ModelType, true, this._running);
            var edited = await context.GetByIdAsync(type.Id, type.ModelType).ConfigureAwait(false);
            Assert.That(edited, Is.Not.Null, type.ModelType.Name);
            if (ChangeValues(edited!))
            {
                Assert.That(await context.SaveChangesAsync().ConfigureAwait(false), Is.True, type.ModelType.Name);
            }
        }

        await this.AssertRunningConfigurationIsUpToDateAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Tests that a new member of an object is applied, and its removal as well.
    /// </summary>
    [Test]
    public async Task AddedAndRemovedMemberIsAppliedAsync()
    {
        using var context = this._provider.CreateNewContext();
        var edited = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        var skill = edited.Skills.First(s => s.AreaSkillSettings is null);
        var runningSkill = this._running.Skills.Single(s => s.GetId() == skill.GetId());

        skill.AreaSkillSettings = context.CreateNew<AreaSkillSettings>();
        skill.AreaSkillSettings.MaximumNumberOfHitsPerTarget = 7;
        await context.SaveChangesAsync().ConfigureAwait(false);
        Assert.That(runningSkill.AreaSkillSettings?.MaximumNumberOfHitsPerTarget, Is.EqualTo(7));
        Assert.That(runningSkill.AreaSkillSettings, Is.Not.SameAs(skill.AreaSkillSettings));
        await this.AssertRunningConfigurationIsUpToDateAsync().ConfigureAwait(false);

        skill.AreaSkillSettings = null;
        await context.SaveChangesAsync().ConfigureAwait(false);
        Assert.That(runningSkill.AreaSkillSettings, Is.Null);
    }

    /// <summary>
    /// Tests that objects which are added to or removed from their parent are applied.
    /// </summary>
    [Test]
    public async Task AddedAndRemovedObjectsAreAppliedAsync()
    {
        using var context = this._provider.CreateNewContext();
        var edited = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        var quest = edited.Monsters.SelectMany(m => m.Quests).First();
        var reward = context.CreateNew<QuestReward>();
        reward.Value = 1234;
        quest.Rewards.Add(reward);
        var package = context.CreateNew<CashShopPackage>();
        var product = context.CreateNew<CashShopProduct>();
        product.ItemDefinition = edited.Items.First();
        package.Products.Add(product);
        edited.CashShopConfiguration!.Packages.Add(package);
        await context.SaveChangesAsync().ConfigureAwait(false);
        await this.AssertRunningConfigurationIsUpToDateAsync().ConfigureAwait(false);

        quest.Rewards.Remove(reward);
        await context.DeleteAsync(reward).ConfigureAwait(false);
        edited.CashShopConfiguration.Packages.Remove(package);
        await context.DeleteAsync(package).ConfigureAwait(false);
        await context.SaveChangesAsync().ConfigureAwait(false);
        await this.AssertRunningConfigurationIsUpToDateAsync().ConfigureAwait(false);
    }

    private static PersistenceContextProvider CreateProvider(IConfigurationChangeListener? changeListener)
        => new(NullLoggerFactory.Instance, changeListener);

    private static async ValueTask<GameConfiguration> LoadAsync(IPersistenceContextProvider provider)
    {
        using var context = provider.CreateNewConfigurationContext();
        return (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
    }

    /// <summary>
    /// Gets one object for each property which contains configuration objects, because the same type may belong to several other ones.
    /// </summary>
    private static IReadOnlyList<object> GetObjectOfEachProperty(GameConfiguration configuration)
    {
        var result = new Dictionary<PropertyInfo, object>();
        var owners = DataModelDescription.GetObjects(configuration).ToList();
        var known = owners.ToHashSet(ReferenceEqualityComparer.Instance);
        foreach (var owner in owners)
        {
            foreach (var property in DataModelDescription.GetProperties(DataModelDescription.GetModelType(owner.GetType())))
            {
                if (!result.ContainsKey(property) && GetValues(property.GetValue(owner)).FirstOrDefault(known.Contains) is { } item)
                {
                    result.Add(property, item);
                }
            }
        }

        return [.. result.Values.Append(configuration).DistinctBy(item => item, ReferenceEqualityComparer.Instance)];
    }

    private static IEnumerable<object> GetValues(object? value)
        => value switch
        {
            null or string => [],
            IEnumerable items => items.OfType<object>(),
            _ => [value],
        };

    private static bool ChangeValues(object target)
    {
        var isChanged = false;
        if (target is ConstValueAttribute)
        {
            // Its value can't be set in the data model, but in the persistent type.
            var valueProperty = target.GetType().GetProperty(nameof(ConstValueAttribute.Value), BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)!;
            valueProperty.SetValue(target, (float)valueProperty.GetValue(target)! + 1);
            isChanged = true;
        }

        var properties = DataModelDescription.GetProperties(DataModelDescription.GetModelType(target.GetType()))
            .Where(p => p.SetMethod is { IsPublic: true } && p.GetCustomAttribute<TransientAttribute>() is null);
        foreach (var property in properties)
        {
            var type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
            var value = property.GetValue(target);
            object? newValue = Type.GetTypeCode(type) switch
            {
                _ when type.IsEnum => null,
                TypeCode.String => value + "x",
                TypeCode.Boolean => value is not true,
                TypeCode.Byte or TypeCode.Int16 or TypeCode.Int32 or TypeCode.Single or TypeCode.Double
                    => Convert.ChangeType(Convert.ToDouble(value ?? 0) >= 100 ? 1 : Convert.ToDouble(value ?? 0) + 1, type),
                _ => null,
            };

            if (newValue is not null)
            {
                property.SetValue(target, newValue);
                isChanged = true;
            }
        }

        return isChanged;
    }

    private async ValueTask AssertRunningConfigurationIsUpToDateAsync()
    {
        var saved = await LoadAsync(CreateProvider(null)).ConfigureAwait(false);
        var differences = DataModelDescription.GetDifferences(
            DataModelDescription.DescribeWithIdentities(saved),
            DataModelDescription.DescribeWithIdentities(this._running));
        Assert.That(differences, Is.Empty, string.Join(Environment.NewLine, differences));
    }
}
