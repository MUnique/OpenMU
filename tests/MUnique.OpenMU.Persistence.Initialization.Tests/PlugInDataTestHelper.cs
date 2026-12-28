// <copyright file="PlugInDataTestHelper.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Shared helpers for tests which simulate an existing database without plug-in data.
/// </summary>
internal static class PlugInDataTestHelper
{
    /// <summary>
    /// Removes the installation and ownership entries of a plug-in, so that its rows look like old core data.
    /// </summary>
    /// <param name="provider">The persistence context provider.</param>
    /// <param name="plugInId">The plug-in identifier.</param>
    internal static async Task RemoveInstallationAsync(IPersistenceContextProvider provider, Guid plugInId)
    {
        using var context = provider.CreateNewContext();
        var ownership = (await context.GetAsync<PlugInDataOwnership>().ConfigureAwait(false))
            .Where(entry => entry.PlugInId == plugInId)
            .ToList();
        foreach (var entry in ownership)
        {
            await context.DeleteAsync(entry).ConfigureAwait(false);
        }

        var installations = (await context.GetAsync<PlugInDataInstallation>().ConfigureAwait(false))
            .Where(entry => entry.PlugInId == plugInId)
            .ToList();
        foreach (var installation in installations)
        {
            await context.DeleteAsync(installation).ConfigureAwait(false);
        }

        await context.SaveChangesAsync().ConfigureAwait(false);
    }
}
