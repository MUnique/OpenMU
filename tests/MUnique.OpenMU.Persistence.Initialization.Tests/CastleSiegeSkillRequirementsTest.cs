// <copyright file="CastleSiegeSkillRequirementsTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.Bots;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests that the castle siege skills have their requirements in new databases,
/// and that the update brings existing databases to the same state.
/// </summary>
[TestFixture]
internal class CastleSiegeSkillRequirementsTest
{
    private const string Expected =
        "44:siege occupant 45:siege occupant 46:siege occupant 57:siege occupant "
        + "67:guild battle master,siege occupant,siege participant 68:guild battle master,siege occupant,siege participant 69:guild battle master,siege occupant,siege participant "
        + "70:guild commander,siege occupant,siege participant 71:guild commander,siege occupant,siege participant 72:guild master,siege occupant,siege participant "
        + "73:siege occupant 74:siege occupant 269:siege occupant";

    private static readonly AttributeDefinition[] SiegeAttributes = [Stats.IsSiegeOccupant, Stats.IsSiegeParticipant, Stats.IsGuildMaster, Stats.IsGuildCommander, Stats.IsGuildBattleMaster];

    /// <summary>
    /// Tests a new database, the update of a database without the attribute, and that applying
    /// the update again changes nothing.
    /// </summary>
    [Test]
    public async Task UpdatedEqualsNewAsync()
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        await new VersionSeasonSix.DataInitialization(contextProvider, new NullLoggerFactory()).CreateInitialDataAsync(1, false).ConfigureAwait(false);
        using var context = contextProvider.CreateNewContext();
        var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();
        Assert.That(Describe(configuration), Is.EqualTo(Expected), "new database");
        Assert.That(
            configuration.Skills.Where(BotProgression.IsCastleSiegeOnly).Select(s => s.Number),
            Is.EquivalentTo(configuration.Skills.Where(s => GetRequirements(s).Any()).Select(s => s.Number)),
            "The bots should avoid the same skills.");

        foreach (var skill in configuration.Skills)
        {
            foreach (var requirement in GetRequirements(skill).ToList())
            {
                skill.Requirements.Remove(requirement);
            }
        }

        foreach (var attribute in SiegeAttributes)
        {
            configuration.Attributes.Remove(configuration.Attributes.Single(a => a.Id == attribute.Id));
        }

        var update = new AddCastleSiegeSkillRequirementsUpdatePlugIn();
        await update.ApplyUpdateAsync(context, configuration).ConfigureAwait(false);
        Assert.That(Describe(configuration), Is.EqualTo(Expected), "updated database");

        await update.ApplyUpdateAsync(context, configuration).ConfigureAwait(false);
        Assert.That(Describe(configuration), Is.EqualTo(Expected), "second update");
        Assert.That(configuration.Attributes.Count(a => SiegeAttributes.Any(s => s.Id == a.Id)), Is.EqualTo(SiegeAttributes.Length));
    }

    private static IEnumerable<AttributeRequirement> GetRequirements(Skill skill)
        => skill.Requirements.Where(r => SiegeAttributes.Any(a => a.Id == r.Attribute?.Id));

    private static string Describe(GameConfiguration configuration) => string.Join(
        " ",
        configuration.Skills.OrderBy(s => s.Number).Where(s => GetRequirements(s).Any()).Select(s => $"{s.Number}:{DescribeRequirements(s)}"));

    private static string DescribeRequirements(Skill skill) => string.Join(
        ",",
        GetRequirements(skill)
            .Where(r => r.MinimumValue == 1)
            .Select(r => r.Attribute!.Designation!.Replace("Is ", string.Empty, StringComparison.Ordinal))
            .Order());
}
