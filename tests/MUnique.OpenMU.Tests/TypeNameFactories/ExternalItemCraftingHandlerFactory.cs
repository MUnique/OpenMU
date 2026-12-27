// <copyright file="ExternalItemCraftingHandlerFactory.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests.TypeNameFactories;

using MUnique.OpenMU.Annotations;
using MUnique.OpenMU.DataModel.Configuration.ItemCrafting;
using MUnique.OpenMU.GameLogic.PlayerActions.Items;

/// <summary>
/// The factory for the item crafting handlers of this assembly.
/// </summary>
public sealed partial class ExternalItemCraftingHandlerFactory : IItemCraftingHandlerFactory
{
    /// <inheritdoc />
    [TypeNameFactory]
    public partial IItemCraftingHandler? Create(string typeName, SimpleCraftingSettings? settings);
}
