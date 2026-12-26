// <copyright file="AddGatesOfTarkanAndIcarusPlugIn095d.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Adds the gates and warp entries of Tarkan and Icarus to version 0.95d configurations, which had these maps,
/// but no way to reach them: the gates between Atlans and Tarkan, and between Lost Tower and Icarus,
/// the spawn gate of Tarkan, and the warp entries to Devias 2 to 4, Atlans 1 to 3, Tarkan 1 and 2 and Icarus.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.AddGatesOfTarkanAndIcarusPlugIn095d_Name), Description = nameof(PlugInResources.AddGatesOfTarkanAndIcarusPlugIn095d_Description), ResourceType = typeof(PlugInResources))]
[Guid("17F889EE-D773-40E1-9542-AB18BA775410")]
public class AddGatesOfTarkanAndIcarusPlugIn095d : UpdatePlugInBase
{
    /// <summary>
    /// The plug in name.
    /// </summary>
    internal const string PlugInName = "Add the gates of Tarkan and Icarus";

    /// <summary>
    /// The plug in description.
    /// </summary>
    internal const string PlugInDescription = "Adds the gates between Atlans and Tarkan and between Lost Tower and Icarus, the spawn gate of Tarkan, and the warp entries to Devias 2 to 4, Atlans 1 to 3, Tarkan 1 and 2 and Icarus. Without them, Tarkan and Icarus couldn't be reached. Nothing is changed if Tarkan already has gates.";

    /// <inheritdoc />
    public override string DataInitializationKey => Version095d.DataInitialization.Id;

    /// <inheritdoc />
    public override string Name => PlugInName;

    /// <inheritdoc />
    public override string Description => PlugInDescription;

    /// <inheritdoc />
    /// <remarks>
    /// It's mandatory, because the maps couldn't be reached without it, and it doesn't change existing gates or warps.
    /// </remarks>
    public override bool IsMandatory => true;

    /// <inheritdoc />
    public override DateTime CreatedAt => new(2026, 12, 05, 12, 0, 0, DateTimeKind.Utc);

    /// <inheritdoc />
    protected override ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
    {
        new Version095d.Gates(context, gameConfiguration).AddGatesOfTarkanAndIcarus();
        return ValueTask.CompletedTask;
    }
}
