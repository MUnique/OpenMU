// <copyright file="CompensationReservation.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

// <copyright file="CompensationReservation.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.AdminAuth;

/// <summary>The result of the reservation of a delivery.</summary>
/// <param name="DeliveryId">The identifier of the stored delivery, if the gift can be delivered; <c>null</c>, if the recipient already got it or could have got it, or if the campaign has another gift.</param>
/// <param name="HasOtherGift">Whether the campaign was already used for another gift.</param>
public sealed record CompensationReservation(Guid? DeliveryId, bool HasOtherGift);
