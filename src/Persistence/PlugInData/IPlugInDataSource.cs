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
    /// Gets the data version. Increase it when the default data changes in a way which existing installations should get
    /// by installing again (without overwriting values).
    /// </summary>
    int DataVersion { get; }

    /// <summary>
    /// Gets the plug-in identifiers of data sources which must be installed before this one.
    /// </summary>
    IEnumerable<Guid> DependsOn => [];

    /// <summary>
    /// Determines whether the data source belongs to the given configuration, e.g. to a specific game version.
    /// </summary>
    /// <param name="configuration">The game configuration.</param>
    /// <returns><c>true</c> if the data source is applicable; otherwise, <c>false</c>.</returns>
    bool IsApplicable(GameConfiguration configuration);

    /// <summary>
    /// Defines the default data through the given scope.
    /// </summary>
    /// <param name="scope">The scope which adopts existing rows, creates missing ones and records ownership.</param>
    ValueTask DefineAsync(IPlugInDataScope scope);
}
