// <copyright file="ClientMetadataDocument.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Mcp.OAuth;

using System.Net;
using System.Text.Json.Serialization;

/// <summary>
/// The client metadata document of an agent, which is published at the URL of its client id.
/// </summary>
/// <remarks>
/// See "OAuth Client ID Metadata Document" of the IETF OAuth working group, which the MCP
/// authorization specification uses to identify clients without a prior registration.
/// </remarks>
public sealed class ClientMetadataDocument
{
    /// <summary>
    /// Gets the maximum length of a client name which is shown to the user.
    /// </summary>
    public static int MaximumClientNameLength => 100;

    /// <summary>
    /// Gets or sets the client id, which must equal the URL of the document.
    /// </summary>
    [JsonPropertyName("client_id")]
    public string? ClientId { get; set; }

    /// <summary>
    /// Gets or sets the human readable name of the client.
    /// </summary>
    [JsonPropertyName("client_name")]
    public string? ClientName { get; set; }

    /// <summary>
    /// Gets or sets the URIs to which the authorization responses may be sent.
    /// </summary>
    [JsonPropertyName("redirect_uris")]
    public List<string>? RedirectUris { get; set; }

    /// <summary>
    /// Gets or sets the authentication method of the client at the token endpoint.
    /// </summary>
    /// <remarks>Only public clients (<c>none</c>) are supported, because the document can't hold a secret.</remarks>
    [JsonPropertyName("token_endpoint_auth_method")]
    public string? TokenEndpointAuthMethod { get; set; }

    /// <summary>
    /// Gets the name which is shown to the user: the client name, or the host of the client id.
    /// </summary>
    /// <param name="clientId">The client id.</param>
    /// <returns>The display name.</returns>
    public string GetDisplayName(Uri clientId)
    {
        var name = new string((this.ClientName ?? string.Empty).Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (name.Length == 0)
        {
            return clientId.Host;
        }

        return name.Length <= MaximumClientNameLength ? name : name[..MaximumClientNameLength];
    }

    /// <summary>
    /// Validates the document.
    /// </summary>
    /// <param name="clientId">The client id, which is the URL of the document.</param>
    /// <returns>The validated redirect URIs, or an error message if the document is invalid.</returns>
    public (IReadOnlyList<Uri> RedirectUris, string? Error) Validate(Uri clientId)
    {
        if (!string.Equals(this.ClientId, clientId.OriginalString, StringComparison.Ordinal))
        {
            return ([], "The client_id of the client metadata document doesn't match its URL.");
        }

        if (this.TokenEndpointAuthMethod is { } method && method != "none")
        {
            return ([], "Only public clients (token_endpoint_auth_method 'none') are supported.");
        }

        if (this.RedirectUris is not { Count: > 0 and <= 20 } redirectUris)
        {
            return ([], "The client metadata document must contain between 1 and 20 redirect_uris.");
        }

        var result = new List<Uri>();
        foreach (var redirectUri in redirectUris)
        {
            if (!Uri.TryCreate(redirectUri, UriKind.Absolute, out var uri)
                || !string.IsNullOrEmpty(uri.Fragment)
                || !string.IsNullOrEmpty(uri.UserInfo)
                || !IsSecureRedirectUri(uri))
            {
                return ([], "A redirect_uri of the client metadata document is invalid. It must be an https URI or a http URI of the local computer.");
            }

            result.Add(uri);
        }

        return (result, null);
    }

    private static bool IsSecureRedirectUri(Uri uri)
    {
        if (uri.Scheme == Uri.UriSchemeHttps)
        {
            return true;
        }

        // Native clients receive the response with a local web server (RFC 8252).
        return uri.Scheme == Uri.UriSchemeHttp
               && (uri.IsLoopback || (IPAddress.TryParse(uri.Host.Trim('[', ']'), out var address) && IPAddress.IsLoopback(address)));
    }
}
