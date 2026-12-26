// <copyright file="AgentConsentRequest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Auth;

/// <summary>
/// An OAuth authorization request of an AI agent, which the signed-in admin user has to allow or deny.
/// </summary>
/// <remarks>
/// The MCP endpoint validates the request and passes it to the consent page of the panel in a
/// data protected, short-lived form, so the page can't be fed with forged client information.
/// The decision is posted back to the authorization endpoint together with the original
/// <see cref="Parameters"/>, which validates everything again.
/// </remarks>
/// <param name="UserId">The identifier of the admin user who has to decide.</param>
/// <param name="ClientId">The client identifier, which is the address of its metadata document.</param>
/// <param name="ClientName">The name of the client, as stated by its metadata document.</param>
/// <param name="RedirectUri">The address to which the user returns after the decision.</param>
/// <param name="GrantableRoles">The roles which the user may grant, from the least to the most powerful.</param>
/// <param name="Parameters">The parameters of the original authorization request.</param>
/// <param name="Error">The reason why the user can't authorize the agent, or <c>null</c>.</param>
public sealed record AgentConsentRequest(
    Guid UserId,
    string ClientId,
    string ClientName,
    string RedirectUri,
    IReadOnlyList<string> GrantableRoles,
    IReadOnlyList<KeyValuePair<string, string>> Parameters,
    AgentConsentError? Error = null)
{
    /// <summary>
    /// Gets the purpose of the data protector which protects the request on its way to the consent page.
    /// </summary>
    public static string ProtectorPurpose => "MUnique.OpenMU.AdminPanel.AgentConsentRequest";

    /// <summary>
    /// Gets the path of the consent page, relative to the base address of the panel.
    /// </summary>
    public static string ConsentPagePath => "oauth/consent";

    /// <summary>
    /// Gets the path of the authorization endpoint, relative to the base address of the panel.
    /// </summary>
    public static string AuthorizationEndpointPath => "connect/authorize";

    /// <summary>
    /// Gets the name of the posted field which contains the decision.
    /// </summary>
    public static string DecisionField => "openmu_consent";

    /// <summary>
    /// Gets the value of the <see cref="DecisionField"/> which allows the request.
    /// </summary>
    public static string AllowDecision => "allow";

    /// <summary>
    /// Gets the value of the <see cref="DecisionField"/> which denies the request.
    /// </summary>
    public static string DenyDecision => "deny";

    /// <summary>
    /// Gets the name of the posted field which contains the granted role.
    /// </summary>
    public static string RoleField => "openmu_role";

    /// <summary>
    /// Gets the name of the posted field which contains the allowed MCP tools.
    /// </summary>
    public static string ToolGroupsField => "openmu_tool_groups";

    /// <summary>
    /// Gets the host of the client identifier, which is what the user should recognize.
    /// </summary>
    public string ClientHost => Uri.TryCreate(this.ClientId, UriKind.Absolute, out var uri) ? uri.Host : this.ClientId;

    /// <summary>
    /// Gets the host of the redirect address.
    /// </summary>
    public string RedirectHost => Uri.TryCreate(this.RedirectUri, UriKind.Absolute, out var uri) ? uri.Authority : this.RedirectUri;
}
