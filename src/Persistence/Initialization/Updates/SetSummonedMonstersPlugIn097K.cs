// <copyright file="SetSummonedMonstersPlugIn097K.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.Persistence.Initialization.Properties;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Assigns the summoned monsters to the summon skills of version 0.97k.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.SetSummonedMonstersPlugIn_Name), Description = nameof(PlugInResources.SetSummonedMonstersPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("0B82D3D8-CF4F-4BF8-B6C9-2953FC0E44AC")]
public class SetSummonedMonstersPlugIn097K : SetSummonedMonstersPlugInBase
{
    /// <inheritdoc />
    public override string DataInitializationKey => Version097k.DataInitialization.Id;
}
