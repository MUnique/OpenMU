// <copyright file="CompensationStatus.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Compensation;

/// <summary>The status of a recipient.</summary>
public enum CompensationStatus
{
    /// <summary>The recipient can get the gift.</summary>
    Ready,

    /// <summary>The recipient got the gift just now.</summary>
    Delivered,

    /// <summary>The gift couldn't be put into the inventory, so it waits in the inbox of the character.</summary>
    Inbox,

    /// <summary>The recipient got the gift before, or could have got it, and doesn't get it again.</summary>
    AlreadyHandled,

    /// <summary>The recipient certainly didn't get the gift.</summary>
    Failed,

    /// <summary>It isn't known whether the recipient got the gift.</summary>
    Unclear,

    /// <summary>There is no such character or account.</summary>
    NotFound,

    /// <summary>Several names only differ in their case.</summary>
    Ambiguous,
}
