// <copyright file="InboxEntry.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.DataModel.Entities;

using MUnique.OpenMU.DataModel.Composition;

/// <summary>
/// Items and money which wait in the inbox of a character until the player claims them.
/// </summary>
/// <remarks>
/// It's an aggregate of its own instead of being part of the <see cref="Character"/>, so that it can be added
/// by another process or context while the character is in the game: the data of a character is only
/// written by the context which loaded it. That's also why it refers to the character by its identifier.
/// A claimed entry is kept without its <see cref="Attachments"/>, so that its <see cref="Number"/>
/// and <see cref="Reference"/> are never used again.
/// </remarks>
[AggregateRoot]
public class InboxEntry
{
    /// <summary>
    /// Gets or sets the identifier.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Gets or sets the identifier of the character which owns the entry.
    /// </summary>
    public Guid CharacterId { get; set; }

    /// <summary>
    /// Gets or sets the number with which the player claims the entry. It's counted per character, starting with 1.
    /// </summary>
    public int Number { get; set; }

    /// <summary>
    /// Gets or sets the name of the sender.
    /// </summary>
    public string SenderName { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the subject, e.g. the reason of a gift.
    /// </summary>
    public string Subject { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the unique reference of the sender, which prevents that the same delivery is added twice.
    /// </summary>
    public string? Reference { get; set; }

    /// <summary>
    /// Gets or sets the identifier of the letter which announced the entry. The player may have deleted it already.
    /// </summary>
    public Guid? LetterId { get; set; }

    /// <summary>
    /// Gets or sets the UTC time at which the entry was added.
    /// </summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// Gets or sets the UTC time at which everything was claimed; <c>null</c>, if something still waits.
    /// </summary>
    public DateTime? ClaimedAt { get; set; }

    /// <summary>
    /// Gets or sets the items and the money which still wait.
    /// </summary>
    [MemberOfAggregate]
    public virtual ItemStorage? Attachments { get; set; }

    /// <inheritdoc />
    public override string ToString()
    {
        return $"#{this.Number} {this.Subject} ({this.SenderName})";
    }
}
