// <copyright file="MountCastingUpdatePlugIn075.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Updates mount casting restrictions and mount data for game version 0.75.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.MountCastingUpdatePlugIn_Name), Description = nameof(PlugInResources.MountCastingUpdatePlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("A6E0C943-8F24-4A7D-B5C1-39D8E6724510")]
public class MountCastingUpdatePlugIn075 : MountCastingUpdatePlugInBase
{
    /// <inheritdoc />
    public override string DataInitializationKey => Version075.DataInitialization.Id;

    /// <inheritdoc />
    protected override void UpdateVersionSpecificSkills(IContext context, GameConfiguration gameConfiguration)
    {
        this.UpdateMountPets(context, gameConfiguration, 2);
    }
}
