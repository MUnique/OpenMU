// <copyright file="GameConfigurationHelperTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using MUnique.OpenMU.DataModel;

/// <summary>
/// Tests the <see cref="GameConfigurationHelper"/>.
/// </summary>
[TestFixture]
internal class GameConfigurationHelperTest
{
    /// <summary>
    /// Tests that every object of the configuration is found. Otherwise, changes of it wouldn't be applied to a running server.
    /// </summary>
    [Test]
    public async Task EveryObjectIsFoundAsync()
    {
        var (context, configuration) = await TestGameConfiguration.CreateSeason6Async().ConfigureAwait(false);
        using var usedContext = context;
        var missing = DataModelDescription.GetObjects(configuration)
            .GroupBy(item => DataModelDescription.GetModelType(item.GetType()))
            .Where(group => group.Except(configuration.GetObjectsOf(group.Key), ReferenceEqualityComparer.Instance).Any())
            .Select(group => group.Key.Name);

        Assert.That(missing, Is.Empty);
    }
}
