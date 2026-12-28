// <copyright file="ItemGroupSelectionFieldTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Components;

using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.Web.Shared.Components.Form;
using MUnique.OpenMU.Web.Shared.Services;
using System.Linq.Expressions;
using System.Text.RegularExpressions;

/// <summary>
/// Tests for the <see cref="ItemGroupSelectionField"/> component.
/// </summary>
[TestFixture]
public class ItemGroupSelectionFieldTests
{
    private BunitContext _context = null!;

    /// <summary>
    /// Wires the component services.
    /// </summary>
    [SetUp]
    public void SetUp()
    {
        this._context = new BunitContext();
        this._context.Services.AddSingleton<IChangeNotificationService, ChangeNotificationService>();
        this._context.Services.AddLogging();
    }

    /// <summary>
    /// Releases the renderer.
    /// </summary>
    [TearDown]
    public void TearDown() => this._context.Dispose();

    /// <summary>
    /// Every selectable item group renders as a checkbox with its readable caption, without the weapon marker.
    /// </summary>
    [Test]
    public void Groups_RenderAsLabeledCheckboxesWithCaptions()
    {
        var component = this.RenderField(new SelectionModel());

        component.WaitForAssertion(() => Assert.That(component.FindAll("input[type='checkbox']"), Has.Count.EqualTo(16)));
        var labels = component.FindAll(".form-check-label")
            .Select(label => Regex.Replace(label.TextContent, @"\s+", " ").Trim());
        Assert.That(labels, Is.EquivalentTo(new[]
        {
            "Swords", "Axes", "Scepters", "Spears", "Bows", "Staffs", "Shields", "Helms", "Armor", "Pants", "Gloves", "Boots",
            "Orbs, wings and capes",
            "Miscellaneous 1 (pets, jewelry and capes)",
            "Miscellaneous 2 (potions and jewels)",
            "Scrolls",
        }));
        Assert.That(labels, Does.Not.Contain("Weapon"));
    }

    /// <summary>
    /// Selected groups render checked, the others unchecked.
    /// </summary>
    [Test]
    public void SelectedGroups_RenderChecked()
    {
        var component = this.RenderField(new SelectionModel { Selection = new List<ItemGroups> { ItemGroups.Orbs, ItemGroups.Scrolls } });

        component.WaitForAssertion(() => Assert.That(component.FindAll("input[type='checkbox']"), Has.Count.EqualTo(16)));
        var checkboxes = component.FindAll("input[type='checkbox']");
        Assert.That(checkboxes[12].HasAttribute("checked"), Is.True);
        Assert.That(checkboxes[15].HasAttribute("checked"), Is.True);
        Assert.That(checkboxes[0].HasAttribute("checked"), Is.False);
    }

    /// <summary>
    /// Toggling a checkbox adds or removes the group and keeps the selection sorted.
    /// </summary>
    [Test]
    public void TogglingCheckbox_UpdatesSelection()
    {
        var model = new SelectionModel { Selection = new List<ItemGroups> { ItemGroups.Scrolls } };
        var component = this.RenderField(model);

        component.WaitForAssertion(() => Assert.That(component.FindAll("input[type='checkbox']"), Has.Count.EqualTo(16)));
        component.FindAll("input[type='checkbox']")[12].Change(true);
        Assert.That(model.Selection, Is.EqualTo(new[] { ItemGroups.Orbs, ItemGroups.Scrolls }));

        component.FindAll("input[type='checkbox']")[15].Change(false);
        Assert.That(model.Selection, Is.EqualTo(new[] { ItemGroups.Orbs }));
    }

    private IRenderedComponent<EditForm> RenderField(SelectionModel model)
    {
        return this._context.Render<EditForm>(parameters => parameters
            .Add(form => form.Model, model)
            .Add(form => form.ChildContent, (RenderFragment<EditContext>)(_ => builder =>
            {
                builder.OpenComponent<ItemGroupSelectionField>(0);
                builder.AddAttribute(1, nameof(ItemGroupSelectionField.Value), model.Selection);
                builder.AddAttribute(2, nameof(ItemGroupSelectionField.ValueExpression), (Expression<Func<IList<ItemGroups>>>)(() => model.Selection));
                builder.AddAttribute(3, nameof(ItemGroupSelectionField.ValueChanged), EventCallback.Factory.Create<IList<ItemGroups>>(this, value => model.Selection = value));
                builder.CloseComponent();
            })));
    }

    /// <summary>
    /// A form model which holds the edited item group selection.
    /// </summary>
    private sealed class SelectionModel
    {
        /// <summary>
        /// Gets or sets the selected item groups.
        /// </summary>
        public IList<ItemGroups> Selection { get; set; } = new List<ItemGroups>();
    }
}
