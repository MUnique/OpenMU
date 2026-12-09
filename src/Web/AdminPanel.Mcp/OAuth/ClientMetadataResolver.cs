// <copyright file="ClientMetadataResolver.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Mcp.OAuth;

using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading;
using Microsoft.Extensions.Logging;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

/// <summary>
/// Resolves the client id of an agent, which is the URL of its client metadata document, to an
/// application of the authorization server.
/// </summary>
/// <remarks>
/// Agents don't register in advance. Instead, the document is fetched when an agent asks for an
/// authorization, and the application is created or updated with its redirect URIs. Only hosts
/// which the server admin trusts are fetched, and only over https from public IP addresses,
/// so the admin panel can't be abused to probe the internal network.
/// </remarks>
public sealed class ClientMetadataResolver
{
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromHours(1);

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly AdminOAuthOptions _options;
    private readonly TimeProvider _time;
    private readonly ILogger<ClientMetadataResolver> _logger;
    private readonly ConcurrentDictionary<string, DateTimeOffset> _lastFetch = new(StringComparer.Ordinal);

    /// <summary>
    /// Initializes a new instance of the <see cref="ClientMetadataResolver"/> class.
    /// </summary>
    /// <param name="httpClientFactory">The HTTP client factory.</param>
    /// <param name="options">The OAuth settings.</param>
    /// <param name="time">The time provider.</param>
    /// <param name="logger">The logger.</param>
    public ClientMetadataResolver(IHttpClientFactory httpClientFactory, AdminOAuthOptions options, TimeProvider time, ILogger<ClientMetadataResolver> logger)
    {
        this._httpClientFactory = httpClientFactory;
        this._options = options;
        this._time = time;
        this._logger = logger;
    }

    /// <summary>
    /// Gets the name of the HTTP client which fetches the documents.
    /// </summary>
    public static string HttpClientName => "OpenMU.OAuth.ClientMetadata";

    /// <summary>
    /// Gets the maximum size of a client metadata document.
    /// </summary>
    public static int MaximumDocumentSize => 16 * 1024;

