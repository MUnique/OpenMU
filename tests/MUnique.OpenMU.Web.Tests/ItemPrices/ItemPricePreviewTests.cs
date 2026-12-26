// <copyright file="ItemPricePreviewTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.ItemPrices;

using System.Globalization;
using System.Threading;
using Bunit;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Web.AdminPanel.Components.ItemPrices;
using MUnique.OpenMU.Web.AdminPanel.Pages;
using MUnique.OpenMU.Web.Shared.Components.Modal;
using MUnique.OpenMU.Web.Shared.Components.Toast;
using MUnique.OpenMU.Web.Shared.Services;
using MUnique.OpenMU.Web.Tests.AdminAuth;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// Tests for the <see cref="ItemPricePreview"/> on the edit page of a price definition.
/// </summary>
/// <remarks>
/// The page loads its data on another thread. When the renderer is still busy with that, an event is only queued,
/// so assertions after an event have to wait for its effect.
/// </remarks>
[TestFixture]
[NonParallelizable]
public class ItemPricePreviewTests
{
    private const string FormulaField = "#" + nameof(ItemPriceDefinition.BasePriceFormula);

    private BunitContext _context = null!;
    private CultureInfo _previousCulture = null!;
    private CultureInfo _previousUiCulture = null!;
    private BasicModel.GameConfiguration _configuration = null!;
    private BasicModel.ItemPriceDefinition _priceDefinition = null!;

