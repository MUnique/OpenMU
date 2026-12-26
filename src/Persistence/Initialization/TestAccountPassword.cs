// <copyright file="TestAccountPassword.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization;

/// <summary>
/// Creates the password hashes of the test accounts.
/// </summary>
internal static class TestAccountPassword
{
    /// <summary>
    /// The BCrypt work factor of the test accounts. Their password is the login name, so a slow hash protects nothing,
    /// but it would take most of the time of the data initialization. It's the lowest factor which BCrypt supports.
    /// </summary>
    private const int WorkFactor = 4;

    /// <summary>
    /// Creates the hash of the password, which is the login name.
    /// </summary>
    /// <param name="loginName">The login name.</param>
    /// <returns>The hash.</returns>
    public static string CreateHash(string loginName) => BCrypt.Net.BCrypt.HashPassword(loginName, WorkFactor);
}
