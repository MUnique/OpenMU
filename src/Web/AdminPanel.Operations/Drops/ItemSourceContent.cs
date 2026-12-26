// <copyright file="ItemSourceContent.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Drops;

using MUnique.OpenMU.GameLogic.Drops;

/// <summary>What a source provides.</summary>
/// <param name="Items">The items.</param>
/// <param name="Chances">The chances of the drop groups, if the source rolls drops.</param>
public sealed record ItemSourceContent(IReadOnlyList<SourceItem> Items, DropChances? Chances = null);
