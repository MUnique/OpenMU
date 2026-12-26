// <copyright file="CompensationRequest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Compensation;

/// <summary>A gift for a list of recipients.</summary>
/// <param name="Campaign">The name of the campaign. Nobody gets the gift of a campaign twice.</param>
/// <param name="Recipients">The names of the recipients.</param>
/// <param name="AreLoginNames">Whether the recipients are login names; otherwise, they are names of characters.</param>
/// <param name="Gift">The gift.</param>
public sealed record CompensationRequest(string Campaign, IReadOnlyList<string> Recipients, bool AreLoginNames, CompensationGift Gift);
