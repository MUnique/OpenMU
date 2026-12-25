// <copyright file="PendingValueKey.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence;

/// <summary>
/// Identifies a value of an object.
/// </summary>
/// <param name="ObjectId">The identifier of the object.</param>
/// <param name="Property">The name of the property.</param>
public sealed record PendingValueKey(Guid ObjectId, string Property);
