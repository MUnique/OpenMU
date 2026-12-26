// <copyright file="ItemPlace.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Economy;

/// <summary>The place where an item is stored.</summary>
public enum ItemPlace
{
    /// <summary>The inventory of a character, including its equipment and personal store.</summary>
    Inventory,

    /// <summary>The vault of an account.</summary>
    Vault,

    /// <summary>The item waits until the character has space in its inventory.</summary>
    Waiting,

    /// <summary>The item waits in the inbox of a character until the player claims it.</summary>
    Inbox,
}
