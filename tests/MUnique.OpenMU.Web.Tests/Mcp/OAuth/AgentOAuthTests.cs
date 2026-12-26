// <copyright file="AgentOAuthTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.Tests.Mcp.OAuth;

using System.Net;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Web.AdminPanel.Mcp.OAuth;

/// <summary>
/// Tests the rules of the OAuth authorization server for hosted agents, which don't need a database.
/// The whole flow is tested by <see cref="AgentOAuthPostgreSqlTests"/>.
/// </summary>
[TestFixture]
public class AgentOAuthTests
{
    private const string ClientId = "https://claude.ai/oauth/mcp-oauth-client-metadata";

    /// <summary>Only https client ids of the configured hosts are trusted, and nothing is trusted by default.</summary>
    /// <param name="clientId">The client id.</param>
    /// <returns><c>true</c>, if the client should be trusted.</returns>
    [TestCase(ClientId, ExpectedResult = true)]
    [TestCase("https://CLAUDE.ai/oauth/metadata", ExpectedResult = true)]
    [TestCase("http://claude.ai/oauth/metadata", ExpectedResult = false)]
    [TestCase("https://claude.ai:8443/oauth/metadata", ExpectedResult = false)]
    [TestCase("https://claude.ai/", ExpectedResult = false)]
    [TestCase("https://user@claude.ai/oauth/metadata", ExpectedResult = false)]
    [TestCase("https://claude.ai.evil.test/oauth/metadata", ExpectedResult = false)]
    [TestCase("https://evil.test/claude.ai", ExpectedResult = false)]
    [TestCase("claude.ai", ExpectedResult = false)]
    [TestCase(null, ExpectedResult = false)]
    public bool TrustsOnlyConfiguredHosts(string? clientId)
    {
        Assert.That(new AdminOAuthOptions().IsTrustedClient(ClientId), Is.False);
        return new AdminOAuthOptions { TrustedClientHosts = ["claude.ai"] }.IsTrustedClient(clientId);
    }

    /// <summary>A valid client metadata document of a public client is accepted.</summary>
    [Test]
    public void AcceptsValidClientMetadataDocument()
    {
        var document = new ClientMetadataDocument
        {
            ClientId = ClientId,
            ClientName = "Claude",
            RedirectUris = ["https://claude.ai/api/mcp/auth_callback", "http://127.0.0.1:33418/callback"],
            TokenEndpointAuthMethod = "none",
        };

        var (redirectUris, error) = document.Validate(new Uri(ClientId));

        Assert.That(error, Is.Null);
        Assert.That(redirectUris, Has.Count.EqualTo(2));
        Assert.That(document.GetDisplayName(new Uri(ClientId)), Is.EqualTo("Claude"));
    }

    /// <summary>Documents which could redirect the code elsewhere, or which belong to another client, are refused.</summary>
    [Test]
    public void RefusesInvalidClientMetadataDocuments()
    {
        var uri = new Uri(ClientId);
        ClientMetadataDocument Create(Action<ClientMetadataDocument> change)
        {
            var document = new ClientMetadataDocument { ClientId = ClientId, RedirectUris = ["https://claude.ai/callback"] };
            change(document);
            return document;
        }

        Assert.That(Create(d => d.ClientId = "https://claude.ai/other").Validate(uri).Error, Is.Not.Null, "other client id");
        Assert.That(Create(d => d.TokenEndpointAuthMethod = "client_secret_basic").Validate(uri).Error, Is.Not.Null, "confidential client");
        Assert.That(Create(d => d.RedirectUris = []).Validate(uri).Error, Is.Not.Null, "no redirect uri");
        Assert.That(Create(d => d.RedirectUris = ["http://claude.ai/callback"]).Validate(uri).Error, Is.Not.Null, "plain http");
        Assert.That(Create(d => d.RedirectUris = ["javascript:alert(1)"]).Validate(uri).Error, Is.Not.Null, "script");
        Assert.That(Create(d => d.RedirectUris = ["https://claude.ai/callback#fragment"]).Validate(uri).Error, Is.Not.Null, "fragment");
    }

    /// <summary>The name which is shown to the user is cleaned and limited, and falls back to the host.</summary>
    [Test]
    public void LimitsDisplayName()
    {
        var uri = new Uri(ClientId);
        Assert.That(new ClientMetadataDocument().GetDisplayName(uri), Is.EqualTo("claude.ai"));
        Assert.That(new ClientMetadataDocument { ClientName = "A\u0000g\nent " }.GetDisplayName(uri), Is.EqualTo("Agent"));
        Assert.That(new ClientMetadataDocument { ClientName = new string('x', 500) }.GetDisplayName(uri), Has.Length.EqualTo(ClientMetadataDocument.MaximumClientNameLength));
    }

