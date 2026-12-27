// <copyright file="TwoHandedItemsUpdateTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.Persistence.Initialization.Items;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests that the two-handed items are marked in new databases, and that the
/// <see cref="SetTwoHandedItemsPlugInBase"/> brings existing databases to the same state.
/// </summary>
[TestFixture]
internal class TwoHandedItemsUpdateTest
{
    private static IEnumerable<TestCaseData> Versions
    {
        get
        {
            yield return new TestCaseData(typeof(Version075.DataInitialization), new SetTwoHandedItemsPlugIn075()).SetArgDisplayNames("0.75");
            yield return new TestCaseData(typeof(Version095d.DataInitialization), new SetTwoHandedItemsPlugIn095D()).SetArgDisplayNames("0.95d");
            yield return new TestCaseData(typeof(Version097k.DataInitialization), new SetTwoHandedItemsPlugIn097K()).SetArgDisplayNames("0.97k");
            yield return new TestCaseData(typeof(VersionSeasonSix.DataInitialization), new SetTwoHandedItemsPlugInSeasonSix()).SetArgDisplayNames("Season 6");
        }
    }

    /// <summary>
    /// Tests that exactly the wide weapons are two-handed in a new database, and that an updated database has the same ones.
    /// </summary>
    /// <param name="initialization">The type of the data initialization of the version.</param>
    /// <param name="update">The update of the version.</param>
    [TestCaseSource(nameof(Versions))]
    public async Task UpdatedEqualsNewAsync(Type initialization, SetTwoHandedItemsPlugInBase update)
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        await ((DataInitializationBase)Activator.CreateInstance(initialization, contextProvider, new NullLoggerFactory())!).CreateInitialDataAsync(1, false).ConfigureAwait(false);
        using var context = contextProvider.CreateNewContext();
        var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();
        var expected = configuration.Items.Where(IsWideWeapon).ToList();
        Assert.That(configuration.Items.Where(i => i.IsTwoHanded), Is.EquivalentTo(expected).And.Not.Empty);

        foreach (var item in configuration.Items)
        {
            item.IsTwoHanded = false;
        }

        await update.ApplyUpdateAsync(context, configuration).ConfigureAwait(false);
        Assert.That(configuration.Items.Where(i => i.IsTwoHanded), Is.EquivalentTo(expected));
    }

    private static bool IsWideWeapon(ItemDefinition item)
    {
        return item.Width >= 2
            && item.Group <= (byte)ItemGroups.Staff
            && (item.ItemSlot!.ItemSlots.Contains(InventoryConstants.LeftHandSlot) || item.ItemSlot.ItemSlots.Contains(InventoryConstants.RightHandSlot));
    }
}
