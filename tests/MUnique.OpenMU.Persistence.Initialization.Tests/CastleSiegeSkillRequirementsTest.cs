// <copyright file="CastleSiegeSkillRequirementsTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.Bots;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests that the castle siege skills require <see cref="Stats.IsSiegeOccupant"/> in new databases,
/// and that the update brings existing databases to the same state.
/// </summary>
[TestFixture]
internal class CastleSiegeSkillRequirementsTest
{
    private const string Expected = "44:1 45:1 46:1 57:1 67:1 68:1 69:1 70:1 71:1 72:1 73:1 74:1 269:1";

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

        configuration.Attributes.Remove(configuration.Attributes.Single(a => a.Id == Stats.IsSiegeOccupant.Id));

        var update = new AddCastleSiegeSkillRequirementsUpdatePlugIn();
        await update.ApplyUpdateAsync(context, configuration).ConfigureAwait(false);
        Assert.That(Describe(configuration), Is.EqualTo(Expected), "updated database");

        await update.ApplyUpdateAsync(context, configuration).ConfigureAwait(false);
        Assert.That(Describe(configuration), Is.EqualTo(Expected), "second update");
        Assert.That(configuration.Attributes.Count(a => a.Id == Stats.IsSiegeOccupant.Id), Is.EqualTo(1));
    }

    private static IEnumerable<AttributeRequirement> GetRequirements(Skill skill)
        => skill.Requirements.Where(r => r.Attribute?.Id == Stats.IsSiegeOccupant.Id);

    private static string Describe(GameConfiguration configuration) => string.Join(
        " ",
        configuration.Skills.OrderBy(s => s.Number).SelectMany(s => GetRequirements(s).Select(r => $"{s.Number}:{r.MinimumValue}")));
}
