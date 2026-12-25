// <copyright file="AutoFieldsLayoutTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Components;

using System.ComponentModel.DataAnnotations;
using AngleSharp.Dom;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MUnique.OpenMU.Web.Shared.Components.Form;
using MUnique.OpenMU.Web.Shared.Services;

/// <summary>
/// Tests for the layout of the generated forms, see <see cref="AutoFields"/>.
/// </summary>
[TestFixture]
public class AutoFieldsLayoutTests
{
    private BunitContext _context = null!;

    /// <summary>
    /// Sets up the test context.
    /// </summary>
    [SetUp]
    public void Setup()
    {
        this._context = new BunitContext();
        this._context.JSInterop.Mode = JSRuntimeMode.Loose;
        this._context.Services.AddSingleton<IChangeNotificationService, ChangeNotificationService>();
    }

    /// <summary>
    /// Disposes the test context.
    /// </summary>
    [TearDown]
    public void TearDown() => this._context.Dispose();

    /// <summary>
    /// Fields without a group come first and without a heading, then each group once, with its fields in their order.
    /// </summary>
    [Test]
    public void GroupsFieldsByGroupName()
    {
        var form = this.RenderForm();

        var ungrouped = form.Find(".auto-form > .auto-fields");
        Assert.That(GetFieldNames(ungrouped).Take(2), Is.EqualTo(new[] { nameof(TestModel.Text), nameof(TestModel.Number) }));

        var groups = form.FindAll("fieldset");
        Assert.That(groups.Select(g => g.QuerySelector("legend")!.TextContent), Is.EqualTo(new[] { "Group B", "Group A" }));
        Assert.That(GetFieldNames(groups[0]), Is.EqualTo(new[] { nameof(TestModel.FirstOfB), nameof(TestModel.SecondOfB) }));
        Assert.That(GetFieldNames(groups[1]), Is.EqualTo(new[] { nameof(TestModel.OnlyOfA) }));
    }

    /// <summary>
    /// Tables use the full width and follow after the fields which are shown side by side.
    /// </summary>
    [Test]
    public void ShowsTablesInFullWidthAfterSimpleFields()
    {
        var form = this.RenderForm();

        var fields = form.Find(".auto-form > .auto-fields").Children;

        Assert.That(fields.Select(f => f.ClassList.Contains("auto-fields__full")), Is.EqualTo(new[] { false, false, true }));
        Assert.That(fields[2].QuerySelector("table"), Is.Not.Null);
    }

    /// <summary>
    /// A formula uses the full width, but stays at its place before the other fields.
    /// </summary>
    [Test]
    public void ShowsFormulaInFullWidth()
    {
        var form = this._context.Render<AutoForm<FormulaModel>>(p => p.Add(f => f.Model, new FormulaModel()));

        var fields = form.Find(".auto-fields").Children;

        Assert.That(GetFieldNames(form.Find(".auto-fields")), Is.EqualTo(new[] { nameof(FormulaModel.TestFormula), nameof(FormulaModel.Number) }));
        Assert.That(fields[0].ClassList.Contains("auto-fields__full"), Is.True);
    }

    /// <summary>
    /// A group without any field which matches the search isn't shown.
    /// </summary>
    [Test]
    public void HidesGroupsWithoutMatchingFields()
    {
        var form = this.RenderForm(nameof(TestModel.OnlyOfA));

        Assert.That(form.FindAll("legend").Select(l => l.TextContent), Is.EqualTo(new[] { "Group A" }));
    }

    /// <summary>
    /// Filtering keeps the components of the remaining fields, and with them their state, e.g. an invalid input.
    /// </summary>
    [Test]
    public void KeepsFieldsWhenOthersAreFilteredOut()
    {
        var form = this.RenderForm();
        var field = form.FindComponents<NumberField<int>>().Single(f => f.Instance.ValueExpression!.ToString().Contains(nameof(TestModel.SecondOfB))).Instance;

        form.Render(p => p.Add(f => f.SearchTerm, nameof(TestModel.SecondOfB)));

        Assert.That(form.FindComponent<NumberField<int>>().Instance, Is.SameAs(field));
    }

    private static string[] GetFieldNames(IElement parent) => parent.QuerySelectorAll("input[id]").Select(i => i.Id!).ToArray();

    private IRenderedComponent<AutoForm<TestModel>> RenderForm(string? searchTerm = null)
        => this._context.Render<AutoForm<TestModel>>(p => p
            .Add(f => f.Model, new TestModel())
            .Add(f => f.SearchTerm, searchTerm));

    /// <summary>
    /// A model with a formula.
    /// </summary>
    public class FormulaModel
    {
        /// <summary>Gets or sets a number.</summary>
        public int Number { get; set; }

        /// <summary>Gets or sets a formula.</summary>
        public string TestFormula { get; set; } = string.Empty;
    }

    /// <summary>
    /// A model with groups and a table.
    /// </summary>
    public class TestModel
    {
        /// <summary>Gets or sets the first field of group B.</summary>
        [Display(GroupName = "Group B", Order = 1)]
        public int FirstOfB { get; set; }

        /// <summary>Gets or sets the only field of group A.</summary>
        [Display(GroupName = "Group A", Order = 2)]
        public int OnlyOfA { get; set; }

        /// <summary>Gets or sets the second field of group B.</summary>
        [Display(GroupName = "Group B", Order = 3)]
        public int SecondOfB { get; set; }

        /// <summary>Gets or sets a table.</summary>
        public IList<int> Table { get; set; } = [1, 2];

        /// <summary>Gets or sets a number.</summary>
        public int Number { get; set; }

        /// <summary>Gets or sets a text.</summary>
        public string Text { get; set; } = string.Empty;
    }
}
