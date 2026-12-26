// <copyright file="DuelSpectatorConfigurationTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using MUnique.OpenMU.Persistence.Initialization.Updates;

/// <summary>
/// Tests that duel rooms allow spectators, so that watching a duel through Gatekeeper Titus works.
/// </summary>
[TestFixture]
internal class DuelSpectatorConfigurationTest
{
    private const int ExpectedMaximumSpectators = 10;

    /// <summary>
    /// Tests that a freshly initialized season 6 database allows spectators.
    /// </summary>
    [Test]
    public async Task NewDatabaseAllowsSpectatorsAsync()
    {
        var (context, gameConfiguration) = await TestGameConfiguration.CreateSeason6Async().ConfigureAwait(false);
        using var _ = context;

        Assert.That(gameConfiguration.DuelConfiguration?.MaximumSpectatorsPerDuelRoom, Is.EqualTo(ExpectedMaximumSpectators));
    }

    /// <summary>
    /// Tests that the update repairs the spectator count of an existing database, and that applying it a second time changes nothing.
    /// </summary>
    [Test]
    public async Task UpdateRepairsExistingConfigurationAsync()
    {
        var (context, gameConfiguration) = await TestGameConfiguration.CreateSeason6Async().ConfigureAwait(false);
        using var _ = context;
        gameConfiguration.DuelConfiguration!.MaximumSpectatorsPerDuelRoom = 0;

        var update = new AddDuelConfigurationPlugIn();
        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);
        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

        Assert.That(gameConfiguration.DuelConfiguration!.MaximumSpectatorsPerDuelRoom, Is.EqualTo(ExpectedMaximumSpectators));
    }
}
