// <copyright file="InboxDelivery.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Inbox;

using MUnique.OpenMU.Interfaces;

/// <summary>
/// The result of adding a parcel to an inbox.
/// </summary>
/// <param name="Number">The number of the entry in the inbox of the character.</param>
/// <param name="Letter">The letter which announces the entry; <c>null</c>, if the parcel was already added before.</param>
public sealed record InboxDelivery(int Number, LetterHeader? Letter);