    /// <summary>
    /// Creates the primary handler of the HTTP client which fetches the documents.
    /// </summary>
    /// <returns>The handler.</returns>
    public static SocketsHttpHandler CreateHttpHandler()
    {
        return new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            ConnectTimeout = TimeSpan.FromSeconds(5),
            MaxResponseHeadersLength = 16,
            ConnectCallback = ConnectToPublicAddressAsync,
        };
    }

    /// <summary>
    /// Determines whether the address is a public internet address.
    /// </summary>
    /// <param name="address">The address.</param>
    /// <returns><c>true</c>, if the address is public.</returns>
    public static bool IsPublicAddress(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (IPAddress.IsLoopback(address) || address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any))
        {
            return false;
        }

        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            var bytes = address.GetAddressBytes();
            return bytes[0] switch
            {
                0 or 10 or 127 => false,
                100 => bytes[1] is < 64 or > 127, // carrier-grade NAT
                169 => bytes[1] != 254, // link-local
                172 => bytes[1] is < 16 or > 31,
                192 => bytes[1] != 168,
                >= 224 => false, // multicast and reserved
                _ => true,
            };
        }

        return !address.IsIPv6LinkLocal
               && !address.IsIPv6SiteLocal
               && !address.IsIPv6Multicast
               && !address.IsIPv6UniqueLocal;
    }

    /// <summary>
    /// Resolves the client id to an application, which is created or updated from the client metadata document.
    /// </summary>
    /// <param name="clientId">The client id.</param>
    /// <param name="applicationManager">The application manager.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>An error message, or <c>null</c> if the application is ready.</returns>
    public async ValueTask<string?> ResolveAsync(string? clientId, IOpenIddictApplicationManager applicationManager, CancellationToken cancellationToken)
    {
        if (!this._options.IsTrustedClient(clientId))
        {
            this._logger.LogWarning("Refused an OAuth request of the untrusted client {ClientId}.", clientId);
            return "The client is not trusted by this server. The server admin can add its host to 'AdminPanel:Mcp:OAuth:TrustedClientHosts'.";
        }

        var clientUri = new Uri(clientId!, UriKind.Absolute);
        var application = await applicationManager.FindByClientIdAsync(clientId!, cancellationToken).ConfigureAwait(false);
        var now = this._time.GetUtcNow();
        if (application is not null
            && this._lastFetch.TryGetValue(clientId!, out var lastFetch)
            && now - lastFetch < RefreshInterval)
        {
            return null;
        }

        ClientMetadataDocument? document;
        try
        {
            document = await this.FetchAsync(clientUri, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException or InvalidDataException)
        {
            this._logger.LogWarning(ex, "The client metadata document of {ClientId} couldn't be fetched.", clientId);
            return "The client metadata document couldn't be fetched.";
        }

        if (document is null)
        {
            return "The client metadata document is empty.";
        }

        var (redirectUris, error) = document.Validate(clientUri);
        if (error is not null)
        {
            this._logger.LogWarning("The client metadata document of {ClientId} is invalid: {Error}", clientId, error);
            return error;
        }

        var descriptor = CreateDescriptor(clientId!, document.GetDisplayName(clientUri), redirectUris);
        if (application is null)
        {
            await applicationManager.CreateAsync(descriptor, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            await applicationManager.UpdateAsync(application, descriptor, cancellationToken).ConfigureAwait(false);
        }

        this._lastFetch[clientId!] = now;
        return null;
    }

    /// <summary>
    /// Creates the descriptor of the application of an agent.
    /// </summary>
    /// <param name="clientId">The client id.</param>
    /// <param name="displayName">The display name.</param>
    /// <param name="redirectUris">The redirect URIs.</param>
    /// <returns>The descriptor.</returns>
    internal static OpenIddictApplicationDescriptor CreateDescriptor(string clientId, string displayName, IEnumerable<Uri> redirectUris)
    {
        var descriptor = new OpenIddictApplicationDescriptor
        {
            ClientId = clientId,
            DisplayName = displayName,
            ClientType = ClientTypes.Public,
            ApplicationType = ApplicationTypes.Web,
            ConsentType = ConsentTypes.Explicit,
            Permissions =
            {
                Permissions.Endpoints.Authorization,
                Permissions.Endpoints.Token,
                Permissions.Endpoints.Revocation,
                Permissions.GrantTypes.AuthorizationCode,
                Permissions.GrantTypes.RefreshToken,
                Permissions.ResponseTypes.Code,
                Permissions.Prefixes.Scope + AdminOAuthDefaults.McpScope,
                Permissions.Prefixes.Scope + Scopes.OfflineAccess,
            },
            Requirements =
            {
                Requirements.Features.ProofKeyForCodeExchange,
            },
        };
        foreach (var redirectUri in redirectUris)
        {
            descriptor.RedirectUris.Add(redirectUri);
        }

        return descriptor;
    }

    private static async ValueTask<Stream> ConnectToPublicAddressAsync(SocketsHttpConnectionContext context, CancellationToken cancellationToken)
    {
        // When a proxy is configured, the connection goes to the proxy, which is trusted by the server admin.
        var isDirect = string.Equals(context.DnsEndPoint.Host, context.InitialRequestMessage.RequestUri?.Host, StringComparison.OrdinalIgnoreCase);
        var addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, cancellationToken).ConfigureAwait(false);
        if (isDirect)
        {
            addresses = addresses.Where(IsPublicAddress).ToArray();
        }

        if (addresses.Length == 0)
        {
            throw new HttpRequestException($"The host {context.DnsEndPoint.Host} has no public IP address.");
        }

        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(addresses, context.DnsEndPoint.Port, cancellationToken).ConfigureAwait(false);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    private async ValueTask<ClientMetadataDocument?> FetchAsync(Uri clientId, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        var client = this._httpClientFactory.CreateClient(HttpClientName);
        using var request = new HttpRequestMessage(HttpMethod.Get, clientId);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength > MaximumDocumentSize)
        {
            throw new InvalidDataException("The client metadata document is too large.");
        }

        await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
        using var buffer = new MemoryStream();
        var chunk = new byte[4096];
        int read;
        while ((read = await stream.ReadAsync(chunk, timeout.Token).ConfigureAwait(false)) > 0)
        {
            if (buffer.Length + read > MaximumDocumentSize)
            {
                throw new InvalidDataException("The client metadata document is too large.");
            }

            await buffer.WriteAsync(chunk.AsMemory(0, read), timeout.Token).ConfigureAwait(false);
        }

        return JsonSerializer.Deserialize<ClientMetadataDocument>(buffer.ToArray());
    }
}
