// <copyright file="LimitBaseStatsUpdatePlugIn095d.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Limits the base stats in 0.95d configurations.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.LimitBaseStatsUpdatePlugIn_Name), Description = nameof(PlugInResources.LimitBaseStatsUpdatePlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("410E94EA-BA93-4703-B84E-2B39127C8126")]
public class LimitBaseStatsUpdatePlugIn095d : LimitBaseStatsUpdatePlugInBase
{
    /// <inheritdoc />
    public override string DataInitializationKey => Version095d.DataInitialization.Id;
}
