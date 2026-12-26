// <copyright file="ItemSource.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Drops;

/// <summary>A place which provides items.</summary>
/// <param name="Key">The key which identifies the source, e.g. <c>monster:3:0</c>.</param>
/// <param name="Kind">The kind of the source.</param>
/// <param name="Name">The name of the source.</param>
/// <param name="Details">Additional information, e.g. the map of a monster.</param>
/// <param name="TargetType">The type of the configuration object where the source is configured.</param>
/// <param name="TargetId">The identifier of the configuration object where the source is configured.</param>
public sealed record ItemSource(string Key, ItemSourceKind Kind, string Name, string? Details, Type TargetType, Guid TargetId);
