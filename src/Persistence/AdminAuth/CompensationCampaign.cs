// <copyright file="CompensationCampaign.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.AdminAuth;

/// <summary>The summary of a campaign.</summary>
/// <param name="Name">The name.</param>
/// <param name="LastSentAt">The UTC time of the last delivery.</param>
/// <param name="Delivered">The number of recipients which got the gift.</param>
/// <param name="Failed">The number of recipients which didn't get it.</param>
/// <param name="Pending">The number of recipients for which the outcome isn't known.</param>
public sealed record CompensationCampaign(string Name, DateTime LastSentAt, int Delivered, int Failed, int Pending);
