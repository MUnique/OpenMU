// <copyright file="TranslationCoverageTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Localization;

using System.Collections;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Reflection;
using System.Resources;
using System.Text.RegularExpressions;
using Bunit;
using Microsoft.AspNetCore.Components.QuickGrid;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.Web.Shared.Components;
using MUnique.OpenMU.Web.Shared.Components.Form;
using MUnique.OpenMU.Web.Shared.Services;

/// <summary>Verifies plugin metadata and the shared controls which previously fell back to English.</summary>
/// <remarks>
/// The resource sets must not be disposed: they belong to the resource managers, whose texts couldn't be read anymore by the tests which run later.
/// </remarks>
[TestFixture]
[NonParallelizable]
public class TranslationCoverageTests
{
    /// <summary>Checks format arguments of existing translations, allowing English fallback.</summary>
    /// <param name="culture">The culture of the translations.</param>
    [TestCase("zh-CN")]
    [TestCase("de")]
    public void ExistingResourcesMatchNeutralPlaceholders(string culture)
    {
        var sets = new (Type Anchor, string Resource)[]
        {
            (typeof(MUnique.OpenMU.DataModel.Configuration.GameConfiguration), "ModelResources"),
            (typeof(MUnique.OpenMU.DataModel.Configuration.GameConfiguration), "Resources"),
            (typeof(MUnique.OpenMU.Interfaces.LocalizedString), "ModelResources"),
            (typeof(MaximumConnectionsPerIpPlugInConfiguration), "ModelResources"),
            (typeof(MaximumConnectionsPerIpPlugInConfiguration), "PlugInResources"),
            (typeof(MUnique.OpenMU.GameServer.GameServer), "PlugInResources"),
            (typeof(MUnique.OpenMU.Network.IpResolverType), "Resources"),
            (typeof(MUnique.OpenMU.Network.IpResolverType), "PlugInResources"),
            (typeof(MUnique.OpenMU.Persistence.Initialization.DataInitializationBase), "PlugInResources"),
            (typeof(MUnique.OpenMU.Web.AdminPanel.Auth.RoleCaption), "Resources"),
            (typeof(FieldCaption), "Resources"),
            (typeof(FieldCaption), "PlugInPointResources"),
        };
        foreach (var (anchor, resource) in sets)
        {
            var assembly = anchor.Assembly;
            var name = $"{assembly.GetName().Name}.Properties.{resource}";
            var manager = new ResourceManager(name, assembly);
            var neutral = manager.GetResourceSet(CultureInfo.InvariantCulture, true, false)!;
            var translated = manager.GetResourceSet(CultureInfo.GetCultureInfo(culture), true, false)!;
            Assert.That(translated, Is.Not.Null, name);
            AssertExistingTranslations(neutral, translated, name);
        }
    }

    /// <summary>Checks format arguments of the German player messages, which are formatted with game data.</summary>
    [Test]
    public void GermanPlayerMessagesMatchNeutralPlaceholders()
    {
        var manager = MUnique.OpenMU.GameLogic.Properties.PlayerMessage.ResourceManager;
        var neutral = manager.GetResourceSet(CultureInfo.InvariantCulture, true, false)!;
        var german = manager.GetResourceSet(CultureInfo.GetCultureInfo("de"), true, false)!;
        Assert.That(german, Is.Not.Null, manager.BaseName);
        AssertExistingTranslations(neutral, german, manager.BaseName);
    }

    /// <summary>Checks that the player messages of a culture are complete and keep the format arguments of the neutral resources.</summary>
    /// <param name="culture">The culture of the translations.</param>
    [TestCase("pt")]
    [TestCase("es")]
    public void PlayerMessagesAreCompleteAndMatchNeutralPlaceholders(string culture)
    {
        // A separate manager, so that disposing the sets doesn't affect the shared one.
        var manager = new ResourceManager(typeof(MUnique.OpenMU.GameLogic.Properties.PlayerMessage));
        var neutral = manager.GetResourceSet(CultureInfo.InvariantCulture, true, false)!;
        var translated = manager.GetResourceSet(CultureInfo.GetCultureInfo(culture), true, false)!;
        Assert.That(translated, Is.Not.Null, manager.BaseName);
        AssertExistingTranslations(neutral, translated, manager.BaseName);
        var missing = neutral.Cast<DictionaryEntry>()
            .Where(entry => entry.Value is string)
            .Select(entry => (string)entry.Key)
            .Where(key => translated.GetString(key) is null)
            .ToList();
        Assert.That(missing, Is.Empty, $"{manager.BaseName}.{culture}");
    }

    /// <summary>Checks that the player messages are resolved in the culture of the player.</summary>
    /// <param name="culture">The culture of the player.</param>
    /// <param name="expected">The expected message.</param>
    [TestCase("pt", "O MU Helper requer 1000 zen.")]
    [TestCase("es", "El MU Helper requiere 1000 zen.")]
    public void PlayerMessageIsResolvedInCulture(string culture, string expected)
    {
        var format = MUnique.OpenMU.GameLogic.Properties.PlayerMessage.ResourceManager.GetString(nameof(MUnique.OpenMU.GameLogic.Properties.PlayerMessage.MuHelperRequiresMoney), CultureInfo.GetCultureInfo(culture));
        Assert.That(string.Format(CultureInfo.InvariantCulture, format!, 1000), Is.EqualTo(expected));
    }

