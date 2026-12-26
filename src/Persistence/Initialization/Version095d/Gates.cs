// <copyright file="Gates.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Version095d;

using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Interfaces;

/// <summary>
/// Gates initialization.
/// </summary>
public class Gates : InitializerBase
{
    /// <summary>
    /// Initializes a new instance of the <see cref="Gates" /> class.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <param name="gameConfiguration">The game configuration.</param>
    public Gates(IContext context, GameConfiguration gameConfiguration)
        : base(context, gameConfiguration)
    {
    }

    /// <summary>
    /// Initializes the gates.
    /// </summary>
    public override void Initialize()
    {
        var maps = this.GameConfiguration.Maps.ToDictionary(map => new MapIdentity(map.Number, map.Discriminator), map => map);
        var targetGates = this.CreateTargetGates(maps);
        this.CreateEnterGates(maps, targetGates);
        this.CreateWarpEntries(targetGates);
    }

    /// <summary>
    /// Adds the gates and warp entries of Tarkan, Icarus and the further warp targets in Devias and Atlans
    /// to an existing configuration which doesn't have them yet.
    /// </summary>
    /// <returns><c>true</c>, if they were added; <c>false</c>, if Tarkan already had gates.</returns>
    internal bool AddGatesOfTarkanAndIcarus()
    {
        var maps = this.GameConfiguration.Maps.ToDictionary(map => new MapIdentity(map.Number, map.Discriminator), map => map);
        if (maps[Version095d.Maps.Tarkan.Number].ExitGates.Count > 0)
        {
            return false;
        }

        var targetGates = new Dictionary<short, ExitGate>
        {
            { 49, maps[Version075.Maps.Atlans.Number].ExitGates.Single(gate => gate.IsSpawnGate) },
        };
        this.CreateTargetGatesOfTarkanAndIcarus(maps, targetGates);
        this.CreateEnterGatesOfTarkanAndIcarus(maps, targetGates);
        this.CreateWarpEntriesOfTarkanAndIcarus(targetGates);
        return true;
    }

    /// <summary>
    /// Creates an exit gate and adds it to the map.
    /// </summary>
    /// <param name="map">The map.</param>
    /// <param name="x1">The x1 coordinate.</param>
    /// <param name="y1">The y1 coordinate.</param>
    /// <param name="x2">The x2 coordinate.</param>
    /// <param name="y2">The y2 coordinate.</param>
    /// <param name="direction">The direction, where 0 means undefined.</param>
    /// <param name="isSpawnGate">If set to <c>true</c>, the gate is a spawn gate.</param>
    /// <returns>The created exit gate.</returns>
    protected ExitGate CreateExitGate(GameMapDefinition map, byte x1, byte y1, byte x2, byte y2, byte direction, bool isSpawnGate = false)
    {
        if (map is null)
        {
            throw new ArgumentNullException(nameof(map));
        }

        if (x1 > x2)
        {
            throw new ArgumentException("x1 > x2");
        }

        if (y1 > y2)
        {
            throw new ArgumentException("y1 > y2");
        }

        var gate = this.Context.CreateNew<ExitGate>();
        gate.Map = map;
        gate.X1 = x1;
        gate.Y1 = y1;
        gate.X2 = x2;
        gate.Y2 = y2;

        // different to all other configurations, 0 means 'Undefined', so we just assume that we can cast it to Direction without adding 1.
        gate.Direction = (Direction)direction;
        gate.IsSpawnGate = isSpawnGate;
        map.ExitGates.Add(gate);
        return gate;
    }

