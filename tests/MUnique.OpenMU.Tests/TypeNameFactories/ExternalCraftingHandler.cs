// <copyright file="ExternalCraftingHandler.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests.TypeNameFactories;

using MUnique.OpenMU.DataModel.Configuration.ItemCrafting;
using MUnique.OpenMU.GameLogic.PlayerActions.Items;

/// <summary>
/// A crafting handler outside of the game logic assembly.
/// </summary>
/// <param name="settings">The settings.</param>
public sealed class ExternalCraftingHandler(SimpleCraftingSettings settings) : SimpleItemCraftingHandler(settings);
