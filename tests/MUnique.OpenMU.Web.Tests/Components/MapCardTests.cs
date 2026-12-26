// <copyright file="MapCardTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Components;

using Bunit;
using Moq;
using MUnique.OpenMU.Web.Map;
using MUnique.OpenMU.Web.Map.Components;
using MUnique.OpenMU.Web.Map.Properties;

/// <summary>
/// Tests of the <see cref="MapCard"/>.
/// </summary>
[TestFixture]
public class MapCardTests
{
    /// <summary>
    /// The number of players is shown with its localized caption.
    /// </summary>
    [Test]
    public void ShowsLocalizedPlayerCount()
    {
        using var context = new BunitContext();
        var map = new Mock<IGameMapInfo>();
        map.SetupGet(m => m.MapName).Returns("Lorencia");
        map.SetupGet(m => m.PlayerCount).Returns(12);
        map.SetupGet(m => m.TerrainData).Returns(new byte[3 + (256 * 256)]);
        var card = context.Render<MapCard>(parameters => parameters.Add(c => c.MapInfo, map.Object));
        Assert.That(card.Find(".card-text").TextContent, Is.EqualTo($"{Resources.OnlinePlayers} 12"));
    }
}
