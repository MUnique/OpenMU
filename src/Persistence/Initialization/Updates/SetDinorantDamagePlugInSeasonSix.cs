// <copyright file="SetDinorantDamagePlugInSeasonSix.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.Persistence.Initialization.Properties;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Adds the increased damage of attacks without a skill to the Horn of Dinorant of season 6.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.SetDinorantDamagePlugIn_Name), Description = nameof(PlugInResources.SetDinorantDamagePlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("2805F768-4DC1-4E8A-B313-090F0D81EDE5")]
public class SetDinorantDamagePlugInSeasonSix : SetDinorantDamagePlugInBase
{
    /// <inheritdoc />
    public override string DataInitializationKey => VersionSeasonSix.DataInitialization.Id;
}
