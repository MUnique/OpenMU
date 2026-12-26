// <copyright file="CompensationOutcome.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.AdminAuth;

/// <summary>The outcome of a delivery. The names are stored, so they must not be changed.</summary>
public enum CompensationOutcome
{
    /// <summary>The delivery was started, but its outcome isn't known (yet). It blocks further deliveries to the recipient.</summary>
    Pending,

    /// <summary>The recipient got the gift.</summary>
    Delivered,

    /// <summary>The recipient certainly didn't get the gift, so it can be delivered again.</summary>
    Failed,
}
