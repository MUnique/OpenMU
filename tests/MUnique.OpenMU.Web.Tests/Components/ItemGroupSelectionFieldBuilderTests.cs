// <copyright file="ItemGroupSelectionFieldBuilderTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Components;

using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameLogic.Raklion;
using MUnique.OpenMU.Web.Shared.ComponentBuilders;

/// <summary>
/// Tests for the <see cref="ItemGroupSelectionFieldBuilder"/> routing.
/// </summary>
[TestFixture]
public class ItemGroupSelectionFieldBuilderTests
{
    private readonly ItemGroupSelectionFieldBuilder _builder = new();

    /// <summary>
    /// The excluded item groups of the death drop configuration get the checkbox list.
    /// </summary>
    [Test]
    public void MatchesExcludedItemGroups()
    {
        var property = typeof(PlayerDropsItemAfterDeathPlugInConfiguration).GetProperty(nameof(PlayerDropsItemAfterDeathPlugInConfiguration.ExcludedItemGroups));

        Assert.That(this._builder.CanBuildComponent(property!), Is.True);
    }

    /// <summary>
    /// Other item group lists keep their generic editor.
    /// </summary>
    [Test]
    public void IgnoresUnrelatedItemGroupLists()
    {
        var property = typeof(UnrelatedConfiguration).GetProperty(nameof(UnrelatedConfiguration.Groups));

        Assert.That(this._builder.CanBuildComponent(property!), Is.False);
    }

    /// <summary>
    /// Other list types keep their generic editor.
    /// </summary>
    [Test]
    public void IgnoresOtherListTypes()
    {
        var property = typeof(RaklionEventDefinition).GetProperty(nameof(RaklionEventDefinition.FullyPushedCharacterClassNumbers));

        Assert.That(this._builder.CanBuildComponent(property!), Is.False);
    }

    private sealed class UnrelatedConfiguration
    {
        public IList<ItemGroups> Groups { get; set; } = new List<ItemGroups>();
    }
}
