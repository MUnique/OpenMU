// <copyright file="PlugInDataSection.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Components;

using System.Globalization;
using Microsoft.AspNetCore.Components;
using MUnique.OpenMU.Web.Shared.Services;

/// <summary>
/// Shows the installed and orphaned data of plug-ins and allows resolving it.
/// </summary>
public partial class PlugInDataSection
{
    private bool _isLoading = true;

    /// <summary>
    /// Gets or sets the plug-in data controller.
    /// </summary>
    [Inject]
    public PlugInDataController Controller { get; set; } = null!;

    /// <inheritdoc />
    protected override async Task OnInitializedAsync()
    {
        await base.OnInitializedAsync().ConfigureAwait(true);
        try
        {
            await this.Controller.LoadDataAsync().ConfigureAwait(true);
        }
        finally
        {
            this._isLoading = false;
        }
    }

    private static string FormatRowCounts(IReadOnlyDictionary<string, int> rowCounts)
    {
        return string.Join(", ", rowCounts.OrderBy(pair => pair.Key).Select(pair => $"{pair.Key}: {pair.Value}"));
    }

    private static string FormatTimestamp(DateTime timestamp)
    {
        return timestamp.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
    }
}