    /// <summary>
    /// Sets up the edit page with one price definition.
    /// </summary>
    [SetUp]
    public void Setup()
    {
        this._previousCulture = CultureInfo.CurrentCulture;
        this._previousUiCulture = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en");
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en");

        this._configuration = new BasicModel.GameConfiguration();
        this._priceDefinition = new BasicModel.ItemPriceDefinition
        {
            Id = Guid.NewGuid(),
            Name = "Test price",
            BasePriceFormula = "(level + 1) * 3000",
            Modifiers = ItemPriceModifiers.All,
        };
        this._configuration.ItemPriceDefinitions.Add(this._priceDefinition);

        var persistenceContext = new Mock<IContext>();
        persistenceContext.Setup(c => c.IsSupporting(It.IsAny<Type>())).Returns(true);
        var dataSource = new Mock<IDataSource<GameConfiguration>>();
        dataSource.Setup(s => s.IsSupporting(typeof(ItemPriceDefinition))).Returns(true);
        dataSource.Setup(s => s.GetContextAsync(It.IsAny<CancellationToken>())).ReturnsAsync(persistenceContext.Object);
        dataSource.Setup(s => s.GetOwnerAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(this._configuration);
        dataSource.Setup(s => s.Get(this._priceDefinition.Id)).Returns(this._priceDefinition);

        this._context = new BunitContext();
        this._context.JSInterop.Mode = JSRuntimeMode.Loose;
        this._context.Services.Configure<RequestLocalizationOptions>(options => options.AddSupportedUICultures("en"));
        this._context.Services.AddSingleton(dataSource.Object);
        this._context.Services.AddSingleton(Mock.Of<IPersistenceContextProvider>());
        this._context.Services.AddSingleton(Mock.Of<IModalService>());
        this._context.Services.AddSingleton(Mock.Of<IToastService>());
        this._context.Services.AddSingleton<LoadingOverlayService>();
        this._context.Services.AddSingleton<NavigationHistory>();
        this._context.Services.AddSingleton<IChangeNotificationService, ChangeNotificationService>();
        this._context.AddAdministratorAuthorization();
    }

    /// <summary>
    /// Restores the culture and disposes the test context.
    /// </summary>
    [TearDown]
    public void TearDown()
    {
        this._context.Dispose();
        CultureInfo.CurrentCulture = this._previousCulture;
        CultureInfo.CurrentUICulture = this._previousUiCulture;
    }

    /// <summary>
    /// The preview shows the prices of every level and where they come from.
    /// </summary>
    [Test]
    public void ShowsPricePerLevelAndItsSource()
    {
        this.AddItem("Test item", maximumLevel: 2);
        this.AddFixedPrice(1, 900);

        var page = this.RenderPage();

        Assert.That(GetRows(page), Is.EqualTo(new[]
        {
            "+0|3,000|1,000|Formula",
            "+1|900|300|Fixed price",
            "+2|9,000|3,000|Formula",
        }));
    }

    /// <summary>
    /// An unsaved change of the formula is visible in the preview.
    /// </summary>
    [Test]
    public void FollowsUnsavedFormula()
    {
        this.AddItem("Test item");
        var page = this.RenderPage();

        page.Find(FormulaField).Change("6000");
        page.WaitForAssertion(() => Assert.That(GetRows(page), Is.EqualTo(new[] { "+0|6,000|2,000|Formula" })));

        page.Find(FormulaField).Change(string.Empty);
        page.WaitForAssertion(() => Assert.That(GetRows(page).Single(), Does.EndWith("|Equipment price")));
    }

    /// <summary>
    /// A formula which can't be calculated is reported instead of breaking the page.
    /// </summary>
    [Test]
    public void ReportsInvalidFormula()
    {
        this.AddItem("Test item");
        var page = this.RenderPage();

        page.Find(FormulaField).Change("level +* 3");

        page.WaitForAssertion(() => Assert.That(page.FindAll(".item-price-preview .alert-warning"), Has.Count.EqualTo(1)));
        page.WaitForAssertion(() => Assert.That(GetRows(page), Is.EqualTo(new[] { "+0|–|–|Formula" })));
    }

    /// <summary>
    /// The server refuses purchases for a negative price or one above the maximum money, so it isn't shown as a price.
    /// </summary>
    /// <param name="formula">The formula.</param>
    [TestCase("0 - 6000")]
    [TestCase("2200000000")]
    public void ShowsRefusedPurchase(string formula)
    {
        this.AddItem("Test item");
        this._priceDefinition.BasePriceFormula = formula;

        var page = this.RenderPage();

        Assert.That(GetRows(page).Single(), Does.StartWith("+0|Purchase refused|"));
    }

    /// <summary>
    /// A wearable item with a higher maximum level than supported doesn't break the page.
    /// </summary>
    [Test]
    public void LimitsLevelsToSupportedOnes()
    {
        this.AddItem("Test item", maximumLevel: 20).ItemSlot = new BasicModel.ItemSlotType();

        var page = this.RenderPage();

        Assert.That(GetRows(page), Has.Length.EqualTo(16));
    }

    /// <summary>
    /// The formula field names the levels which ignore it, and the hint disappears with the last fixed price.
    /// </summary>
    [Test]
    public void HintsAtFixedPricesWhichOverrideTheFormula()
    {
        this.AddItem("Test item", maximumLevel: 3);
        this.AddFixedPrice(3, 900);
        var page = this.RenderPage();
        Assert.That(GetFormulaHint(page), Does.EndWith(": +3"));

        page.FindAll("button.btn-danger").Single().Click();

        page.WaitForAssertion(() =>
        {
            Assert.That(GetFormulaHint(page), Is.Null);
            Assert.That(GetRows(page)[3], Is.EqualTo("+3|12,000|4,000|Formula"));
        });
    }

    /// <summary>
    /// The price per piece starts with one piece and follows the entered quantity, which is limited to a full stack.
    /// </summary>
    [Test]
    public void ScalesByQuantity()
    {
        this._priceDefinition.QuantityScaling = ItemPriceQuantityScaling.PerPiece;
        this.AddItem("Potion", durability: 5);
        var page = this.RenderPage();
        Assert.That(GetRows(page).Single(), Does.StartWith("+0|3,000|"));

        page.Find("#price-preview-quantity").Change("2");
        page.WaitForAssertion(() => Assert.That(GetRows(page).Single(), Does.StartWith("+0|6,000|")));

        page.Find("#price-preview-quantity").Change("99");
        page.WaitForAssertion(() => Assert.That(GetRows(page).Single(), Does.StartWith("+0|15,000|")));
    }

    /// <summary>
    /// Only the items which use the price definition can be selected.
    /// </summary>
    [Test]
    public void OffersItemsOfThePriceDefinition()
    {
        this.AddItem("B item", value: 2);
        this.AddItem("A item", value: 1);
        this.AddItem("Other item").PriceDefinition = null;
        this._priceDefinition.BasePriceFormula = "value * 100";
        var page = this.RenderPage();
        Assert.That(page.FindAll("#price-preview-item option").Select(o => o.TextContent), Is.EqualTo(new[] { "A item", "B item" }));

        page.Find("#price-preview-item").Change(page.FindAll("#price-preview-item option")[1].GetAttribute("value"));

        page.WaitForAssertion(() => Assert.That(GetRows(page).Single(), Does.StartWith("+0|200|")));
    }

    /// <summary>
    /// The note about the client is shown even if there is no item to calculate a price for.
    /// </summary>
    [Test]
    public void ShowsClientNoteWithoutItems()
    {
        var page = this.RenderPage();

        Assert.That(page.FindAll(".item-price-preview .alert-info"), Has.Count.EqualTo(1));
        Assert.That(page.FindAll(".item-price-preview table"), Is.Empty);
    }

    private static string[] GetRows(IRenderedComponent<EditConfig> page)
        => page.FindAll(".item-price-preview tbody tr")
            .Select(row => string.Join('|', row.Children.Select(cell => cell.TextContent.Trim())))
            .ToArray();

    private static string? GetFormulaHint(IRenderedComponent<EditConfig> page)
        => page.Find(FormulaField).ParentElement!.QuerySelector(".form-text")?.TextContent.Trim();

    private IRenderedComponent<EditConfig> RenderPage()
    {
        var page = this._context.Render<EditConfig>(p => p
            .Add(e => e.TypeString, typeof(ItemPriceDefinition).FullName!)
            .Add(e => e.Id, this._priceDefinition.Id));
        page.WaitForElement(".item-price-preview");
        return page;
    }

    private ItemDefinition AddItem(string name, byte maximumLevel = 0, byte durability = 1, int value = 0)
    {
        var item = new BasicModel.ItemDefinition
        {
            Id = Guid.NewGuid(),
            Name = name,
            MaximumItemLevel = maximumLevel,
            Durability = durability,
            Value = value,
            PriceDefinition = this._priceDefinition,
        };
        this._configuration.Items.Add(item);
        return item;
    }

    private void AddFixedPrice(int level, long price)
        => this._priceDefinition.PricePerLevel.Add(new BasicModel.ItemLevelPrice { Id = Guid.NewGuid(), Level = level, Price = price });
}
