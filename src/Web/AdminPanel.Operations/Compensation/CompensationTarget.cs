// <copyright file="CompensationTarget.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Compensation;

using MUnique.OpenMU.Persistence;

/// <summary>An existing recipient.</summary>
/// <param name="Id">The identifier of the character or account, which can get the gift just once.</param>
/// <param name="Name">The name of the character or account.</param>
/// <param name="LoginName">The login name of the account.</param>
/// <param name="Characters">The characters which can get the gift, starting with the preferred one.</param>
internal sealed record CompensationTarget(Guid Id, string Name, string LoginName, IReadOnlyList<AccountCharacter> Characters);