    /// <summary>
    /// Creates the warp entries.
    /// </summary>
    /// <param name="gates">The gates.</param>
    private void CreateWarpEntries(IDictionary<short, ExitGate> gates)
    {
        this.GameConfiguration.WarpList.Add(this.CreateWarpInfo(1, LocalizedString.FromResource(() => WarpNames.Arena), 2000, 50, gates[50]));
        this.GameConfiguration.WarpList.Add(this.CreateWarpInfo(2, LocalizedString.FromResource(() => WarpNames.Lorencia), 2000, 10, gates[17]));
        this.GameConfiguration.WarpList.Add(this.CreateWarpInfo(3, LocalizedString.FromResource(() => WarpNames.Noria), 2000, 10, gates[27]));
        this.GameConfiguration.WarpList.Add(this.CreateWarpInfo(4, LocalizedString.FromResource(() => WarpNames.Devias), 2000, 20, gates[22]));
        this.GameConfiguration.WarpList.Add(this.CreateWarpInfo(5, LocalizedString.FromResource(() => WarpNames.Dungeon), 3000, 30, gates[2]));
        this.GameConfiguration.WarpList.Add(this.CreateWarpInfo(6, LocalizedString.FromResource(() => WarpNames.Dungeon2), 3500, 40, gates[6]));
        this.GameConfiguration.WarpList.Add(this.CreateWarpInfo(7, LocalizedString.FromResource(() => WarpNames.Dungeon3), 4000, 50, gates[10]));
        this.GameConfiguration.WarpList.Add(this.CreateWarpInfo(8, LocalizedString.FromResource(() => WarpNames.LostTower), 5000, 50, gates[42]));
        this.GameConfiguration.WarpList.Add(this.CreateWarpInfo(9, LocalizedString.FromResource(() => WarpNames.LostTower2), 5500, 50, gates[31]));
        this.GameConfiguration.WarpList.Add(this.CreateWarpInfo(10, LocalizedString.FromResource(() => WarpNames.LostTower3), 6000, 50, gates[33]));
        this.GameConfiguration.WarpList.Add(this.CreateWarpInfo(11, LocalizedString.FromResource(() => WarpNames.LostTower4), 6500, 60, gates[35]));
        this.GameConfiguration.WarpList.Add(this.CreateWarpInfo(12, LocalizedString.FromResource(() => WarpNames.LostTower5), 7000, 60, gates[37]));
        this.GameConfiguration.WarpList.Add(this.CreateWarpInfo(13, LocalizedString.FromResource(() => WarpNames.LostTower6), 7500, 70, gates[39]));
        this.GameConfiguration.WarpList.Add(this.CreateWarpInfo(14, LocalizedString.FromResource(() => WarpNames.LostTower7), 8000, 70, gates[41]));

        this.CreateWarpEntriesOfTarkanAndIcarus(gates);
    }

    private WarpInfo CreateWarpInfo(ushort index, LocalizedString name, int costs, int levelRequirement, ExitGate gate)
    {
        var warpInfo = this.Context.CreateNew<WarpInfo>();
        warpInfo.Index = index;
        warpInfo.Name = name;
        warpInfo.Costs = costs;
        warpInfo.LevelRequirement = levelRequirement;
        warpInfo.Gate = gate;
        return warpInfo;
    }

