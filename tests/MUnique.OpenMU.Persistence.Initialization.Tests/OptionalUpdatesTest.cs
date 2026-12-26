// <copyright file="OptionalUpdatesTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests the optional updates, which an operator may apply long after the mandatory ones, or never.
/// </summary>
[TestFixture]
internal class OptionalUpdatesTest
{
    /// <summary>
    /// A mandatory update which depends on an optional one would silently be left out at the start of the server,
    /// until the operator applies the optional one.
    /// </summary>
    [Test]
    public void MandatoryUpdatesDoNotDependOnOptionalOnes()
    {
        var updates = typeof(UpdatePlugInBase).Assembly.GetTypes()
            .Where(type => !type.IsAbstract && type.IsAssignableTo(typeof(IConfigurationUpdatePlugIn)) && type.GetConstructor(Type.EmptyTypes) is not null)
            .Select(type => (IConfigurationUpdatePlugIn)Activator.CreateInstance(type)!)
            .ToDictionary(update => update.Key);
        Assert.That(updates, Is.Not.Empty);

        var violations = updates.Values
            .Where(update => update.IsMandatory)
            .SelectMany(update => update.DependsOn.Select(dependency => (Update: update, Dependency: updates[dependency.Key])))
            .Where(pair => !pair.Dependency.IsMandatory)
            .Select(pair => $"{pair.Update.GetType().Name} -> {pair.Dependency.GetType().Name}");

        Assert.That(violations, Is.Empty);
    }

    /// <summary>
    /// The items of the in-game shop work like in a new database, when their updates are applied after all of the
    /// mandatory ones.
    /// </summary>
    [Test]
    public async Task ItemsAreCompleteWhenAddedLaterAsync()
    {
        var updates = new UpdatePlugInBase[]
        {
            new AddSmallWingsUpdatePlugIn(),
            new AddBuffItemsUpdatePlugIn(),
            new AddCashShopJeweleryUpdatePlugIn(),
            new AddSantaVillageInvitationUpdatePlugIn(),
            new AddSealItemDropRateUpdatePlugIn(),
            new AddProtectionTalismansUpdatePlugIn(),
            new AddFigurinesAndCharmsUpdatePlugIn(),
            new AddGladiatorsHonorUpdatePlugIn(),
            new AddWornHorseshoeUpdatePlugIn(),
            new AddRentalItemRulesUpdatePlugIn(),
        };
        var (context, gameConfiguration) = await CreateSeason6ConfigurationAsync().ConfigureAwait(false);
        using var _ = context;
        var originals = gameConfiguration.Items.Where(IsShopItem).ToList();
        originals.ForEach(item => gameConfiguration.Items.Remove(item));

        foreach (var update in updates)
        {
            Assert.That(update.IsMandatory, Is.False, update.Name);
            await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);
        }

