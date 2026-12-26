// <copyright file="ExcellentWizardryUpgradeTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Attributes;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.Persistence.Initialization.Updates;

/// <summary>
/// Covers the original option migration and the repair of configurations which already installed its first version.
/// </summary>
[TestFixture]
public class ExcellentWizardryUpgradeTest
{
    /// <summary>
    /// The original migration must retain wizardry damage for both affected option groups.
    /// </summary>
    [Test]
    public void OriginalMigrationTargetsWizardryDamage()
    {
        var (_, configuration) = CreateConfiguration();
        var wizardry = GetOption(configuration, ItemOptionDefinitionNumbers.ExcellentWizardry);
        var curse = GetOption(configuration, ItemOptionDefinitionNumbers.ExcellentCurse);
        wizardry.PowerUpDefinition!.TargetAttribute = Stats.MaximumWizBaseDmg.GetPersistent(configuration);
        curse.PowerUpDefinition!.TargetAttribute = Stats.MaximumCurseBaseDmg.GetPersistent(configuration);

        new OriginalMigration().ApplyOptions(configuration);

        Assert.That(wizardry.PowerUpDefinition.TargetAttribute, Is.SameAs(Stats.WizardryBaseDmg.GetPersistent(configuration)));
        Assert.That(curse.PowerUpDefinition.TargetAttribute, Is.SameAs(Stats.WizardryBaseDmg.GetPersistent(configuration)));
    }

    /// <summary>
    /// A version-one database needs only its damaged options repaired; replaying the full upgrade would change unrelated data.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public async ValueTask PreviousVersionIsRepairedOnceAsync(bool seasonSix)
    {
        var (provider, configuration) = CreateConfiguration();
        using var context = provider.CreateNewContext();
        var update = CreateUpdate(seasonSix);
        var entry = context.CreateNew<ConfigurationUpdate>();
        entry.Key = update.Key;
        entry.Version = 1;
        entry.InstalledAt = DateTime.UtcNow;
        var attributeCount = configuration.Attributes.Count;
        var optionCount = configuration.ItemOptions.Count;
        var wizardry = GetOption(configuration, ItemOptionDefinitionNumbers.ExcellentWizardry);
        var curse = GetOption(configuration, ItemOptionDefinitionNumbers.ExcellentCurse);
        var physical = GetOption(configuration, ItemOptionDefinitionNumbers.ExcellentPhysical);

        await update.ApplyUpdateAsync(context, configuration).ConfigureAwait(false);

        Assert.That(wizardry.PowerUpDefinition!.TargetAttribute, Is.SameAs(Stats.WizardryBaseDmg.GetPersistent(configuration)));
        Assert.That(curse.PowerUpDefinition!.TargetAttribute, Is.SameAs(Stats.WizardryBaseDmg.GetPersistent(configuration)));
        Assert.That(physical.PowerUpDefinition!.TargetAttribute, Is.SameAs(Stats.PhysicalBaseDmg.GetPersistent(configuration)));
        Assert.That(wizardry.PowerUpDefinition.Boost!.ConstantValue.Value, Is.EqualTo(123));
        Assert.That(entry.Version, Is.EqualTo(2));
        Assert.That(entry.UpdatedAt, Is.EqualTo(update.UpdatedAt));

        await update.ApplyUpdateAsync(context, configuration).ConfigureAwait(false);

        Assert.That(configuration.Attributes, Has.Count.EqualTo(attributeCount));
        Assert.That(configuration.ItemOptions, Has.Count.EqualTo(optionCount));
        Assert.That((await context.GetAsync<ConfigurationUpdate>().ConfigureAwait(false)).Count(item => item.Key == update.Key), Is.EqualTo(1));
        Assert.That(wizardry.PowerUpDefinition.TargetAttribute, Is.SameAs(Stats.WizardryBaseDmg.GetPersistent(configuration)));
    }

