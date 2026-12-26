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
        await using var context = new BunitContext();
        var toasts = new Mock<IToastService>();
        context.Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        context.Services.AddSingleton(toasts.Object);
        context.Services.AddScoped<NavigationHistory>();
        context.Services.AddSingleton(new LogOperations(
            new LoggingConfigurationService(Path.Combine(Path.GetTempPath(), "openmu-missing.json")),
            new AdminLogAccess { LocalFilesAvailable = true, DirectoryPath = Path.Combine(Path.GetTempPath(), "openmu-missing") },
            AdminOperationTestServices.CreateExecutor()));
        var page = context.Render<LogSearch>();

        // The script module isn't set up, so loading it throws.
        await page.InvokeAsync(() => page.Find("button.btn-secondary").Click()).ConfigureAwait(false);
        await page.WaitForStateAsync(() => toasts.Invocations.Count > 0).ConfigureAwait(false);
        toasts.Verify(service => service.ShowError(It.IsAny<string>()), Times.Once);
        Assert.That(page.Find("button.btn-secondary").HasAttribute("disabled"), Is.False);
    }
}
