// <copyright file="CompensationDelivery.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.AdminAuth;

/// <summary>
/// The delivery of a gift to one recipient of a campaign. It's stored before the gift is delivered, so that nobody gets
/// the gift of a campaign twice.
/// </summary>
public sealed class CompensationDelivery
{
    /// <summary>Gets or sets the identifier.</summary>
    public Guid Id { get; set; }

    /// <summary>Gets or sets the name of the campaign.</summary>
    public string Campaign { get; set; } = string.Empty;

    /// <summary>Gets or sets the normalized name of the campaign, which is unique together with the recipient.</summary>
    public string CampaignKey { get; set; } = string.Empty;

    /// <summary>Gets or sets the identifier of the account or character which gets the gift.</summary>
    public Guid RecipientId { get; set; }

    /// <summary>Gets or sets the login name or character name at the time of the delivery.</summary>
    public string RecipientName { get; set; } = string.Empty;

    /// <summary>Gets or sets the gift.</summary>
    public string GiftJson { get; set; } = "{}";

    /// <summary>Gets or sets the name of the administrator who sent the gift.</summary>
    public string SentBy { get; set; } = string.Empty;

    /// <summary>Gets or sets the UTC time at which the last attempt was started.</summary>
    public DateTime StartedAt { get; set; }

    /// <summary>Gets or sets the outcome.</summary>
    public CompensationOutcome Outcome { get; set; }

    /// <summary>Gets or sets the reason, why the delivery failed.</summary>
    public string? Message { get; set; }

    /// <summary>Normalizes the name of a campaign.</summary>
    /// <param name="campaign">The name of the campaign.</param>
    /// <returns>The normalized name.</returns>
    public static string GetCampaignKey(string campaign) => campaign.Trim().ToUpperInvariant();
}
