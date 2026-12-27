// <copyright file="TypeNameFactoryTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.IO;
using System.Reflection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.ItemCrafting;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.PlayerActions.Items;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.Tests.TypeNameFactories;

/// <summary>
/// Tests for the factories which create objects by their type name, and which are implemented by a code generator.
/// They have to create the same objects as <see cref="Type.GetType(string)"/> and <see cref="Activator.CreateInstance(Type, object[])"/>
/// did before.
/// </summary>
[TestFixture]
public class TypeNameFactoryTest
{
    /// <summary>
    /// Tests that each item crafting handler is created by its full name, and that the settings are passed to the
    /// constructor if, and only if, the handler is derived from <see cref="SimpleItemCraftingHandler"/>.
    /// </summary>
    [Test]
    public void ItemCraftingHandlersAreCreated()
    {
        var handlerTypes = typeof(IItemCraftingHandler).Assembly.GetTypes()
            .Where(type => type.IsClass && !type.IsAbstract && typeof(IItemCraftingHandler).IsAssignableFrom(type) && type.BaseType == typeof(SimpleItemCraftingHandler))
            .ToList();
        Assert.That(handlerTypes, Is.Not.Empty);

        foreach (var type in handlerTypes)
        {
            // Before, the settings were passed to the constructor of the types which are derived from SimpleItemCraftingHandler.
            Assert.That(type.GetConstructor([typeof(SimpleCraftingSettings)]), Is.Not.Null, type.FullName);
            Assert.That(ItemCraftingHandlerFactory.Create(type.FullName!, new SimpleCraftingSettings()), Is.TypeOf(type));
        }

        var otherTypes = typeof(IItemCraftingHandler).Assembly.GetTypes()
            .Where(type => type.IsClass && !type.IsAbstract && typeof(IItemCraftingHandler).IsAssignableFrom(type) && type.BaseType != typeof(SimpleItemCraftingHandler) && type != typeof(SimpleItemCraftingHandler))
            .ToList();
        foreach (var type in otherTypes)
        {
            // Before, the parameterless constructor was called.
            Assert.That(type.GetConstructor(Type.EmptyTypes), Is.Not.Null, type.FullName);
            Assert.That(type.GetConstructor([typeof(SimpleCraftingSettings)]), Is.Null, type.FullName);
            Assert.That(ItemCraftingHandlerFactory.Create(type.FullName!, null), Is.TypeOf(type));
        }
    }

    /// <summary>
    /// Tests that each npc intelligence is created by its full name, and that the map is passed to the
    /// constructor if, and only if, a constructor has a parameter of type <see cref="GameMap"/>.
    /// </summary>
    [Test]
    public void NpcIntelligencesAreCreated()
    {
        var map = new GameMap(new GameMapDefinition(), TimeSpan.FromSeconds(60), 8);
        var intelligenceTypes = typeof(INpcIntelligence).Assembly.GetTypes()
            .Where(type => type.IsClass && !type.IsAbstract && !type.IsGenericType && typeof(INpcIntelligence).IsAssignableFrom(type) && type.IsPublic)
            .ToList();
        Assert.That(intelligenceTypes, Is.Not.Empty);

        foreach (var type in intelligenceTypes)
        {
            var needsMap = type.GetConstructors().Any(c => c.GetParameters().Any(p => p.ParameterType == typeof(GameMap)));
            var expectedConstructor = needsMap ? type.GetConstructor([typeof(GameMap)]) : type.GetConstructor(Type.EmptyTypes);
            if (expectedConstructor is null)
            {
                // It couldn't be created before, either.
                continue;
            }

            Assert.That(NpcIntelligenceFactory.Create(type.FullName!, map), Is.TypeOf(type), type.FullName);
        }
    }

    /// <summary>
    /// Tests that the factories return <c>null</c> for unknown type names, so that the callers fall back to <see cref="Type.GetType(string)"/>.
    /// </summary>
    [Test]
    public void UnknownTypeNamesReturnNull()
    {
        Assert.That(ItemCraftingHandlerFactory.Create("Unknown.Type", null), Is.Null);
        Assert.That(NpcIntelligenceFactory.Create(typeof(BasicMonsterIntelligence).AssemblyQualifiedName!, new GameMap(new GameMapDefinition(), TimeSpan.FromSeconds(60), 8)), Is.Null);
    }

