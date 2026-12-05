// <copyright file="UpdatePotionConsumeHandlerConfigurationsPlugInSeason6.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Updates the potion recovery configuration of a Season 6 database.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.UpdatePotionConsumeHandlerConfigurationsPlugIn_Name), Description = nameof(PlugInResources.UpdatePotionConsumeHandlerConfigurationsPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("CC358C98-7026-44AA-B6A8-4E036FCA8BD4")]
public class UpdatePotionConsumeHandlerConfigurationsPlugInSeason6 : UpdatePotionConsumeHandlerConfigurationsPlugInBase
{
    /// <inheritdoc />
    public override string DataInitializationKey => DataInitialization.Id;
}
