// <copyright file="AdminPolicies.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Auth;

/// <summary>
/// The authorization policies of the admin panel.
/// </summary>
internal static class AdminPolicies
{
    /// <summary>The policy of the MCP endpoint, which accepts API keys and OAuth access tokens.</summary>
    internal const string McpAccess = "OpenMU.McpAccess";

    /// <summary>
    /// Gets the policy which requires the viewer role.
    /// </summary>
    internal const string Viewer = "OpenMU.Viewer";

    /// <summary>
    /// Gets the  policy which requires the operator role.
    /// </summary>
    internal const string Operator = "OpenMU.Operator";

    /// <summary>
    /// Gets the policy which requires the administrator role.
    /// </summary>
    internal const string Administrator = "OpenMU.Administrator";

    /// <summary>
    /// The policy which requires the <see cref="MUnique.OpenMU.Persistence.AdminAuth.AdminRoles.CashShop"/> role, to grant cash shop coins.
    /// </summary>
    internal const string CashShop = "OpenMU.CashShop";

    /// <summary>Authenticated operational API callers; initial setup anonymity is not accepted.</summary>
    internal const string AuthenticatedOperator = "Admin.AuthenticatedOperator";

    /// <summary>Authenticated cash shop API callers.</summary>
    internal const string AuthenticatedCashShop = "Admin.AuthenticatedCashShop";

    /// <summary>Authenticated API callers which issue login tickets.</summary>
    internal const string AuthenticatedLoginTicket = "Admin.AuthenticatedLoginTicket";

    /// <summary>
    /// The policy of the website API, which needs an API key with the
    /// <see cref="MUnique.OpenMU.Persistence.AdminAuth.AdminRoles.WebManager"/> role.
    /// Which functions the key may use is checked per operation.
    /// </summary>
    internal const string ApiKeyWebManager = "OpenMU.ApiKeyWebManager";

    /// <summary>
    /// The policy which needs an API key with the viewer role.
    /// The login cookie of the admin panel isn't accepted: the policy names the API key
    /// scheme itself, so an endpoint only names the policy.
    /// </summary>
    internal const string ApiKeyViewer = "OpenMU.ApiKeyViewer";
}