    /// <summary>
    /// Creates the target gates and adds them to the <see cref="GameMapDefinition.ExitGates" /> if the gate is specified as spawn gate (flag == 0).
    /// </summary>
    /// <param name="maps">The previously created game maps.</param>
    /// <returns>A dictionary of all created exit gates. The key is the number.</returns>
    /// <remarks>
    /// Regex #1: (?m)^(\d+)\s+?(0)\s+?(\d+)\s+?(\d+)\s+?(\d+)\s+?(\d+)\s+?(\d+)\s+?(\d+)\s+?(\d+)\s+?(\d+).*?$
    /// Rplace by #1: targetGates.Add($1, this.CreateExitGate(maps[$3], $4, $5, $6, $7, $9, true));
    /// Regex #2: (?m)^(\d+)\s+?(2)\s+?(\d+)\s+?(\d+)\s+?(\d+)\s+?(\d+)\s+?(\d+)\s+?(\d+)\s+?(\d+)\s+?(\d+).*?$
    /// Rplace by #2: targetGates.Add($1, this.CreateExitGate(maps[$3], $4, $5, $6, $7, $9, false));.
    /// </remarks>
    private IDictionary<short, ExitGate> CreateTargetGates(IDictionary<MapIdentity, GameMapDefinition> maps)
    {
        var targetGates = new Dictionary<short, ExitGate>();

        // Lorencia
        targetGates.Add(17, this.CreateExitGate(maps[0], 133, 118, 151, 135, 0, true));
        targetGates.Add(4, this.CreateExitGate(maps[0], 121, 231, 123, 231, 1));
        targetGates.Add(21, this.CreateExitGate(maps[0], 7, 38, 8, 41, 3));
        targetGates.Add(26, this.CreateExitGate(maps[0], 213, 244, 217, 245, 1));

        // Dungeon
        targetGates.Add(2, this.CreateExitGate(maps[1], 107, 247, 110, 247, 1));
        targetGates.Add(6, this.CreateExitGate(maps[1], 231, 126, 234, 127, 1));
        targetGates.Add(8, this.CreateExitGate(maps[1], 240, 149, 241, 151, 3));
        targetGates.Add(10, this.CreateExitGate(maps[1], 3, 83, 4, 86, 3));
        targetGates.Add(12, this.CreateExitGate(maps[1], 3, 16, 6, 17, 3));
        targetGates.Add(14, this.CreateExitGate(maps[1], 29, 125, 30, 126, 1));
        targetGates.Add(16, this.CreateExitGate(maps[1], 5, 32, 7, 33, 1));

        // Devias
        targetGates.Add(22, this.CreateExitGate(maps[2], 197, 35, 218, 50, 0, true));
        targetGates.Add(19, this.CreateExitGate(maps[2], 242, 34, 243, 37, 7));
        targetGates.Add(44, this.CreateExitGate(maps[2], 2, 246, 3, 247, 2));

        // Arena
        targetGates.Add(50, this.CreateExitGate(maps[6], 101, 115, 103, 117, 0, true));
        targetGates.Add(51, this.CreateExitGate(maps[6], 107, 115, 107, 115, 0, true));
        targetGates.Add(52, this.CreateExitGate(maps[6], 107, 114, 107, 114, 0, true));

        // Devil Square:
        targetGates.Add(58, this.CreateExitGate(maps[new(9, 1)], 133, 91, 141, 99, 0, true));
        targetGates.Add(59, this.CreateExitGate(maps[new(9, 2)], 135, 162, 142, 170, 0, true));
        targetGates.Add(60, this.CreateExitGate(maps[new(9, 3)], 62, 150, 70, 158, 0, true));
        targetGates.Add(61, this.CreateExitGate(maps[new(9, 4)], 66, 84, 74, 92, 0, true));

        // Noria
        targetGates.Add(27, this.CreateExitGate(maps[3], 171, 108, 177, 117, 0, true));
        targetGates.Add(24, this.CreateExitGate(maps[3], 148, 5, 155, 6, 5));
        targetGates.Add(48, this.CreateExitGate(maps[3], 240, 240, 241, 243, 7));

        // Lost Tower
        targetGates.Add(42, this.CreateExitGate(maps[4], 203, 70, 213, 81, 0, true));
        targetGates.Add(29, this.CreateExitGate(maps[4], 162, 2, 166, 3, 5));
        targetGates.Add(31, this.CreateExitGate(maps[4], 241, 237, 244, 238, 1));
        targetGates.Add(33, this.CreateExitGate(maps[4], 86, 166, 87, 168, 3));
        targetGates.Add(35, this.CreateExitGate(maps[4], 87, 86, 88, 89, 3));
        targetGates.Add(37, this.CreateExitGate(maps[4], 128, 53, 131, 54, 1));
        targetGates.Add(39, this.CreateExitGate(maps[4], 52, 53, 55, 54, 1));
        targetGates.Add(41, this.CreateExitGate(maps[4], 8, 85, 9, 87, 1));

        // Atlans
        targetGates.Add(49, this.CreateExitGate(maps[7], 15, 11, 27, 23, 0, true));
        targetGates.Add(46, this.CreateExitGate(maps[7], 14, 12, 15, 13, 3));

        this.CreateTargetGatesOfTarkanAndIcarus(maps, targetGates);
        return targetGates;
    }

    private EnterGate CreateEnterGate(short number, ExitGate targetGate, byte x1, byte y1, byte x2, byte y2, short levelRequirement)
    {
        var enterGate = this.Context.CreateNew<EnterGate>();
        enterGate.Number = number;
        enterGate.LevelRequirement = levelRequirement;
        enterGate.TargetGate = targetGate;
        enterGate.X1 = x1;
        enterGate.Y1 = y1;
        enterGate.X2 = x2;
        enterGate.Y2 = y2;
        enterGate.LevelRequirement = levelRequirement;
        return enterGate;
    }

