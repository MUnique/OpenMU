// <copyright file="AutoResetConfiguration.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Resets;

/// <summary>
/// Settings for optional automatic reset. Reset costs and rewards stay in the native Reset feature.
/// </summary>
public sealed class AutoResetConfiguration
{
    /// <summary>
    /// Gets or sets a value indicating whether explicitly enrolled offline players may reset.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.AutoResetConfiguration_AllowOffline_Name))]
    public bool AllowOffline { get; set; }

    /// <summary>
    /// Gets or sets the delay in seconds between payment attempts.
    /// </summary>
    [Display(ResourceType = typeof(PlugInResources), Name = nameof(PlugInResources.AutoResetConfiguration_RetrySeconds_Name))]
    public int RetrySeconds { get; set; } = 60;
}
