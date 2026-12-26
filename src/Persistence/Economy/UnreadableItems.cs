// <copyright file="UnreadableItems.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Economy;

/// <summary>The stored items which a report can't evaluate, so that it's only partial.</summary>
/// <param name="WithoutOwner">The number of items which belong to no character, vault, merchant or quest.</param>
/// <param name="WithoutDefinition">The number of items of players without an item definition.</param>
/// <param name="WithIncompleteOptions">The number of items of players with an option which doesn't exist in the configuration.</param>
public sealed record UnreadableItems(int WithoutOwner, int WithoutDefinition, int WithIncompleteOptions)
{
    /// <summary>Gets a value indicating whether there is no such item.</summary>
    public bool IsEmpty => this.WithoutOwner == 0 && this.WithoutDefinition == 0 && this.WithIncompleteOptions == 0;
}
