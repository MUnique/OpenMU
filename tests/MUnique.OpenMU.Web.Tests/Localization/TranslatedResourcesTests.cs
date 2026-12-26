// <copyright file="TranslatedResourcesTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Localization;

using System.Collections;
using System.Globalization;
using System.Resources;
using System.Text.RegularExpressions;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.Interfaces;

/// <summary>Tests the translations of the texts of the admin panel.</summary>
/// <typeparam name="TResources">The type of the resources.</typeparam>
[TestFixture(typeof(MUnique.OpenMU.Web.AdminPanel.Properties.Resources))]
[TestFixture(typeof(MUnique.OpenMU.Web.Shared.Properties.Resources))]
[TestFixture(typeof(MUnique.OpenMU.Web.Map.Properties.Resources))]
public class TranslatedResourcesTests<TResources>
{
    /// <summary>A translation belongs to an existing text, and has the same placeholders and tags.</summary>
    [Test]
    public void TranslationsFitToTheirTexts()
    {
        var manager = new ResourceManager(typeof(TResources));
        var texts = GetTexts(manager, CultureInfo.InvariantCulture);
        Assert.Multiple(() =>
        {
            foreach (var culture in CultureHelper.GetAvailableCultures<TResources>().Where(culture => culture.Name != LocalizedString.NeutralLanguageCode))
            {
                foreach (var (key, translation) in GetTexts(manager, culture))
                {
                    Assert.That(texts, Does.ContainKey(key), $"{culture.Name}: {key}");
                    Assert.That(GetFixedParts(translation), Is.EqualTo(GetFixedParts(texts.GetValueOrDefault(key, string.Empty))), $"{culture.Name}: {key}");
                }
            }
        });
    }

    /// <summary>The Spanish texts are available, so the language selector offers them.</summary>
    [Test]
    public void SpanishIsAvailable()
    {
        Assert.That(CultureHelper.GetAvailableCultures<TResources>().Select(culture => culture.Name), Does.Contain("es"));
    }

    private static Dictionary<string, string> GetTexts(ResourceManager manager, CultureInfo culture)
        => manager.GetResourceSet(culture, true, false)!.Cast<DictionaryEntry>().ToDictionary(entry => (string)entry.Key, entry => (string)entry.Value!);

    private static List<string> GetFixedParts(string text)
        => Regex.Matches(text, @"\{\d[^}]*\}|</?[a-z]+>").Select(match => match.Value).Distinct().Order(StringComparer.Ordinal).ToList();
}
