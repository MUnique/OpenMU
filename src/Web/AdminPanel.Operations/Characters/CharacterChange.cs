// <copyright file="CharacterChange.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Characters;

using System.Text.Json.Nodes;

/// <summary>A validated change of a character, which isn't applied yet.</summary>
/// <param name="Before">The values before the change, which also detect a change by others between preview and confirmation.</param>
/// <param name="After">The values after the change.</param>
/// <param name="ApplyAsync">Applies the change to the loaded character, without saving it.</param>
internal sealed record CharacterChange(JsonObject Before, JsonObject After, Func<ValueTask> ApplyAsync);
