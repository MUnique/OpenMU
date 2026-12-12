// <copyright file="ApiKeyRegistry.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Auth;

using System.Threading;
using MUnique.OpenMU.Persistence.AdminAuth;

/// <summary>
/// Resolves a presented API key to the client which uses it.
/// </summary>
/// <remarks>
/// The keys are managed in the admin panel and stored as hashes. There is no way to configure a
/// key outside of the panel: the public API is only needed by a few installations, so setting the
/// keys up in the panel once the server runs is good enough, and it keeps a credential out of the
/// configuration and the environment.
/// </remarks>
public class ApiKeyRegistry
{
    private readonly IApiKeyRepository _repository;
    private readonly IAdminUserRepository _users;
    private readonly TimeProvider _time;

    /// <summary>
    /// Initializes a new instance of the <see cref="ApiKeyRegistry"/> class.
    /// </summary>
    /// <param name="repository">The repository of the keys which are managed in the admin panel.</param>
    /// <param name="users">The repository of the admin users, which may own keys.</param>
    /// <param name="time">The time provider, which decides whether a key is expired.</param>
    public ApiKeyRegistry(IApiKeyRepository repository, IAdminUserRepository users, TimeProvider time)
    {
        this._repository = repository;
        this._users = users;
        this._time = time;
    }

    /// <summary>
    /// Determines whether the key is expired at the specified time.
    /// </summary>
    /// <param name="apiKey">The key.</param>
    /// <param name="utcNow">The current time (UTC).</param>
    /// <returns><c>true</c>, if the key is expired.</returns>
    public static bool IsExpired(ApiKey apiKey, DateTime utcNow) => apiKey.ExpiresAt is { } expiresAt && expiresAt <= utcNow;

    /// <summary>
    /// Caps the effective roles of a key at the roles of its owner.
    /// </summary>
    /// <param name="keyRoles">The effective roles of the key.</param>
    /// <param name="ownerRoles">The assigned roles of the owner, as comma separated list.</param>
    /// <returns>The roles which the key and the owner both have.</returns>
    public static IReadOnlyList<string> CapRoles(IReadOnlyList<string> keyRoles, string? ownerRoles)
    {
        var ownerEffectiveRoles = (ownerRoles ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .SelectMany(AdminRoles.GetEffectiveRoles)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return keyRoles.Where(ownerEffectiveRoles.Contains).ToList();
    }

    /// <summary>
    /// Gets the name of an owned key, as it appears in the audit history.
    /// </summary>
    /// <param name="keyName">The name of the key.</param>
    /// <param name="ownerLoginName">The login name of the owner.</param>
    /// <returns>The name which includes the owner.</returns>
    public static string GetOwnedKeyName(string keyName, string ownerLoginName) => $"{keyName} ({ownerLoginName})";

    /// <summary>
    /// Finds the client which uses the presented key.
    /// </summary>
    /// <param name="presentedKey">The key which was presented by the client.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>
    /// The client, or <c>null</c> if the key is unknown, disabled, expired, or its owner is
    /// disabled or deleted.
    /// </returns>
    /// <remarks>
    /// The stored keys are looked up by the hash of the presented key, which is an indexed lookup
    /// and doesn't compare the key itself - so its duration doesn't tell an attacker how much of a
    /// guessed key was right.
    /// </remarks>
    public async ValueTask<ApiKeyClient?> FindAsync(string presentedKey, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(presentedKey))
        {
            return null;
        }

        var storedKey = await this._repository
            .GetEnabledByHashAsync(ApiKeyGenerator.Hash(presentedKey), cancellationToken)
            .ConfigureAwait(false);
        if (storedKey is null || IsExpired(storedKey, this._time.GetUtcNow().UtcDateTime))
        {
            return null;
        }

        var roles = GetEffectiveRoles(storedKey.Roles);
        var name = storedKey.Name;
        if (storedKey.OwnerUserId is { } ownerId)
        {
            var owner = await this._users.GetByIdAsync(ownerId, cancellationToken).ConfigureAwait(false);
            if (owner is null || owner.IsDisabled)
            {
                return null;
            }

            roles = CapRoles(roles, owner.Roles);
            name = GetOwnedKeyName(storedKey.Name, owner.LoginName);
        }

        return new ApiKeyClient(storedKey.Id, name, roles) { AllowedToolGroups = storedKey.AllowedToolGroups };
    }

    /// <summary>
    /// Gets the effective roles of the assigned roles of a key.
    /// </summary>
    /// <param name="assignedRoles">The assigned roles, as comma separated list.</param>
    /// <returns>The effective roles.</returns>
    internal static IReadOnlyList<string> GetEffectiveRoles(string? assignedRoles)
    {
        var roles = (assignedRoles ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (roles.Length == 0)
        {
            roles = [AdminRoles.Viewer];
        }

        return roles
            .SelectMany(AdminRoles.GetEffectiveRoles)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
