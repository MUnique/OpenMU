// <copyright file="DinorantDamageUpdateTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests that the Horn of Dinorant has its increased damage in new databases, and that the
/// <see cref="SetDinorantDamagePlugInBase"/> brings existing databases to the same state.
/// </summary>
[TestFixture]
internal class DinorantDamageUpdateTest
{
    private static IEnumerable<TestCaseData> Versions
    {
        get
        {
            yield return new TestCaseData(typeof(Version095d.DataInitialization), new SetDinorantDamagePlugIn095D()).SetArgDisplayNames("0.95d");
            yield return new TestCaseData(typeof(Version097k.DataInitialization), new SetDinorantDamagePlugIn097K()).SetArgDisplayNames("0.97k");
            yield return new TestCaseData(typeof(VersionSeasonSix.DataInitialization), new SetDinorantDamagePlugInSeasonSix()).SetArgDisplayNames("Season 6");
        }
    }

    /// <summary>
    /// Tests a new database, the update of a database without the attribute, and that applying
    /// the update again keeps a value which was changed by the server owner.
    /// </summary>
    /// <param name="initialization">The type of the data initialization of the version.</param>
    /// <param name="update">The update of the version.</param>
    [TestCaseSource(nameof(Versions))]
    public async Task UpdatedEqualsNewAsync(Type initialization, SetDinorantDamagePlugInBase update)
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        await ((DataInitializationBase)Activator.CreateInstance(initialization, contextProvider, new NullLoggerFactory())!).CreateInitialDataAsync(1, false).ConfigureAwait(false);
        using var context = contextProvider.CreateNewContext();
        var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();
        AssertDinorantDamage(configuration, 1.3f);

        var dinorant = configuration.Items.Single(i => i is { Group: 13, Number: 3 });
        dinorant.BasePowerUpAttributes.Remove(GetPowerUps(configuration).Single().PowerUp);
        configuration.Attributes.Remove(Stats.AttackDamageIncreaseWithoutSkill.GetPersistent(configuration));
        await update.ApplyUpdateAsync(context, configuration).ConfigureAwait(false);
        AssertDinorantDamage(configuration, 1.3f);

        GetPowerUps(configuration).Single().PowerUp.BaseValue = 1.5f;
        await update.ApplyUpdateAsync(context, configuration).ConfigureAwait(false);
        AssertDinorantDamage(configuration, 1.5f);
    }

    private static void AssertDinorantDamage(GameConfiguration configuration, float expected)
    {
        var (item, powerUp) = GetPowerUps(configuration).Single();
        Assert.That((item.Group, item.Number), Is.EqualTo(((byte)13, (short)3)));
        Assert.That(powerUp.BaseValue, Is.EqualTo(expected));
        Assert.That(powerUp.AggregateType, Is.EqualTo(AggregateType.AddRaw));
    }

    private static IEnumerable<(ItemDefinition Item, ItemBasePowerUpDefinition PowerUp)> GetPowerUps(GameConfiguration configuration)
        => configuration.Items.SelectMany(i => i.BasePowerUpAttributes.Where(p => p.TargetAttribute == Stats.AttackDamageIncreaseWithoutSkill).Select(p => (i, p)));
}
