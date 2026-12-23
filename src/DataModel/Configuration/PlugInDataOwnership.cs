// <copyright file="PlugInDataOwnership.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.DataModel.Configuration;

/// <summary>
/// Records that a data-owning plug-in created or adopted a configuration row.
/// </summary>
/// <remarks>
/// The registry is independent of the plug-in code, so the rows of a removed plug-in can still be listed and deleted.
/// </remarks>
public class PlugInDataOwnership
{
    /// <summary>
    /// Gets or sets the identifier of the plug-in which owns the row.
    /// </summary>
    public Guid PlugInId { get; set; }

    /// <summary>
    /// Gets or sets the stable logical key of the row within its plug-in.
    /// </summary>
    public string LogicalKey { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the full name of the runtime entity type of the row.
    /// </summary>
    public string EntityType { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the identifier of the row.
    /// </summary>
    public Guid EntityId { get; set; }

    /// <summary>
    /// Gets or sets the sequence in which the row was created. Dependents have a higher sequence than their owners.
    /// </summary>
    public int CreationSequence { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the row already existed when the plug-in adopted it.
    /// Adopted rows are released but not deleted when the plug-in data is removed.
    /// </summary>
    public bool IsAdopted { get; set; }
}
