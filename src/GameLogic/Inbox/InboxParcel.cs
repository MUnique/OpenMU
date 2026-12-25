// <copyright file="InboxParcel.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Inbox;

using System.Globalization;

/// <summary>
/// Something which should be put into the inbox of a character.
/// </summary>
/// <param name="CharacterId">The identifier of the character.</param>
/// <param name="CharacterName">The name of the character.</param>
/// <param name="SenderName">The name of the sender; <c>null</c>, if it's sent by the administration.</param>
/// <param name="Subject">The subject, e.g. the reason of a gift.</param>
/// <param name="Reference">The unique reference of the sender. A parcel with the same reference isn't added twice.</param>
/// <param name="Items">The items.</param>
/// <param name="Money">The money.</param>
/// <param name="Culture">The culture of the player, in which the letter is written.</param>
public sealed record InboxParcel(Guid CharacterId, string CharacterName, string? SenderName, string Subject, string Reference, IReadOnlyList<TemporaryItem> Items, int Money, CultureInfo Culture);
