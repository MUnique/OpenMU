// <copyright file="LogSearchPageTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Pages;

using System.IO;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.Web.AdminPanel.Operations;
using MUnique.OpenMU.Web.AdminPanel.Pages;
using MUnique.OpenMU.Web.AdminPanel.Services;
using MUnique.OpenMU.Web.Shared.Components.Toast;
using MUnique.OpenMU.Web.Shared.Services;
using MUnique.OpenMU.Web.Tests.Mcp;

/// <summary>
/// Tests for the <see cref="LogSearch"/> page.
/// </summary>
[TestFixture]
public class LogSearchPageTests
{
    /// <summary>
    /// A failed download is reported, because an unhandled exception would end the circuit of the panel.
    /// </summary>
    [Test]
    public async Task FailedExportIsReportedAsync()
    {
        var toasts = new Mock<IToastService>();
        await using var context = CreateContext(toasts.Object, Path.Combine(Path.GetTempPath(), "openmu-missing"));
        var page = context.Render<LogSearch>();

        // The script module isn't set up, so loading it throws.
        await page.InvokeAsync(() => page.Find("button.btn-secondary").Click()).ConfigureAwait(false);
        await page.WaitForStateAsync(() => toasts.Invocations.Count > 0).ConfigureAwait(false);
        toasts.Verify(service => service.ShowError(It.IsAny<string>()), Times.Once);
        Assert.That(page.Find("button.btn-secondary").HasAttribute("disabled"), Is.False);
    }

    /// <summary>
    /// The first search runs after the first rendering, and the live mode searches in a loop. Blazor doesn't
    /// render the page after these searches on its own, so the page has to request it.
    /// </summary>
    [Test]
    public async Task FirstAndLiveSearchesAreShownAsync()
    {
        var directory = Directory.CreateTempSubdirectory("openmu-log-search-");
        try
        {
            var path = Path.Combine(directory.FullName, "log.txt");
            await File.WriteAllTextAsync(path, CreateLine("First entry")).ConfigureAwait(false);
            await using var context = CreateContext(Mock.Of<IToastService>(), directory.FullName);
            var page = context.Render<LogSearch>();
            await page.WaitForStateAsync(() => page.Markup.Contains("First entry"), TimeSpan.FromSeconds(10)).ConfigureAwait(false);

            await File.AppendAllTextAsync(path, CreateLine("Second entry")).ConfigureAwait(false);
            _ = page.InvokeAsync(() => page.Find("#logLive").Change(true));

            // Without the requested rendering, the entry would only be shown with the next search after three seconds.
            await page.WaitForStateAsync(() => page.Markup.Contains("Second entry"), TimeSpan.FromSeconds(2.5)).ConfigureAwait(false);
        }
        finally
        {
            directory.Delete(true);
        }
    }

    private static string CreateLine(string text) => $"{DateTime.UtcNow.AddSeconds(-5):yyyy-MM-dd HH:mm:ss.fff} +00:00 [Information] {text}\n";

    private static BunitContext CreateContext(IToastService toasts, string logDirectory)
    {
        var context = new BunitContext();
        context.Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        context.Services.AddSingleton(toasts);
        context.Services.AddScoped<NavigationHistory>();
        context.Services.AddSingleton(new LogOperations(
            new LoggingConfigurationService(Path.Combine(Path.GetTempPath(), "openmu-missing.json")),
            new AdminLogAccess { LocalFilesAvailable = true, DirectoryPath = logDirectory },
            AdminOperationTestServices.CreateExecutor()));
        return context;
    }
}
