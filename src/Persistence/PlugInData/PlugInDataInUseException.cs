// <copyright file="PlugInDataInUseException.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence;

/// <summary>
/// Is thrown when plug-in data cannot be deleted because other persisted or configuration data still references it.
/// </summary>
/// <remarks>
/// For example, a player item references an item definition owned by a plug-in, or a stat attribute or account
/// attribute grant references an owned attribute definition. Deleting the definition would remove or corrupt the
/// player data, so ownership cleanup refuses the deletion.
/// </remarks>
public sealed class PlugInDataInUseException : InvalidOperationException
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PlugInDataInUseException"/> class.
    /// </summary>
    /// <param name="plugInId">The plug-in identifier.</param>
    /// <param name="referencingRowCount">The number of persisted rows outside the configuration which reference the data.</param>
    public PlugInDataInUseException(Guid plugInId, int referencingRowCount)
        : this(
            plugInId,
            $"The data of plug-in {plugInId} cannot be deleted because {referencingRowCount} persisted row(s) outside the game configuration, for example player items or attribute values, reference it.")
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="PlugInDataInUseException"/> class.
    /// </summary>
    /// <param name="plugInId">The plug-in identifier.</param>
    /// <param name="referencingPlugInIds">The plug-ins which own configuration rows that reference the data.</param>
    /// <param name="referencingRowCount">The number of referencing configuration rows.</param>
    public PlugInDataInUseException(Guid plugInId, IReadOnlyCollection<Guid> referencingPlugInIds, int referencingRowCount)
        : this(
            plugInId,
            $"The data of plug-in {plugInId} cannot be deleted because {referencingRowCount} configuration row(s) owned by other plug-in(s) reference it: {string.Join(", ", referencingPlugInIds)}.")
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="PlugInDataInUseException"/> class.
    /// </summary>
    /// <param name="plugInId">The plug-in identifier.</param>
    /// <param name="referencingRowCount">The number of referencing configuration rows.</param>
    /// <param name="referenceSource">Describes the source of the referencing configuration rows for the message.</param>
    internal PlugInDataInUseException(Guid plugInId, int referencingRowCount, string referenceSource)
        : this(
            plugInId,
            $"The data of plug-in {plugInId} cannot be deleted because {referencingRowCount} configuration row(s) ({referenceSource}) reference it.")
    {
    }

    private PlugInDataInUseException(Guid plugInId, string message)
        : base(message)
    {
        this.PlugInId = plugInId;
    }

    /// <summary>
    /// Gets the plug-in whose data cannot be deleted.
    /// </summary>
    public Guid PlugInId { get; }
}
