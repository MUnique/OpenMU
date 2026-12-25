// <copyright file="PlugInDataVersion.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.PlugIns;

using MUnique.OpenMU.Persistence.Initialization.Updates;

/// <summary>
/// Shared helper which tells a data source which data initialization defines the data of its scope.
/// </summary>
internal static class PlugInDataVersion
{
    /// <summary>
    /// Determines whether the data of the scope belongs to the given data initialization, e.g. to Season 6.
    /// </summary>
    /// <param name="scope">The scope.</param>
    /// <param name="initializationKey">The key of the data initialization, e.g. <see cref="VersionSeasonSix.DataInitialization.Id"/>.</param>
    /// <returns><c>true</c> if the scope defines the data of the data initialization; otherwise, <c>false</c>.</returns>
    internal static async ValueTask<bool> IsInitializationAsync(IPlugInDataScope scope, string initializationKey)
    {
        var actualKey = await DataUpdateService.DetermineInitializationKeyAsync(scope.Context, scope.CancellationToken).ConfigureAwait(false);
        return actualKey == initializationKey;
    }
}
