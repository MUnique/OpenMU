// <copyright file="LimitBaseStatsUpdatePlugIn075.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Limits the base stats in 0.75 configurations.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.LimitBaseStatsUpdatePlugIn_Name), Description = nameof(PlugInResources.LimitBaseStatsUpdatePlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("F85702F8-00C0-4AF2-98B8-1DF03150F614")]
public class LimitBaseStatsUpdatePlugIn075 : LimitBaseStatsUpdatePlugInBase
{
    /// <inheritdoc />
    public override string DataInitializationKey => Version075.DataInitialization.Id;
}
