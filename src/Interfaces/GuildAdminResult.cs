// <copyright file="GuildAdminResult.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Interfaces;

/// <summary>
/// The confirmed result of an administrative change of a guild.
/// </summary>
/// <param name="Succeeded">Whether the change was applied.</param>
/// <param name="Error">The reason, if the change was refused.</param>
public sealed record GuildAdminResult(bool Succeeded, string? Error = null)
{
    /// <summary>
    /// Gets a successful result.
    /// </summary>
    public static GuildAdminResult Success { get; } = new(true);

    /// <summary>
    /// Creates the result of a refused change.
    /// </summary>
    /// <param name="error">The reason.</param>
    /// <returns>The created result.</returns>
    public static GuildAdminResult Refused(string error) => new(false, error);
}