        Assert.Multiple(() =>
        {
            foreach (var original in originals)
            {
                var added = gameConfiguration.Items.SingleOrDefault(item => item.Group == original.Group && item.Number == original.Number);
                Assert.That(added, Is.Not.Null, original.Name.ValueInNeutralLanguage);
                Assert.That(Describe(added!), Is.EqualTo(Describe(original)), original.Name.ValueInNeutralLanguage);
            }

            // The other items were always added after the updates which set the profiles, versions and prices.
            foreach (var original in originals.Where(item => item.Group == 12))
            {
                var added = gameConfiguration.Items.Single(item => item.Group == original.Group && item.Number == original.Number);
                Assert.That(added.StatProfile, Is.Not.Null.And.SameAs(original.StatProfile), original.Name.ValueInNeutralLanguage);
                Assert.That(added.IntroducedIn, Is.EqualTo(original.IntroducedIn), original.Name.ValueInNeutralLanguage);
                Assert.That(added.PriceDefinition, Is.Not.Null.And.SameAs(original.PriceDefinition), original.Name.ValueInNeutralLanguage);
            }
        });
    }

    /// <summary>
    /// The small wings get their price definition without the update of the rented items, also when the database
    /// doesn't have that definition yet.
    /// </summary>
    [Test]
    public async Task SmallWingsHavePriceWithoutRentalUpdateAsync()
    {
        var (context, gameConfiguration) = await CreateSeason6ConfigurationAsync().ConfigureAwait(false);
        using var _ = context;
        var originals = gameConfiguration.Items.Where(item => IsShopItem(item) && item.Group == 12).ToList();
        originals.ForEach(item => gameConfiguration.Items.Remove(item));
        var definition = originals.Select(item => item.PriceDefinition).Distinct().Single()!;
        gameConfiguration.ItemPriceDefinitions.Remove(definition);

        await new AddSmallWingsUpdatePlugIn().ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

        var added = gameConfiguration.Items.Where(item => IsShopItem(item) && item.Group == 12).ToList();
        Assert.That(added, Has.Count.EqualTo(originals.Count));
        Assert.That(added.Select(item => item.PriceDefinition?.BasePriceFormula), Is.All.EqualTo(definition.BasePriceFormula));
        Assert.That(gameConfiguration.ItemPriceDefinitions.Count(price => price.BasePriceFormula == definition.BasePriceFormula && price.Name.ValueInNeutralLanguage == definition.Name.ValueInNeutralLanguage), Is.EqualTo(1));
    }

    /// <summary>
    /// The updates of the jewel drops need the ones which add the drop item group to older databases. Otherwise they'd
    /// be marked as installed without an effect, and never be offered again.
    /// </summary>
    /// <param name="updateType">The type of the update.</param>
    /// <param name="groupUpdateType">The type of the update which adds the drop item group.</param>
    [TestCase(typeof(RemoveJewelDropLevelGapPlugIn075), typeof(AddItemDropGroupForJewelsUpdate075))]
    [TestCase(typeof(RemoveJewelDropLevelGapPlugIn095D), typeof(AddItemDropGroupForJewelsUpdate095D))]
    [TestCase(typeof(RemoveJewelDropLevelGapPlugInSeason6), typeof(AddItemDropGroupForJewelsUpdateSeason6))]
    public void JewelDropUpdateNeedsDropItemGroup(Type updateType, Type groupUpdateType)
    {
        var update = (IConfigurationUpdatePlugIn)Activator.CreateInstance(updateType)!;
        var groupUpdate = (IConfigurationUpdatePlugIn)Activator.CreateInstance(groupUpdateType)!;
        Assert.That(update.DependsOn.Select(dependency => dependency.Key), Is.EqualTo(new[] { groupUpdate.Key }));
        Assert.That(update.DataInitializationKey, Is.EqualTo(groupUpdate.DataInitializationKey));
    }

    /// <summary>
    /// The update of the jewel drops doesn't fail when the operator removed the drop item group.
    /// </summary>
    [Test]
    public async Task JewelDropUpdateWorksWithoutDropItemGroupAsync()
    {
        var (context, gameConfiguration) = await CreateSeason6ConfigurationAsync().ConfigureAwait(false);
        using var _ = context;
        gameConfiguration.DropItemGroups.Remove(GetJewelsGroup(gameConfiguration)!);

        Assert.That(async () => await new RemoveJewelDropLevelGapPlugInSeason6().ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false), Throws.Nothing);
        Assert.That(GetJewelsGroup(gameConfiguration), Is.Null);
    }

    /// <summary>
    /// The update of the jewel drops adds each item just once.
    /// </summary>
    [Test]
    public async Task JewelDropUpdateAddsItemsOnceAsync()
    {
        var (context, gameConfiguration) = await CreateSeason6ConfigurationAsync().ConfigureAwait(false);
        using var _ = context;
        var group = GetJewelsGroup(gameConfiguration)!;
        var townPortal = gameConfiguration.Items.Single(item => item is { Group: 14, Number: 10 });
        while (group.PossibleItems.Remove(townPortal))
        {
            // Remove all of them.
        }

        var update = new RemoveJewelDropLevelGapPlugInSeason6();
        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);
        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

        Assert.That(group.PossibleItems.Count(item => item == townPortal), Is.EqualTo(1));
        Assert.That(group.ItemType, Is.EqualTo(SpecialItemType.Jewel));
    }

    private static bool IsShopItem(ItemDefinition item) => (item.Group, item.Number) switch
    {
        (12, >= 130 and <= 135) => true,
        (13, 43 or 44 or 45 or 62 or 63 or 66 or 81 or 82 or 93 or 94 or 95 or 104 or 105 or 107 or (>= 109 and <= 116) or 128 or 129 or 134) => true,
        (14, (>= 72 and <= 82) or 97 or 98 or 140) => true,
        _ => false,
    };

    private static string Describe(ItemDefinition item)
    {
        return string.Join(
            ", ",
            $"profile {item.StatProfile?.Name ?? ItemStatProfile.DefaultName}",
            $"trade {item.IsTradable}, drop {item.IsDroppable}, store {item.IsStorable}, sell {item.IsSellableToNpc}, sell expired {item.IsSellableWhenExpired}, shop {item.IsPersonalStoreSellable}, repair {item.IsRepairable}",
            $"durability {item.Durability}, size {item.Width}x{item.Height}, effect {item.ConsumeEffect?.Number}",
            string.Join("; ", item.BasePowerUpAttributes.Select(powerUp => $"{powerUp.TargetAttribute?.Designation} {powerUp.AggregateType} {powerUp.BaseValue} {powerUp.BonusPerLevelTable?.Name.ValueInNeutralLanguage}").Order()));
    }

    private static DropItemGroup? GetJewelsGroup(GameConfiguration gameConfiguration)
    {
        var id = new Guid("00000200-0004-0000-0000-000000000000");
        return gameConfiguration.DropItemGroups.FirstOrDefault(group => group.GetId() == id);
    }

    private static async Task<(IContext Context, GameConfiguration GameConfiguration)> CreateSeason6ConfigurationAsync()
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        var dataInitialization = new VersionSeasonSix.DataInitialization(contextProvider, new NullLoggerFactory());
        await dataInitialization.CreateInitialDataAsync(1, true).ConfigureAwait(false);

        var context = contextProvider.CreateNewContext();
        var gameConfiguration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();
        return (context, gameConfiguration);
    }
}
