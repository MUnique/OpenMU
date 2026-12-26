// <copyright file="IPlugInDataSource.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence;

using MUnique.OpenMU.DataModel.Configuration;

/// <summary>
/// Defines the default data of a plug-in which stores configuration rows in the database.
/// </summary>
/// <remarks>
/// A data source is the single place where the default data of its plug-in is defined. The same definition is used to
/// install missing data, to adopt rows of existing databases and to reset the data to its defaults.
/// It owns all default values of the rows it creates, including references to shared core configuration, because the
/// core initialization rules run before the data source and do not visit rows created later. For example, an item
/// definition gets its shared <see cref="MUnique.OpenMU.DataModel.Configuration.Items.ItemDefinition.PriceDefinition"/>
/// from the pricing rules when it is created.
/// The <see cref="PlugInId"/> is the <see cref="Type.GUID"/> of the plug-in which owns the data.
/// </remarks>
public interface IPlugInDataSource
{
    /// <summary>
    /// Gets the identifier of the plug-in which owns the data.
    /// </summary>
    Guid PlugInId { get; }

    /// <summary>
    /// Gets the data version. Increase it when existing installations should get added rows or lose no longer defined
    /// rows by installing again. Install never overwrites values of existing rows; changing default values of existing
    /// rows requires a reset or a versioned data source.
    /// </summary>
    int DataVersion { get; }

    /// <summary>
    /// Gets the plug-in identifiers of data sources which must be installed before this one.
    /// </summary>
    /// <remarks>
    /// Every listed dependency must have a registered data source when this data source is installed. Rows created by
    /// a data source are deleted when its data is removed; adopted rows are kept.
    /// </remarks>
    IEnumerable<Guid> DependsOn => [];

    /// <summary>
    /// Determines whether the data source belongs to the given configuration context, e.g. to a specific game version.
    /// </summary>
    /// <remarks>
    /// Check <see cref="PlugInDataContext.InitializationKey"/> for version-specific data instead of inferring the
    /// version from mutable configuration rows such as maps or monsters.
    /// </remarks>
    /// <param name="context">The context with the game configuration and its resolved initialization key.</param>
    /// <returns><c>true</c> if the data source is applicable; otherwise, <c>false</c>.</returns>
    bool IsApplicable(PlugInDataContext context);

    /// <summary>
    /// Defines the default data through the given scope.
    /// </summary>
    /// <param name="scope">The scope which adopts existing rows, creates missing ones and records ownership.</param>
    ValueTask DefineAsync(IPlugInDataScope scope);
}