    /// <summary>
    /// The correction must not replace an owner's choice of an unrelated target attribute.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public async ValueTask CustomizedWizardryTargetIsPreservedAsync(bool seasonSix)
    {
        var (provider, configuration) = CreateConfiguration();
        using var context = provider.CreateNewContext();
        var update = CreateUpdate(seasonSix);
        var entry = context.CreateNew<ConfigurationUpdate>();
        entry.Key = update.Key;
        entry.Version = 1;
        entry.InstalledAt = DateTime.UtcNow;
        var option = GetOption(configuration, ItemOptionDefinitionNumbers.ExcellentWizardry);
        option.PowerUpDefinition!.TargetAttribute = Stats.TotalEnergy.GetPersistent(configuration);

        await update.ApplyUpdateAsync(context, configuration).ConfigureAwait(false);

        Assert.That(option.PowerUpDefinition.TargetAttribute, Is.SameAs(Stats.TotalEnergy.GetPersistent(configuration)));
    }

    /// <summary>
    /// Fresh initialization must already contain the correct option because installed updates are not replayed on new databases.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public async ValueTask FreshConfigurationContainsCorrectOptionAsync(bool seasonSix)
    {
        var provider = new InMemoryPersistenceContextProvider();
        DataInitializationBase initialization = seasonSix
            ? new VersionSeasonSix.DataInitialization(provider, NullLoggerFactory.Instance)
            : new Version095d.DataInitialization(provider, NullLoggerFactory.Instance);
        await initialization.CreateInitialDataAsync(1, false).ConfigureAwait(false);
        using var context = provider.CreateNewContext();
        var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).Single();
        var option = GetOption(configuration, ItemOptionDefinitionNumbers.ExcellentWizardry);
        var update = CreateUpdate(seasonSix);
        var entry = (await context.GetAsync<ConfigurationUpdate>().ConfigureAwait(false)).Single(item => item.Key == update.Key);

        Assert.That(option.PowerUpDefinition!.TargetAttribute, Is.EqualTo(Stats.WizardryBaseDmg));
        Assert.That(entry.Version, Is.EqualTo(update.Version));
    }

    private static FixItemOptionsAndAttackSpeedPlugInBase CreateUpdate(bool seasonSix)
    {
        return seasonSix ? new FixItemOptionsAndAttackSpeedPlugInSeason6() : new FixItemOptionsAndAttackSpeedPlugIn095D();
    }

    private static (InMemoryPersistenceContextProvider Provider, GameConfiguration Configuration) CreateConfiguration()
    {
        var provider = new InMemoryPersistenceContextProvider();
        using var context = provider.CreateNewContext();
        var configuration = context.CreateNew<GameConfiguration>();
        foreach (var attribute in new[] { Stats.PhysicalBaseDmg, Stats.WizardryBaseDmg, Stats.AttackSpeedAny, Stats.MaximumWizBaseDmg, Stats.MaximumCurseBaseDmg, Stats.TotalEnergy })
        {
            configuration.Attributes.Add(context.CreateNew<AttributeDefinition>(attribute.Id, attribute.Designation, attribute.Description));
        }

        foreach (var number in new[] { ItemOptionDefinitionNumbers.ExcellentWizardry, ItemOptionDefinitionNumbers.ExcellentCurse, ItemOptionDefinitionNumbers.ExcellentPhysical })
        {
            var definition = context.CreateNew<ItemOptionDefinition>();
            definition.SetGuid(number);
            configuration.ItemOptions.Add(definition);
            var option = context.CreateNew<IncreasableItemOption>();
            option.Number = 5;
            option.PowerUpDefinition = context.CreateNew<PowerUpDefinition>();
            option.PowerUpDefinition.TargetAttribute = Stats.PhysicalBaseDmg.GetPersistent(configuration);
            option.PowerUpDefinition.Boost = context.CreateNew<PowerUpDefinitionValue>();
            option.PowerUpDefinition.Boost.ConstantValue.Value = 123;
            definition.PossibleOptions.Add(option);
        }

        return (provider, configuration);
    }

    private static IncreasableItemOption GetOption(GameConfiguration configuration, short number)
    {
        var id = new Guid($"00000083-{number:X4}-0000-0000-000000000000");
        return configuration.ItemOptions.Single(definition => definition.GetId() == id).PossibleOptions.Single(option => option.Number == 5);
    }

    private sealed class OriginalMigration : FixItemOptionsAndAttackSpeedPlugInBase
    {
        public override string DataInitializationKey => "test";

        public void ApplyOptions(GameConfiguration configuration)
        {
            this.UpdateExcellentAttackSpeedAndBaseDmgOptions(configuration);
        }
    }
}
