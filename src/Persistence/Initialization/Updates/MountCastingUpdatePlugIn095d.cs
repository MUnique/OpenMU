// <copyright file="MountCastingUpdatePlugIn095d.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Updates mount casting restrictions and mount data for game version 0.95d.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.MountCastingUpdatePlugIn_Name), Description = nameof(PlugInResources.MountCastingUpdatePlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("C1B84D72-6A35-4F0E-9D27-58E3A764B920")]
public class MountCastingUpdatePlugIn095d : MountCastingUpdatePlugInBase
{
    /// <inheritdoc />
    public override string DataInitializationKey => Version095d.DataInitialization.Id;

    /// <inheritdoc />
    protected override void UpdateVersionSpecificSkills(IContext context, GameConfiguration gameConfiguration)
    {
        this.UpdateMountPets(context, gameConfiguration, 2, 3);
    }
}
