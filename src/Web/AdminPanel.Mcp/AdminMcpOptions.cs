// <copyright file="AdminMcpOptions.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Mcp;

/// <summary>Settings for the optional read-only MCP endpoint.</summary>
public sealed class AdminMcpOptions : MUnique.OpenMU.Web.AdminPanel.Operations.AdminWriteSettings
{
    /// <summary>Gets or sets a value indicating whether the endpoint is enabled. Defaults to off.</summary>
    public bool Enabled { get; set; }

    /// <summary>Gets or sets the maximum requests per API client in each minute.</summary>
    public int RequestsPerMinute { get; set; } = 60;

    /// <summary>Gets or sets the maximum HTTP request body size in bytes.</summary>
    public long MaxRequestBodyBytes { get; set; } = 65536;

    /// <summary>
    /// Gets or sets the networks in CIDR notation (e.g. <c>172.16.0.0/12</c>) from which MCP requests are accepted over plain HTTP,
    /// in addition to the loopback interface. Empty by default.
    /// </summary>
    /// <remarks>
    /// Inside a container, requests through a published port or an SSH tunnel arrive from the container network's gateway, not from loopback.
    /// Only add networks whose traffic doesn't leave the host or a network you control, because the API key is sent unencrypted over HTTP.
    /// </remarks>
    public IList<string> TrustedNetworks { get; set; } = [];

    /// <summary>Gets or sets the settings of the OAuth authorization server for hosted agents.</summary>
    public OAuth.AdminOAuthOptions OAuth { get; set; } = new();
}
