// <copyright file="StoredItemOption.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Economy;

/// <summary>An option of a stored item.</summary>
/// <param name="OptionId">The identifier of the option.</param>
/// <param name="Level">The level of the option.</param>
/// <param name="Index">The index of the socket.</param>
public sealed record StoredItemOption(Guid OptionId, int Level, int Index);