    /// <summary>
    /// Tests that the types of another assembly are created by their full name, when it registered its own factories.
    /// </summary>
    [Test]
    public void TypesOfOtherAssembliesAreCreated()
    {
        var map = new GameMap(new GameMapDefinition(), TimeSpan.FromSeconds(60), 8);
        var settings = new SimpleCraftingSettings();

        var intelligence = NpcIntelligenceFactory.Create("MUnique.OpenMU.Tests.TypeNameFactories.ExternalIntelligence", map);
        var handler = ItemCraftingHandlerFactory.Create("MUnique.OpenMU.Tests.TypeNameFactories.ExternalCraftingHandler", settings);

        Assert.That(intelligence, Is.TypeOf<ExternalIntelligence>());
        Assert.That(((ExternalIntelligence)intelligence!).Map, Is.SameAs(map));
        Assert.That(handler, Is.TypeOf<ExternalCraftingHandler>());
    }

    /// <summary>
    /// Tests that a faulty factory of an assembly is logged, and that the other factories of the assembly are still created.
    /// </summary>
    [Test]
    public void FaultyFactoryDoesNotAffectOthers()
    {
        var logger = new Mock<ILogger>();

        var factories = TypeNameFactoryRegistry.CreateFactories(typeof(FaultyFactory).Assembly, logger.Object);

        Assert.That(factories.Select(factory => factory.GetType()), Is.EquivalentTo(new[] { typeof(ExternalNpcIntelligenceFactory), typeof(ExternalItemCraftingHandlerFactory) }));
        Assert.That(logger.Invocations.Count(i => i.Method.Name == nameof(ILogger.Log)), Is.EqualTo(1));
    }

    /// <summary>
    /// Tests that an assembly whose attributes can't be read is logged and provides no factories, instead of throwing.
    /// </summary>
    [Test]
    public void UnreadableAssemblyProvidesNoFactories()
    {
        var logger = new Mock<ILogger>();

        var factories = TypeNameFactoryRegistry.CreateFactories(new UnreadableAssembly(), logger.Object);

        Assert.That(factories, Is.Empty);
        Assert.That(logger.Invocations.Count(i => i.Method.Name == nameof(ILogger.Log)), Is.EqualTo(1));
    }

    /// <summary>
    /// Tests that the former names of a class are accepted as aliases.
    /// </summary>
    /// <param name="typeName">The former type name.</param>
    [TestCase("MUnique.OpenMU.GameLogic.NPC.OldIntelligence")]
    [TestCase("MUnique.OpenMU.GameLogic.NPC.EvenOlderIntelligence")]
    public void FormerTypeNamesAreAccepted(string typeName)
    {
        var map = new GameMap(new GameMapDefinition(), TimeSpan.FromSeconds(60), 8);

        Assert.That(NpcIntelligenceFactory.Create(typeName, map), Is.TypeOf<ExternalIntelligence>());
    }

    /// <summary>
    /// Tests that all type names of the initial data are known by the factories.
    /// </summary>
    /// <param name="initializationType">The type of the data initialization.</param>
    /// <returns>The task.</returns>
    [TestCase(typeof(Persistence.Initialization.Version075.DataInitialization))]
    [TestCase(typeof(Persistence.Initialization.Version095d.DataInitialization))]
    [TestCase(typeof(Persistence.Initialization.Version097k.DataInitialization))]
    [TestCase(typeof(Persistence.Initialization.VersionSeasonSix.DataInitialization))]
    public async Task TypeNamesOfInitialDataAreKnownAsync(Type initializationType)
    {
        var provider = new InMemoryPersistenceContextProvider();
        var initialization = (IDataInitializationPlugIn)Activator.CreateInstance(initializationType, provider, NullLoggerFactory.Instance)!;
        await initialization.CreateInitialDataAsync(1, false).ConfigureAwait(false);
        using var context = provider.CreateNewContext();
        var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        var map = new GameMap(new GameMapDefinition(), TimeSpan.FromSeconds(60), 8);

        var intelligenceNames = configuration.Monsters.Select(m => m.IntelligenceTypeName).OfType<string>().Where(n => n.Length > 0).Distinct().ToList();
        var craftingNames = configuration.Monsters.SelectMany(m => m.ItemCraftings).Select(c => c.ItemCraftingHandlerClassName).OfType<string>().Where(n => n.Length > 0).Distinct().ToList();
        Assert.That(intelligenceNames, Is.Not.Empty);
        Assert.That(craftingNames, Is.Not.Empty);

        Assert.That(intelligenceNames.Where(name => NpcIntelligenceFactory.Create(name, map) is null), Is.Empty);
        Assert.That(craftingNames.Where(name => ItemCraftingHandlerFactory.Create(name, new SimpleCraftingSettings()) is null), Is.Empty);
    }

    /// <summary>
    /// An assembly whose attributes can't be read, e.g. because a referenced assembly is missing.
    /// </summary>
    private sealed class UnreadableAssembly : Assembly
    {
        /// <inheritdoc />
        public override string FullName => "Unreadable";

        /// <inheritdoc />
        public override object[] GetCustomAttributes(Type attributeType, bool inherit) => throw new FileNotFoundException($"Could not load {attributeType}.");
    }
}
