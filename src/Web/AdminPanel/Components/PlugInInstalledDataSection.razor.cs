// <copyright file="PlugInInstalledDataSection.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Components;

using Microsoft.AspNetCore.Components;
using MUnique.OpenMU.Web.Shared.Services;

/// <summary>
/// Shows the data installed by plugins and allows resetting it.
/// </summary>
public partial class PlugInInstalledDataSection
{
    /// <summary>
    /// Gets or sets the plugin data controller.
    /// </summary>
    [Inject]
    public PlugInDataController Controller { get; set; } = null!;
}
