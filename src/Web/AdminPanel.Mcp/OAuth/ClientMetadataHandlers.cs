// <copyright file="ClientMetadataHandlers.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Mcp.OAuth;

using OpenIddict.Abstractions;
using OpenIddict.Server;
using static OpenIddict.Abstractions.OpenIddictConstants;
using static OpenIddict.Server.OpenIddictServerEvents;

/// <summary>
/// The handlers which resolve the client metadata document of an agent before OpenIddict validates the client.
/// </summary>
public static class ClientMetadataHandlers
{
    /// <summary>
    /// Resolves the client metadata document when an agent asks for an authorization.
    /// </summary>
    public sealed class ResolveForAuthorizationRequest : IOpenIddictServerHandler<ValidateAuthorizationRequestContext>
    {
        private readonly ClientMetadataResolver _resolver;
        private readonly IOpenIddictApplicationManager _applicationManager;

        /// <summary>
        /// Initializes a new instance of the <see cref="ResolveForAuthorizationRequest"/> class.
        /// </summary>
        /// <param name="resolver">The resolver.</param>
        /// <param name="applicationManager">The application manager.</param>
        public ResolveForAuthorizationRequest(ClientMetadataResolver resolver, IOpenIddictApplicationManager applicationManager)
        {
            this._resolver = resolver;
            this._applicationManager = applicationManager;
        }

        /// <summary>
        /// Gets the descriptor of the handler, which runs before any built-in validation.
        /// </summary>
        public static OpenIddictServerHandlerDescriptor Descriptor { get; }
            = OpenIddictServerHandlerDescriptor.CreateBuilder<ValidateAuthorizationRequestContext>()
                .UseScopedHandler<ResolveForAuthorizationRequest>()
                .SetOrder(int.MinValue + 100_000)
                .SetType(OpenIddictServerHandlerType.Custom)
                .Build();

        /// <inheritdoc />
        public async ValueTask HandleAsync(ValidateAuthorizationRequestContext context)
        {
            var error = await this._resolver
                .ResolveAsync(context.Request.ClientId, this._applicationManager, context.CancellationToken)
                .ConfigureAwait(false);
            if (error is not null)
            {
                context.Reject(Errors.InvalidClient, error);
            }
        }
    }

    /// <summary>
    /// Refuses token requests of agents which are no longer trusted.
    /// </summary>
    public sealed class RequireTrustedClientForTokenRequest : IOpenIddictServerHandler<ValidateTokenRequestContext>
    {
        private readonly AdminOAuthOptions _options;

        /// <summary>
        /// Initializes a new instance of the <see cref="RequireTrustedClientForTokenRequest"/> class.
        /// </summary>
        /// <param name="options">The OAuth settings.</param>
        public RequireTrustedClientForTokenRequest(AdminOAuthOptions options)
        {
            this._options = options;
        }

        /// <summary>
        /// Gets the descriptor of the handler, which runs before any built-in validation.
        /// </summary>
        public static OpenIddictServerHandlerDescriptor Descriptor { get; }
            = OpenIddictServerHandlerDescriptor.CreateBuilder<ValidateTokenRequestContext>()
                .UseSingletonHandler<RequireTrustedClientForTokenRequest>()
                .SetOrder(int.MinValue + 100_000)
                .SetType(OpenIddictServerHandlerType.Custom)
                .Build();

        /// <inheritdoc />
        public ValueTask HandleAsync(ValidateTokenRequestContext context)
        {
            if (!this._options.IsTrustedClient(context.Request.ClientId))
            {
                context.Reject(Errors.InvalidClient, "The client is not trusted by this server.");
            }

            return ValueTask.CompletedTask;
        }
    }

    /// <summary>
    /// Announces the support of client metadata documents in the server metadata, so agents use
    /// the URL of their document as client id instead of a dynamic client registration.
    /// </summary>
    public sealed class AttachClientMetadataDocumentSupport : IOpenIddictServerHandler<HandleConfigurationRequestContext>
    {
        /// <summary>
        /// Gets the descriptor of the handler.
        /// </summary>
        public static OpenIddictServerHandlerDescriptor Descriptor { get; }
            = OpenIddictServerHandlerDescriptor.CreateBuilder<HandleConfigurationRequestContext>()
                .UseSingletonHandler<AttachClientMetadataDocumentSupport>()
                .SetOrder(int.MaxValue - 100_000)
                .SetType(OpenIddictServerHandlerType.Custom)
                .Build();

        /// <inheritdoc />
        public ValueTask HandleAsync(HandleConfigurationRequestContext context)
        {
            context.Metadata["client_id_metadata_document_supported"] = true;
            return ValueTask.CompletedTask;
        }
    }
}
