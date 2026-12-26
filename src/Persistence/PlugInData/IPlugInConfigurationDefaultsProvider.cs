// <copyright file="IPlugInConfigurationDefaultsProvider.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence;

using MUnique.OpenMU.DataModel.Configuration;

/// <summary>
/// Interface for a plug-in which creates its default custom configuration from the game configuration.
/// </summary>
/// <remarks>
/// Plug-ins whose defaults reference rows of the <see cref="GameConfiguration"/> implement this interface, so that each
/// plug-in owns its default creation. The initialization and the reset in the admin panel use it the same way.
/// </remarks>
public interface IPlugInConfigurationDefaultsProvider
{
    /// <summary>
    /// Creates the default configuration.
    /// </summary>
    /// <param name="configuration">The game configuration which the defaults may reference.</param>
    /// <returns>The default configuration, or <c>null</c> if the plug-in has no defaults.</returns>
    object? CreateDefaultConfiguration(GameConfiguration configuration);
}
