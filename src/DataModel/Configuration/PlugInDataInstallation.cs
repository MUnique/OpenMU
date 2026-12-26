// <copyright file="PlugInDataInstallation.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.DataModel.Configuration;

/// <summary>
/// Describes the installed data version of a data-owning plug-in.
/// </summary>
/// <remarks>
/// The entry stays in the database when the plug-in code is removed, so the admin can still see and delete the data.
/// </remarks>
public class PlugInDataInstallation
{
    /// <summary>
    /// Gets or sets the identifier of the plug-in which owns the data. It is the <see cref="Type.GUID"/> of the plug-in.
    /// </summary>
    public Guid PlugInId { get; set; }

    /// <summary>
    /// Gets or sets the installed data version of the plug-in.
    /// </summary>
    public int DataVersion { get; set; }

    /// <summary>
    /// Gets or sets the date and time when the data was installed or updated.
    /// </summary>
    public DateTime InstalledAt { get; set; }

    /// <summary>
    /// Gets or sets the name of the plug-in at the time of the installation, for display after the plug-in code is gone.
    /// </summary>
    public string Name { get; set; } = string.Empty;
}
