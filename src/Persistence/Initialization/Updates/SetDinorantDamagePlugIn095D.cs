// <copyright file="SetDinorantDamagePlugIn095D.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.Persistence.Initialization.Properties;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Adds the increased damage of attacks without a skill to the Horn of Dinorant of version 0.95d.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.SetDinorantDamagePlugIn_Name), Description = nameof(PlugInResources.SetDinorantDamagePlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("B9FE968A-0825-419C-A472-D399F9B9359F")]
public class SetDinorantDamagePlugIn095D : SetDinorantDamagePlugInBase
{
    /// <inheritdoc />
    public override string DataInitializationKey => Version095d.DataInitialization.Id;
}
