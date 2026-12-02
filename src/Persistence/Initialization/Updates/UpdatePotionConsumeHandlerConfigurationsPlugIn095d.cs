// <copyright file="UpdatePotionConsumeHandlerConfigurationsPlugIn095d.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.Persistence.Initialization.Version095d;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Updates the potion recovery configuration of a version 0.95d database.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.UpdatePotionConsumeHandlerConfigurationsPlugIn_Name), Description = nameof(PlugInResources.UpdatePotionConsumeHandlerConfigurationsPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("8CDAFF96-E1B5-4573-B88C-0E77E4472CAE")]
public class UpdatePotionConsumeHandlerConfigurationsPlugIn095D : UpdatePotionConsumeHandlerConfigurationsPlugInBase
{
    /// <inheritdoc />
    public override string DataInitializationKey => DataInitialization.Id;
}
