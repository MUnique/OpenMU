// <copyright file="KalimaGateOnKundunKilledPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Items;

using System.Runtime.InteropServices;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.Pet;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Opens a gate to the next level of Kalima where an Illusion of Kundun was killed on a Kalima map.
/// Like the gate of a lost map, only the killer and the members of his party can enter it.
/// The gate starts to warp them only after <see cref="KalimaGateOnKundunKilledPlugInConfiguration.WarpDelay"/>,
/// so that the killers standing at the corpse can pick up the drop first.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.KalimaGateOnKundunKilledPlugIn_Name), Description = nameof(PlugInResources.KalimaGateOnKundunKilledPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("21395F8C-00FC-47D3-9EA2-5310897BFCD7")]
public class KalimaGateOnKundunKilledPlugIn : IAttackableGotKilledPlugIn, ISupportCustomConfiguration<KalimaGateOnKundunKilledPlugInConfiguration>, ISupportDefaultCustomConfiguration
{
    /// <inheritdoc />
    public KalimaGateOnKundunKilledPlugInConfiguration? Configuration { get; set; }

    /// <inheritdoc />
    public async ValueTask AttackableGotKilledAsync(IAttackable killed, IAttacker? killer)
    {
        if (killed is not Monster monster
            || monster.CurrentMap is not { } map
            || GetPlayer(killer) is not { } player
            || player.CurrentMap != map)
        {
            return;
        }

        var configuration = this.Configuration ??= new KalimaGateOnKundunKilledPlugInConfiguration();
        if (!configuration.IllusionOfKundunNumbers.Contains(monster.Definition.Number))
        {
            return;
        }

        // The Illusion of Kundun of Devil Square isn't on a Kalima map, and there is no level after the last one.
        var kalimaLevel = KalimaGate.GetLevel(player.GameContext, map.MapId);
        if (kalimaLevel < 1 || kalimaLevel >= KalimaGate.GetMaximumLevel(player.GameContext))
        {
            return;
        }

        await KalimaGate.TryOpenAsync(player, kalimaLevel + 1, monster.Position, configuration.WarpDelay).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public object CreateDefaultConfig() => new KalimaGateOnKundunKilledPlugInConfiguration();

    private static Player? GetPlayer(IAttacker? killer) => killer switch
    {
        Player player => player,
        AttackerSurrogate surrogate => surrogate.Owner,
        Monster summon => summon.SummonedBy,
        _ => null,
    };
}