    /// <summary>A new English-only key remains usable without requiring a Chinese translation.</summary>
    [Test]
    public void MissingChineseKeyFallsBackToEnglish()
    {
        var manager = new ResourceManager("MUnique.OpenMU.Web.Tests.Localization.FallbackResources", typeof(TranslationCoverageTests).Assembly);
        var culture = CultureInfo.GetCultureInfo("zh-CN");
        var neutral = manager.GetResourceSet(CultureInfo.InvariantCulture, true, false)!;
        var chinese = manager.GetResourceSet(culture, true, false)!;
        AssertExistingTranslations(neutral, chinese, manager.BaseName);
        Assert.That(chinese.GetString("EnglishOnly"), Is.Null);
        Assert.That(manager.GetString("EnglishOnly", culture), Is.EqualTo("New English text {0}"));
        Assert.That(manager.GetString("Translated", culture), Is.EqualTo("中文 {0}"));
    }

    /// <summary>Ensures all built-in display attributes resolve valid resource properties.</summary>
    [Test]
    public void BuiltInPluginDisplayResourcesResolveInAllLanguages()
    {
        var assemblies = new[]
        {
            typeof(MaximumConnectionsPerIpPlugInConfiguration).Assembly,
            typeof(MUnique.OpenMU.GameServer.GameServer).Assembly,
            typeof(MUnique.OpenMU.Network.IpResolverType).Assembly,
            typeof(MUnique.OpenMU.Persistence.Initialization.DataInitializationBase).Assembly,
        };
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            foreach (var language in new[] { "en", "zh-CN", "de" })
            {
                CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
                foreach (var type in assemblies.SelectMany(assembly => assembly.GetTypes()))
                {
                    foreach (var member in new MemberInfo[] { type }.Concat(type.GetProperties()))
                    {
                        if (member.GetCustomAttribute<DisplayAttribute>() is not { } display)
                        {
                            continue;
                        }

                        Assert.DoesNotThrow(() => display.GetName(), $"{language}: {type.FullName}.{member.Name} name");
                        Assert.DoesNotThrow(() => display.GetDescription(), $"{language}: {type.FullName}.{member.Name} description");
                    }
                }
            }
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    /// <summary>Checks actual paging and refreshes when the total changes, without replacing pagination state.</summary>
    [Test]
    public async Task ChineseGridPagerUsesTheOriginalGridStateAsync()
    {
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("zh-CN");
            using var context = new BunitContext();
            var state = new PaginationState { ItemsPerPage = 10 };
            context.JSInterop.Mode = JSRuntimeMode.Loose;
            var items = Enumerable.Range(1, 21).ToList();
            var grid = context.Render<QuickGrid<int>>(parameters => parameters
                .Add(p => p.Items, items.AsQueryable())
                .Add(p => p.Pagination, state));
            var component = context.Render<GridPager>(parameters => parameters.Add(p => p.State, state));
            Assert.That(component.Find("nav").GetAttribute("aria-label"), Is.EqualTo("导航"));
            Assert.That(component.FindAll("button.page-link").Select(b => b.TextContent), Is.EqualTo(new[] { "«", "1", "2", "3", "»" }));

            component.Find("button[aria-label='下一页']").Click();
            Assert.That(state.CurrentPageIndex, Is.EqualTo(1));
            component.WaitForAssertion(() => Assert.That(component.Find("li.active").TextContent, Is.EqualTo("2")));

            component.FindAll("button.page-link").Single(b => b.TextContent == "3").Click();
            Assert.That(state.CurrentPageIndex, Is.EqualTo(2));
            component.WaitForAssertion(() => Assert.That(component.Find("button[aria-label='下一页']").HasAttribute("disabled"), Is.True));

            component.FindAll("button.page-link").Single(b => b.TextContent == "1").Click();
            Assert.That(state.CurrentPageIndex, Is.EqualTo(0));
            items.Clear();
            await grid.InvokeAsync(() => grid.Instance.RefreshDataAsync());
            component.WaitForAssertion(() => Assert.That(component.FindAll("button.page-link").Select(b => b.TextContent), Is.EqualTo(new[] { "«", "1", "»" })));
            Assert.That(component.Find("button[aria-label='上一页']").HasAttribute("disabled"), Is.True);
            Assert.That(component.Find("button[aria-label='下一页']").HasAttribute("disabled"), Is.True);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    /// <summary>Checks localized validation labels and extension point names without changing identifiers.</summary>
    [Test]
    public void MetadataCaptionsUseChineseResources()
    {
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("zh-CN");
            var model = new MaximumConnectionsPerIpPlugInConfiguration();
            Assert.That(FieldCaption.Get(new(model, nameof(model.MaximumConnectionsPerIp))), Is.EqualTo("每个 IP 的最大同时连接数"));
            Assert.That(PlugInPointCaption.Get("Periodic Tasks"), Is.EqualTo("定时任务"));
            Assert.That(PlugInPointCaption.Get("External plugin"), Is.EqualTo("External plugin"));
            Assert.That(MUnique.OpenMU.Web.AdminPanel.Auth.RoleCaption.Get("Administrator,Viewer"), Is.EqualTo("管理员, 只读用户"));
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    private static void AssertExistingTranslations(ResourceSet neutral, ResourceSet translations, string name)
    {
        // Missing translated keys intentionally use ResourceManager's normal English fallback.
        foreach (DictionaryEntry entry in neutral)
        {
            var key = (string)entry.Key;
            var original = (string)entry.Value!;
            var translated = translations.GetString(key);
            if (translated is null)
            {
                continue;
            }

            if (original.Length > 0)
            {
                Assert.That(translated, Is.Not.Empty, $"{name}.{key}");
            }

            var originalArguments = Regex.Matches(original, @"\{[^{}]+\}").Select(match => match.Value);
            var translatedArguments = Regex.Matches(translated, @"\{[^{}]+\}").Select(match => match.Value);
            Assert.That(translatedArguments, Is.EquivalentTo(originalArguments), $"{name}.{key}");
        }
    }
}
