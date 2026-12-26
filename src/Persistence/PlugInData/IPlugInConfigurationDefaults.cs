// <copyright file="IPlugInConfigurationDefaults.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence;

using MUnique.OpenMU.DataModel.Configuration;

/// <summary>
/// Creates the default custom configuration of a plug-in.
/// </summary>
/// <remarks>
/// Some plug-ins build their default configuration from rows of the <see cref="GameConfiguration"/>, for example an
/// NPC talk plug-in which references its NPC. Such plug-ins implement this through a specialized implementation of
/// this abstraction, so that initialization and the reset in the admin panel use the same defaults.
/// </remarks>
public interface IPlugInConfigurationDefaults
{
    /// <summary>
    /// Creates the default custom configuration for the specified plug-in type.
    /// </summary>
    /// <param name="plugInType">The type of the plug-in.</param>
    /// <param name="configuration">The game configuration.</param>
    /// <returns>The default configuration, or <c>null</c> when the plug-in has no default configuration.</returns>
    object? CreateDefaultConfiguration(Type plugInType, GameConfiguration configuration);
}
