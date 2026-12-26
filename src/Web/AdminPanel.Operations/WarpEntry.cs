// <copyright file="WarpEntry.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations;

/// <summary>An entry of the warp list.</summary>
/// <param name="Id">The identifier.</param>
/// <param name="Index">The index within the warp list.</param>
/// <param name="Name">The name.</param>
/// <param name="Map">The name of the target map.</param>
/// <param name="Costs">The price in Zen.</param>
/// <param name="LevelRequirement">The required character level.</param>
/// <param name="IsWarpable">Whether players can use it.</param>
/// <param name="OtherRequirements">The number of additional requirements.</param>
public sealed record WarpEntry(Guid Id, int Index, string Name, string? Map, int Costs, int LevelRequirement, bool IsWarpable, int OtherRequirements);
