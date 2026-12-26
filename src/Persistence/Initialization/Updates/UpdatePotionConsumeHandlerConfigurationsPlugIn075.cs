// <copyright file="UpdatePotionConsumeHandlerConfigurationsPlugIn075.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.Persistence.Initialization.Version075;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Updates the potion recovery configuration of a version 0.75 database.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.UpdatePotionConsumeHandlerConfigurationsPlugIn_Name), Description = nameof(PlugInResources.UpdatePotionConsumeHandlerConfigurationsPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("C04E1196-6DC9-457B-A4F0-12DE5EFA962E")]
public class UpdatePotionConsumeHandlerConfigurationsPlugIn075 : UpdatePotionConsumeHandlerConfigurationsPlugInBase
{
    /// <inheritdoc />
    public override string DataInitializationKey => DataInitialization.Id;
}
