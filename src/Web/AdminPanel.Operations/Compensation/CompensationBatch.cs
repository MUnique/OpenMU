// <copyright file="CompensationBatch.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Compensation;

/// <summary>The preview or result of sending a gift.</summary>
/// <param name="Recipients">The recipients, and the names for which there is none.</param>
/// <param name="ConfirmationToken">The token to send the gift to exactly the recipients which are ready; <c>null</c>, if nobody is, or it was sent.</param>
/// <param name="ItemName">The description of the item; <c>null</c> for money and coins.</param>
public sealed record CompensationBatch(IReadOnlyList<CompensationRecipient> Recipients, string? ConfirmationToken, string? ItemName);
