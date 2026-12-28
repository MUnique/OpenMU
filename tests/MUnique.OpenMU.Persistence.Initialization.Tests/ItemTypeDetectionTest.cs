// <copyright file="ItemTypeDetectionTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Persistence.Initialization.Items;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests that the game logic recognizes the type of the items by their data, without knowing their group or number.
/// </summary>
[TestFixture]
internal class ItemTypeDetectionTest
{
    private const byte PetGroup = 13;

    private const short DarkHorseNumber = 4;

    private const short DarkRavenNumber = 5;

    /// <summary>
    /// Tests that exactly the items of the shield group are recognized as shields, and exactly the ones of the staff group as magic weapons.
    /// </summary>
    /// <param name="initializationType">The type of the data initialization.</param>
    [TestCase(typeof(Version075.DataInitialization))]
    [TestCase(typeof(Version095d.DataInitialization))]
    [TestCase(typeof(Version097k.DataInitialization))]
    [TestCase(typeof(VersionSeasonSix.DataInitialization))]
    public async Task ShieldsAndMagicWeaponsAsync(Type initializationType)
    {
        using var context = await CreateContextAsync(initializationType).ConfigureAwait(false);
        var items = await CreateItemsAsync(context).ConfigureAwait(false);

        Assert.That(items.Where(item => item.IsShield()), Is.EquivalentTo(items.Where(item => item.Definition!.Group == (byte)ItemGroups.Shields)).And.Not.Empty);
        Assert.That(items.Where(item => item.IsMagicWeapon()), Is.EquivalentTo(items.Where(item => item.Definition!.Group == (byte)ItemGroups.Staff)).And.Not.Empty);
    }

    /// <summary>
    /// Tests that the level of a trainable pet is added to the attribute of its kind.
    /// </summary>
    [Test]
    public async Task PetLevelsAsync()
    {
        using var context = await CreateContextAsync(typeof(VersionSeasonSix.DataInitialization)).ConfigureAwait(false);
        var items = await CreateItemsAsync(context).ConfigureAwait(false);
        var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();

        Assert.That(GetPetLevels(items, DarkHorseNumber, configuration), Is.EqualTo((7, 0)));
        Assert.That(GetPetLevels(items, DarkRavenNumber, configuration), Is.EqualTo((0, 7)));
    }

    private static (float Horse, float Raven) GetPetLevels(IEnumerable<Item> items, short number, GameConfiguration configuration)
    {
        var pet = items.Single(item => item.Definition!.Group == PetGroup && item.Definition.Number == number);
        pet.Level = 7;
        pet.ItemSlot = pet.Definition!.ItemSlot!.ItemSlots.Select(slot => (byte)slot).First();
        pet.Durability = 255;
        var attributes = new AttributeSystem([], [], []);
        var factory = new ItemPowerUpFactory(NullLogger<ItemPowerUpFactory>.Instance, configuration);
        foreach (var powerUp in factory.GetPowerUps(pet, attributes).ToList())
        {
            // The power ups add themselves to the attribute system when they are created.
            Assert.That(powerUp, Is.Not.Null);
        }

        return (attributes[Stats.HorseLevel], attributes[Stats.RavenLevel]);
    }

    private static async Task<IContext> CreateContextAsync(Type initializationType)
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        var initialization = (DataInitializationBase)Activator.CreateInstance(initializationType, contextProvider, new NullLoggerFactory())!;
        await initialization.CreateInitialDataAsync(1, false).ConfigureAwait(false);
        return contextProvider.CreateNewContext();
    }

    private static async Task<List<Item>> CreateItemsAsync(IContext context)
    {
        var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();
        return configuration.Items
            .Select(definition =>
            {
                var item = context.CreateNew<Item>();
                item.Definition = definition;
                return item;
            })
            .ToList();
    }
}