    /// <summary>
    /// Creates the enter gates for all maps.
    /// </summary>
    /// <remarks>
    /// Regex: (?m)^(\d+)\s+?(1)\s+?(\d+)\s+?(\d+)\s+?(\d+)\s+?(\d+)\s+?(\d+)\s+?(\d+)
    /// Replace by #2: maps[$3].EnterGates.Add(this.CreateEnterGate($1, targetGates[$8], $4, $5, $6, $7, $10));
    /// Remove other lines with empty replacement and regex: (?m)^\d+\s+.*$.
    /// </remarks>
    /// <param name="maps">The maps.</param>
    /// <param name="targetGates">The target gates by number.</param>
    private void CreateEnterGates(IDictionary<MapIdentity, GameMapDefinition> maps, IDictionary<short, ExitGate> targetGates)
    {
        maps[0].EnterGates.Add(this.CreateEnterGate(1, targetGates[2], 121, 232, 123, 233, 20));
        maps[1].EnterGates.Add(this.CreateEnterGate(3, targetGates[4], 108, 248, 109, 248, 0));
        maps[1].EnterGates.Add(this.CreateEnterGate(5, targetGates[6], 239, 149, 239, 150, 20));
        maps[1].EnterGates.Add(this.CreateEnterGate(7, targetGates[8], 232, 127, 233, 128, 20));
        maps[1].EnterGates.Add(this.CreateEnterGate(9, targetGates[10], 2, 17, 2, 18, 20));
        maps[1].EnterGates.Add(this.CreateEnterGate(11, targetGates[12], 2, 84, 2, 85, 20));
        maps[1].EnterGates.Add(this.CreateEnterGate(13, targetGates[14], 5, 34, 6, 34, 20));
        maps[1].EnterGates.Add(this.CreateEnterGate(15, targetGates[16], 29, 127, 30, 127, 20));
        maps[0].EnterGates.Add(this.CreateEnterGate(18, targetGates[19], 5, 38, 6, 41, 15));
        maps[2].EnterGates.Add(this.CreateEnterGate(20, targetGates[21], 244, 34, 245, 37, 0));
        maps[0].EnterGates.Add(this.CreateEnterGate(23, targetGates[24], 213, 246, 217, 247, 10));
        maps[3].EnterGates.Add(this.CreateEnterGate(25, targetGates[26], 148, 3, 155, 4, 10));
        maps[2].EnterGates.Add(this.CreateEnterGate(28, targetGates[29], 2, 248, 3, 249, 40));
        maps[4].EnterGates.Add(this.CreateEnterGate(30, targetGates[31], 190, 6, 191, 8, 40));
        maps[4].EnterGates.Add(this.CreateEnterGate(32, targetGates[33], 166, 163, 167, 166, 40));
        maps[4].EnterGates.Add(this.CreateEnterGate(34, targetGates[35], 132, 245, 135, 246, 50));
        maps[4].EnterGates.Add(this.CreateEnterGate(36, targetGates[37], 132, 135, 135, 136, 50));
        maps[4].EnterGates.Add(this.CreateEnterGate(38, targetGates[39], 131, 15, 132, 18, 50));
        maps[4].EnterGates.Add(this.CreateEnterGate(40, targetGates[41], 6, 5, 7, 8, 50));
        maps[4].EnterGates.Add(this.CreateEnterGate(43, targetGates[44], 162, 0, 166, 1, 15));
        maps[3].EnterGates.Add(this.CreateEnterGate(45, targetGates[46], 242, 240, 245, 243, 60));
        maps[7].EnterGates.Add(this.CreateEnterGate(47, targetGates[48], 9, 9, 11, 12, 60));

        this.CreateEnterGatesOfTarkanAndIcarus(maps, targetGates);
    }

