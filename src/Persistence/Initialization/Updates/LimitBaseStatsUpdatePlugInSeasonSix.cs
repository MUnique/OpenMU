// <copyright file="LimitBaseStatsUpdatePlugInSeasonSix.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Limits the base stats in season 6 configurations.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.LimitBaseStatsUpdatePlugIn_Name), Description = nameof(PlugInResources.LimitBaseStatsUpdatePlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("0C9D879F-7C01-4A44-B267-A285069825C8")]
public class LimitBaseStatsUpdatePlugInSeasonSix : LimitBaseStatsUpdatePlugInBase
{
    /// <inheritdoc />
    public override string DataInitializationKey => VersionSeasonSix.DataInitialization.Id;
}
