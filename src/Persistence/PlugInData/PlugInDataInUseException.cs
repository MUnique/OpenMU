// <copyright file="PlugInDataInUseException.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence;

/// <summary>
/// Is thrown when plug-in data cannot be deleted because player data still references it.
/// </summary>
/// <remarks>
/// For example, a player item references an item definition owned by a plug-in. Deleting the definition would remove
/// or corrupt the player item, so ownership cleanup refuses the deletion.
/// </remarks>
public sealed class PlugInDataInUseException : InvalidOperationException
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PlugInDataInUseException"/> class.
    /// </summary>
    /// <param name="plugInId">The plug-in identifier.</param>
    /// <param name="referencingRowCount">The number of persisted rows outside the configuration which reference the data.</param>
    public PlugInDataInUseException(Guid plugInId, int referencingRowCount)
        : base($"The data of plug-in {plugInId} cannot be deleted because {referencingRowCount} persisted row(s) outside the game configuration, for example player items, reference it.")
    {
    }
}
