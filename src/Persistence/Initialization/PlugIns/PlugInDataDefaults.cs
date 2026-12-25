// <copyright file="PlugInDataDefaults.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.PlugIns;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.Persistence.Initialization.Items;

/// <summary>
/// Shared helpers for data sources which ensure item definitions and attribute definitions.
/// </summary>
internal static class PlugInDataDefaults
{
    /// <summary>
    /// Ensures an item definition and assigns its price definition after the scope has ensured it.
    /// </summary>
    /// <remarks>
    /// The price definition is assigned for created and adopted rows, so a new database and an updated database end
    /// with the same data. The assignment is skipped in the read-only reset preview.
    /// </remarks>
    /// <param name="scope">The scope.</param>
    /// <param name="group">The item group.</param>
    /// <param name="number">The item number.</param>
    /// <param name="logicalKey">The stable logical key.</param>
    /// <param name="applyDefaults">Sets the default values of the item definition.</param>
    /// <returns>The ensured item definition.</returns>
    internal static ItemDefinition EnsureItem(
        IPlugInDataScope scope,
        byte group,
        short number,
        string logicalKey,
        Action<ItemDefinition> applyDefaults)
    {
        var item = scope.EnsureIn(
            scope.Configuration.Items,
            logicalKey,
            existing => existing.Group == group && existing.Number == number,
            applyDefaults);
        if (!scope.IsPreview)
        {
            ItemPriceDefinitions.AssignPriceDefinition(scope.Configuration, item);
        }

        return item;
    }

    /// <summary>
    /// Ensures an attribute definition with the fixed identity of its prototype.
    /// </summary>
    /// <param name="scope">The scope.</param>
    /// <param name="prototype">The attribute definition which provides the identity and default texts.</param>
    /// <returns>The ensured attribute definition.</returns>
    internal static AttributeDefinition EnsureAttribute(IPlugInDataScope scope, AttributeDefinition prototype)
    {
        return scope.EnsureIn(
            scope.Configuration.Attributes,
            $"attribute:{prototype.Id}",
            prototype.Id,
            existing => existing.Id == prototype.Id,
            created =>
            {
                created.Designation = prototype.Designation;
                created.Description = prototype.Description;
            });
    }
}
