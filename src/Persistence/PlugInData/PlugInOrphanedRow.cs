// <copyright file="PlugInOrphanedRow.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence;

/// <summary>
/// Describes an orphaned configuration row of a removed plug-in.
/// </summary>
/// <param name="Id">The identifier of the row.</param>
/// <param name="Name">The display name, if known.</param>
public sealed record PlugInOrphanedRow(Guid Id, string Name);
