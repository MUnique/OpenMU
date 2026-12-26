// <copyright file="PlugInDataContext.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence;

using MUnique.OpenMU.DataModel.Configuration;

/// <summary>
/// Describes the resolved context in which the data of a plug-in is applied.
/// </summary>
/// <param name="Configuration">The game configuration.</param>
/// <param name="InitializationKey">
/// The key of the data initialization which defines the configuration, or <c>null</c> if it could not be determined.
/// </param>
public sealed record PlugInDataContext(GameConfiguration Configuration, string? InitializationKey);
