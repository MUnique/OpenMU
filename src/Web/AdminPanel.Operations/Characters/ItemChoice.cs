// <copyright file="ItemChoice.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Characters;

/// <summary>A selectable option of an item.</summary>
/// <param name="Value">The value of the option in the item specification.</param>
/// <param name="Caption">The effect of the option.</param>
/// <param name="Level">The level of the option, if it has several.</param>
/// <param name="Element">The element of a seed sphere.</param>
/// <param name="RequiredItemLevel">The minimum level of the item.</param>
public sealed record ItemChoice(byte Value, string Caption, byte Level = 0, byte Element = 0, int RequiredItemLevel = 0);
