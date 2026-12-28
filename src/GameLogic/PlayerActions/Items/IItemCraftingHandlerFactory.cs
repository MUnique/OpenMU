// <copyright file="IItemCraftingHandlerFactory.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Items;

using MUnique.OpenMU.DataModel.Configuration.ItemCrafting;

/// <summary>
/// Creates the item crafting handlers of an assembly by their type name, see <see cref="ItemCrafting.ItemCraftingHandlerClassName"/>.
/// </summary>
/// <remarks>
/// An assembly adds its item crafting handlers by a partial class which implements this interface, and whose partial method
/// is marked with the <see cref="Annotations.TypeNameFactoryAttribute"/>. A code generator implements the method and registers the class:
/// <code>
/// public sealed partial class MyItemCraftingHandlerFactory : IItemCraftingHandlerFactory
/// {
///     [TypeNameFactory]
///     public partial IItemCraftingHandler? Create(string typeName, SimpleCraftingSettings? settings);
/// }
/// </code>
/// </remarks>
public interface IItemCraftingHandlerFactory
{
    /// <summary>
    /// Creates the item crafting handler of the specified type.
    /// </summary>
    /// <param name="typeName">The full name of the type of the item crafting handler.</param>
    /// <param name="settings">The settings, which are passed to the constructor of a <see cref="SimpleItemCraftingHandler"/>.</param>
    /// <returns>The created item crafting handler; <c>null</c>, if the type is unknown.</returns>
    IItemCraftingHandler? Create(string typeName, SimpleCraftingSettings? settings);
}