    /// <summary>
    /// Creates the exit gates of Tarkan and Icarus, and the further warp targets in Devias and Atlans.
    /// They are the same as in season 6.
    /// </summary>
    /// <param name="maps">The maps.</param>
    /// <param name="targetGates">The target gates by number.</param>
    private void CreateTargetGatesOfTarkanAndIcarus(IDictionary<MapIdentity, GameMapDefinition> maps, IDictionary<short, ExitGate> targetGates)
    {
        // Devias
        targetGates.Add(72, this.CreateExitGate(maps[2], 23, 24, 27, 27, 0));
        targetGates.Add(73, this.CreateExitGate(maps[2], 224, 227, 227, 231, 0));
        targetGates.Add(74, this.CreateExitGate(maps[2], 69, 178, 72, 181, 0));

        // Lost Tower
        targetGates.Add(65, this.CreateExitGate(maps[4], 17, 249, 19, 249, 1));

        // Atlans
        targetGates.Add(75, this.CreateExitGate(maps[7], 225, 50, 228, 53, 0));
        targetGates.Add(76, this.CreateExitGate(maps[7], 62, 157, 68, 163, 0));
        targetGates.Add(56, this.CreateExitGate(maps[7], 16, 225, 17, 230, 3));

        // Tarkan
        targetGates.Add(57, this.CreateExitGate(maps[8], 187, 63, 203, 69, 0, true));
        targetGates.Add(77, this.CreateExitGate(maps[8], 91, 160, 93, 161, 0));
        targetGates.Add(54, this.CreateExitGate(maps[8], 248, 40, 251, 44, 7));

        // Icarus
        targetGates.Add(63, this.CreateExitGate(maps[10], 14, 13, 16, 13, 5));
    }

    /// <summary>
    /// Creates the enter gates between Atlans and Tarkan, and between Lost Tower and Icarus. They are the same as in season 6.
    /// </summary>
    /// <param name="maps">The maps.</param>
    /// <param name="targetGates">The target gates by number.</param>
    private void CreateEnterGatesOfTarkanAndIcarus(IDictionary<MapIdentity, GameMapDefinition> maps, IDictionary<short, ExitGate> targetGates)
    {
        maps[7].EnterGates.Add(this.CreateEnterGate(53, targetGates[54], 14, 225, 15, 230, 130));
        maps[8].EnterGates.Add(this.CreateEnterGate(55, targetGates[56], 246, 40, 247, 44, 130));
        maps[4].EnterGates.Add(this.CreateEnterGate(62, targetGates[63], 17, 250, 19, 250, 160));
        maps[10].EnterGates.Add(this.CreateEnterGate(64, targetGates[65], 14, 12, 16, 12, 50));
    }

    /// <summary>
    /// Creates the warp entries to Devias 2 to 4, Atlans 1 to 3, Tarkan 1 and 2, and Icarus.
    /// The costs and level requirements are the same as in season 6.
    /// </summary>
    /// <param name="gates">The gates by number.</param>
    private void CreateWarpEntriesOfTarkanAndIcarus(IDictionary<short, ExitGate> gates)
    {
        this.GameConfiguration.WarpList.Add(this.CreateWarpInfo(15, LocalizedString.FromResource(() => WarpNames.Devias2), 2500, 20, gates[72]));
        this.GameConfiguration.WarpList.Add(this.CreateWarpInfo(16, LocalizedString.FromResource(() => WarpNames.Devias3), 3000, 20, gates[73]));
        this.GameConfiguration.WarpList.Add(this.CreateWarpInfo(17, LocalizedString.FromResource(() => WarpNames.Devias4), 3500, 20, gates[74]));
        this.GameConfiguration.WarpList.Add(this.CreateWarpInfo(18, LocalizedString.FromResource(() => WarpNames.Atlans), 4000, 70, gates[49]));
        this.GameConfiguration.WarpList.Add(this.CreateWarpInfo(19, LocalizedString.FromResource(() => WarpNames.Atlans2), 4500, 80, gates[75]));
        this.GameConfiguration.WarpList.Add(this.CreateWarpInfo(20, LocalizedString.FromResource(() => WarpNames.Atlans3), 5000, 90, gates[76]));
        this.GameConfiguration.WarpList.Add(this.CreateWarpInfo(21, LocalizedString.FromResource(() => WarpNames.Tarkan), 8000, 140, gates[57]));
        this.GameConfiguration.WarpList.Add(this.CreateWarpInfo(22, LocalizedString.FromResource(() => WarpNames.Tarkan2), 8500, 140, gates[77]));
        this.GameConfiguration.WarpList.Add(this.CreateWarpInfo(23, LocalizedString.FromResource(() => WarpNames.Icarus), 10000, 170, gates[63]));
    }
}
