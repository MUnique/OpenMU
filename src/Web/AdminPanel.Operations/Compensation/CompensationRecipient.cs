// <copyright file="CompensationRecipient.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Compensation;

/// <summary>A recipient of a gift, or a name for which there is none.</summary>
/// <param name="Name">The name of the character or account; or the entered text, if there is no recipient.</param>
/// <param name="LoginName">The login name of the account.</param>
/// <param name="Status">The status.</param>
/// <param name="Message">The reason, why the gift wasn't delivered.</param>
public sealed record CompensationRecipient(string Name, string? LoginName, CompensationStatus Status, string? Message = null);
