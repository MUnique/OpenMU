// <copyright file="SpawnFixesUpdatePlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence.Initialization.VersionSeasonSix.Maps;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// The chaos castle update plugin.
/// </summary>
[PlugIn]
[Display(Name = nameof(MUnique.OpenMU.Persistence.Initialization.Properties.PlugInResources.SpawnFixesUpdatePlugIn_Name), Description = nameof(MUnique.OpenMU.Persistence.Initialization.Properties.PlugInResources.SpawnFixesUpdatePlugIn_Description), ResourceType = typeof(MUnique.OpenMU.Persistence.Initialization.Properties.PlugInResources))]
[Guid("15FB42DE-A032-49B5-98B8-4CF34744B3A6")]
public class SpawnFixesUpdatePlugIn : UpdatePlugInBase
{
    /// <summary>
    /// The plug in name.
    /// </summary>
    internal const string PlugInName = "Spawn Points Fixes";

    /// <summary>
    /// The plug in description.
    /// </summary>
    internal const string PlugInDescription = "This updates the spawn triggers of existing NPC spawns. 1) Crywolf statues. 2) Wandering merchants and Marlon. 3) Spawn triggers in chaos castle 1";
    private const short MarlonNumber = 229;
    private const short Wandering1Number = 248;
    private const short Wandering2Number = 250;
    private const short ZyroNumber = 568;

    /// <inheritdoc />
    public override string DataInitializationKey => VersionSeasonSix.DataInitialization.Id;

    /// <inheritdoc />
    public override string Name => PlugInName;

    /// <inheritdoc />
    public override string Description => PlugInDescription;

    /// <inheritdoc />
    public override bool IsMandatory => true;

    /// <inheritdoc />
    public override DateTime CreatedAt => new(2023, 04, 03, 20, 0, 0, DateTimeKind.Utc);

    /// <inheritdoc />
    protected override ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration)
    {
        var wanderingSpawns = gameConfiguration.Maps.SelectMany(m => m.MonsterSpawns.Where(s => s.MonsterDefinition?.Number is MarlonNumber or Wandering1Number or Wandering2Number or ZyroNumber));
        foreach (var spawn in wanderingSpawns)
        {
            spawn.SpawnTrigger = SpawnTrigger.Wandering;
        }

        UpdateChaosCastle1(gameConfiguration);
        UpdateCrywolf(gameConfiguration);
        return ValueTask.CompletedTask;
    }

    private static void UpdateChaosCastle1(GameConfiguration gameConfiguration)
    {
        var chaosCastle = gameConfiguration.Maps.First(m => m.Number == ChaosCastle1.Number);
        foreach (var spawn in chaosCastle.MonsterSpawns)
        {
            spawn.SpawnTrigger = SpawnTrigger.ManuallyForEvent;
        }
    }

    private static void UpdateCrywolf(GameConfiguration gameConfiguration)
    {
        var chaosCastle = gameConfiguration.Maps.First(m => m.Number == CrywolfFortress.Number);
        foreach (var spawn in chaosCastle.MonsterSpawns.Where(s => s.MonsterDefinition?.Number is >= 204 and <= 209))
        {
            spawn.SpawnTrigger = SpawnTrigger.OnceAtEventStart;
        }
    }
}