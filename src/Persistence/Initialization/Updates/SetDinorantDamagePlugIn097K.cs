// <copyright file="SetDinorantDamagePlugIn097K.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.Persistence.Initialization.Properties;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Adds the increased damage of attacks without a skill to the Horn of Dinorant of version 0.97k.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.SetDinorantDamagePlugIn_Name), Description = nameof(PlugInResources.SetDinorantDamagePlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("CFD97F62-16BC-4A23-8E0D-26FA2F97DAEC")]
public class SetDinorantDamagePlugIn097K : SetDinorantDamagePlugInBase
{
    /// <inheritdoc />
    public override string DataInitializationKey => Version097k.DataInitialization.Id;
}
