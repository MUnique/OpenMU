// <copyright file="DataInitializationKeyResolver.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence;

using System.Threading;
using MUnique.OpenMU.DataModel.Configuration;

/// <summary>
/// Resolves the key of the data initialization which defines an existing game configuration.
/// </summary>
public static class DataInitializationKeyResolver
{
    /// <summary>
    /// Gets the key of the 0.75 data initialization.
    /// </summary>
    public static string Version075 => "0.75";

    /// <summary>
    /// Gets the key of the 0.95d data initialization.
    /// </summary>
    public static string Version095d => "0.95d";

    /// <summary>
    /// Gets the key of the 0.97k data initialization.
    /// </summary>
    public static string Version097k => "0.97k";

    /// <summary>
    /// Gets the key of the Season 6 data initialization.
    /// </summary>
    public static string SeasonSix => "season6";

    /// <summary>
    /// Tries to resolve the key of the data initialization which defines the configuration in the given context.
    /// </summary>
    /// <param name="context">The persistence context.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>
    /// The initialization key, or <c>null</c> if the configuration was not initialized, for example in a synthetic
    /// test configuration without a client definition.
    /// </returns>
    public static async ValueTask<string?> TryResolveAsync(IContext context, CancellationToken cancellationToken = default)
    {
        var updateStates = await context.GetAsync<ConfigurationUpdateState>(cancellationToken).ConfigureAwait(false);
        if (updateStates.FirstOrDefault() is { InitializationKey: not null } updateState)
        {
            return updateState.InitializationKey;
        }

        var clientDefinitions = await context.GetAsync<GameClientDefinition>(cancellationToken).ConfigureAwait(false);
        if (clientDefinitions.FirstOrDefault() is not { } clientDefinition)
        {
            return null;
        }

        return (clientDefinition.Season, clientDefinition.Episode) switch
        {
            (6, 3) => SeasonSix,
            (0, 75) => Version075,
            (0, 95) => Version095d,
            (0, 97) => Version097k,
            _ => throw new InvalidOperationException($"Unknown client version: {clientDefinition}."),
        };
    }
}
