// <copyright file="PlugInDataRow.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence;

/// <summary>
/// Describes a configuration row which belongs to a plug-in or will be removed with its data.
/// </summary>
/// <param name="Id">The identifier of the row.</param>
/// <param name="EntityType">The full name of the runtime type of the row.</param>
/// <param name="IsAdopted">A value indicating whether the row existed before the plug-in adopted it.</param>
public sealed record PlugInDataRow(Guid Id, string EntityType, bool IsAdopted = false);
