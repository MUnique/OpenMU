// <copyright file="ItemCraftingHandlerFactory.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Items;

using MUnique.OpenMU.Annotations;
using MUnique.OpenMU.DataModel.Configuration.ItemCrafting;

/// <summary>
/// Creates the item crafting handlers by their type name, see <see cref="ItemCrafting.ItemCraftingHandlerClassName"/>.
/// </summary>
internal static partial class ItemCraftingHandlerFactory
{
    /// <summary>
    /// Creates the item crafting handler of the specified type, which is searched in this assembly first,
    /// and then in the assemblies which registered an <see cref="IItemCraftingHandlerFactory"/>.
    /// </summary>
    /// <param name="typeName">The full name of the type of the item crafting handler.</param>
    /// <param name="settings">The settings, which are passed to the constructor of a <see cref="SimpleItemCraftingHandler"/>.</param>
    /// <param name="logger">The logger for faulty factories of other assemblies.</param>
    /// <returns>The created item crafting handler; <c>null</c>, if the type is unknown.</returns>
    public static IItemCraftingHandler? Create(string typeName, SimpleCraftingSettings? settings, ILogger? logger = null)
    {
        return CreateOfThisAssembly(typeName, settings)
               ?? TypeNameFactoryRegistry.GetFactories<IItemCraftingHandlerFactory>(logger)
                   .Select(factory => factory.Create(typeName, settings))
                   .FirstOrDefault(created => created is not null);
    }

    /// <summary>
    /// Creates the item crafting handler of the specified type of this assembly, which is implemented by a code generator.
    /// </summary>
    /// <param name="typeName">The full name of the type of the handler.</param>
    /// <param name="settings">The settings, which are passed to the constructor of a <see cref="SimpleItemCraftingHandler"/>.</param>
    /// <returns>The created handler; <c>null</c>, if the type is unknown.</returns>
    [TypeNameFactory]
    private static partial IItemCraftingHandler? CreateOfThisAssembly(string typeName, SimpleCraftingSettings? settings);
}
