// <copyright file="ApiKeyOwnershipResources.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Services;

using MUnique.OpenMU.Web.AdminPanel.Properties;

/// <summary>
/// The localized texts about the expiration and the owner of API keys.
/// </summary>
public static class ApiKeyOwnershipResources
{
    /// <summary>Gets the caption of the number of days a new key is valid.</summary>
    public static string ValidForDays => Get(nameof(ValidForDays));

    /// <summary>Gets the caption of the optional owner of a new key.</summary>
    public static string OwnerLoginName => Get(nameof(OwnerLoginName));

    /// <summary>Gets the error message when the owner doesn't exist, with the login name as argument.</summary>
    public static string OwnerNotFound => Get(nameof(OwnerNotFound));

    /// <summary>Gets the error message when the owner doesn't have the role of the key, with the login name as argument.</summary>
    public static string OwnerLacksRole => Get(nameof(OwnerLacksRole));

    /// <summary>Gets the column caption of the owner.</summary>
    public static string Owner => Get(nameof(Owner));

    /// <summary>Gets the column caption of the expiration date.</summary>
    public static string ExpiresAt => Get(nameof(ExpiresAt));

    /// <summary>Gets the text for a key which doesn't expire.</summary>
    public static string NeverExpires => Get(nameof(NeverExpires));

    /// <summary>Gets the badge text of an expired key.</summary>
    public static string Expired => Get(nameof(Expired));

    /// <summary>Gets the badge text of a key which expires soon.</summary>
    public static string ExpiresSoon => Get(nameof(ExpiresSoon));

    /// <summary>Gets the warning about keys which expire soon or are expired.</summary>
    public static string ExpiringKeysHint => Get(nameof(ExpiringKeysHint));

    private static string Get(string name) => Resources.ResourceManager.GetString("ApiKey" + name, Resources.Culture) ?? name;
}
