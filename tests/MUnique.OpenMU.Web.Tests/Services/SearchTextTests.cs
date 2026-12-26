// <copyright file="SearchTextTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Services;

using MUnique.OpenMU.Persistence.Search;

/// <summary>
/// Tests of the <see cref="SearchText"/>.
/// </summary>
[TestFixture]
public class SearchTextTests
{
    /// <summary>
    /// The case and accents of a text are ignored, but other scripts are kept.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="expected">The expected text.</param>
    [TestCase(null, "")]
    [TestCase("Jewel", "jewel")]
    [TestCase("\u00C9lan", "elan")]
    [TestCase("E\u0301lan", "elan")]
    [TestCase("M\u00FCll\u00C9r", "muller")]
    [TestCase("\u5F20\u4E09", "\u5F20\u4E09")]
    public void IgnoresCaseAndAccents(string? text, string expected) => Assert.That(SearchText.Fold(text), Is.EqualTo(expected));
}
