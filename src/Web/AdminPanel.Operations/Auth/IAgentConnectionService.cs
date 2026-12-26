// <copyright file="IAgentConnectionService.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Auth;

using System.Threading;

/// <summary>
/// Manages the AI agents which admin users authorized through OAuth.
/// </summary>
/// <remarks>
/// It's only registered when OAuth for the MCP endpoint is enabled.
/// </remarks>
public interface IAgentConnectionService
{
    /// <summary>
    /// Gets the valid connections, optionally only the ones of a user.
    /// </summary>
    /// <param name="userId">The identifier of the user, or <c>null</c> for the connections of all users.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The connections.</returns>
    ValueTask<IReadOnlyList<AgentConnection>> GetConnectionsAsync(Guid? userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Revokes a connection and all of its tokens. The agent is rejected on its next request.
    /// </summary>
    /// <param name="connectionId">The identifier of the connection.</param>
    /// <param name="userId">The identifier of the user who must own the connection, or <c>null</c> if any user may own it.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns><c>true</c>, if the connection has been revoked.</returns>
    ValueTask<bool> RevokeAsync(string connectionId, Guid? userId, CancellationToken cancellationToken = default);
}