    /// <summary>Client metadata documents are never fetched from the local or private network.</summary>
    /// <param name="address">The IP address.</param>
    /// <returns><c>true</c>, if the address is public.</returns>
    [TestCase("8.8.8.8", ExpectedResult = true)]
    [TestCase("2606:4700::1111", ExpectedResult = true)]
    [TestCase("127.0.0.1", ExpectedResult = false)]
    [TestCase("10.1.2.3", ExpectedResult = false)]
    [TestCase("172.16.0.1", ExpectedResult = false)]
    [TestCase("192.168.1.1", ExpectedResult = false)]
    [TestCase("169.254.169.254", ExpectedResult = false)]
    [TestCase("100.64.0.1", ExpectedResult = false)]
    [TestCase("0.0.0.0", ExpectedResult = false)]
    [TestCase("::1", ExpectedResult = false)]
    [TestCase("fe80::1", ExpectedResult = false)]
    [TestCase("fd00::1", ExpectedResult = false)]
    [TestCase("::ffff:127.0.0.1", ExpectedResult = false)]
    public bool FetchesOnlyFromPublicAddresses(string address) => ClientMetadataResolver.IsPublicAddress(IPAddress.Parse(address));

    /// <summary>A user can grant the MCP roles up to the own one.</summary>
    [Test]
    public void GrantableRolesAreCappedAtTheOwnRole()
    {
        Assert.That(AgentGrant.GetGrantableRoles(AdminRoles.Viewer), Is.EqualTo(new[] { AdminRoles.Viewer }));
        Assert.That(AgentGrant.GetGrantableRoles(AdminRoles.Operator), Is.EqualTo(new[] { AdminRoles.Viewer, AdminRoles.Operator }));
        Assert.That(
            AgentGrant.GetGrantableRoles(AdminRoles.Administrator),
            Is.EqualTo(new[] { AdminRoles.Viewer, AdminRoles.Operator, AdminRoles.Administrator, AdminRoles.CashShop }));
        Assert.That(AgentGrant.GetGrantableRoles(AdminRoles.WebManager), Is.Empty);
        Assert.That(AgentGrant.GetGrantableRoles(null), Is.Empty);
    }

    /// <summary>The roles of an agent follow the current roles of its user.</summary>
    [Test]
    public void AgentRolesFollowTheUser()
    {
        Assert.That(AgentGrant.GetAgentRoles(AdminRoles.Operator, AdminRoles.Administrator), Is.EquivalentTo(new[] { AdminRoles.Viewer, AdminRoles.Operator }));
        Assert.That(AgentGrant.GetAgentRoles(AdminRoles.Operator, AdminRoles.Viewer), Is.EqualTo(new[] { AdminRoles.Viewer }));
        Assert.That(AgentGrant.GetAgentRoles(AdminRoles.CashShop, AdminRoles.Operator), Is.Empty);
        Assert.That(AgentGrant.GetAgentRoles(AdminRoles.WebManager, AdminRoles.WebManager), Is.Empty, "Only MCP roles can be granted.");
        Assert.That(AgentGrant.AllowsMcpAccess(AgentGrant.GetAgentRoles(AdminRoles.Viewer, AdminRoles.Viewer)), Is.True);
        Assert.That(AgentGrant.AllowsMcpAccess([]), Is.False);
    }

    /// <summary>API keys and access tokens are both bearer tokens, and are told apart by the key prefix.</summary>
    /// <param name="authorization">The authorization header.</param>
    /// <returns><c>true</c>, if it's an access token.</returns>
    [TestCase("Bearer CfDJ8token", ExpectedResult = true)]
    [TestCase("bearer CfDJ8token", ExpectedResult = true)]
    [TestCase("Bearer omu_key", ExpectedResult = false)]
    [TestCase("Bearer  omu_key", ExpectedResult = false)]
    [TestCase("Basic abc", ExpectedResult = false)]
    [TestCase("Bearer ", ExpectedResult = false)]
    [TestCase("", ExpectedResult = false)]
    public bool TellsAccessTokensFromApiKeys(string authorization) => AgentAuthenticationHandler.IsAccessToken(authorization);
}
