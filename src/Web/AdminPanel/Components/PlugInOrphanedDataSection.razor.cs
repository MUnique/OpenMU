// <copyright file="PlugInOrphanedDataSection.razor.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Components;

using Microsoft.AspNetCore.Components;
using MUnique.OpenMU.Web.Shared.Services;

/// <summary>
/// Shows the data and configurations of removed plug-ins and allows deleting them.
/// </summary>
public partial class PlugInOrphanedDataSection
{
    /// <summary>
    /// Gets or sets the plug-in data controller.
    /// </summary>
    [Inject]
    public PlugInDataController Controller { get; set; } = null!;
}
