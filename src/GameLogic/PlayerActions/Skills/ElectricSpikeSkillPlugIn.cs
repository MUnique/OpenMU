// <copyright file="ElectricSpikeSkillPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Skills;

using System.Runtime.InteropServices;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Handles the electric spike skill of the lord class. When it hits, the nearby party members lose some health and mana.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.ElectricSpikeSkillPlugIn_Name), Description = nameof(PlugInResources.ElectricSpikeSkillPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("1D89713F-C3AD-439D-B6A9-315B12B44050")]
public class ElectricSpikeSkillPlugIn : IAreaSkillPerformedPlugIn, ISupportCustomConfiguration<ElectricSpikeSkillConfiguration>, ISupportDefaultCustomConfiguration
{
    /// <inheritdoc />
    public short Key => 65;

    /// <inheritdoc />
    public ElectricSpikeSkillConfiguration? Configuration { get; set; }

    /// <inheritdoc />
    public object CreateDefaultConfig() => new ElectricSpikeSkillConfiguration();

    /// <inheritdoc />
    public async ValueTask AreaSkillPerformedAsync(Player player, SkillEntry skillEntry, int hitCount)
    {
        if (hitCount == 0 || player.Attributes is not { } attributes || attributes[Stats.NearbyPartyMemberCount] <= 0)
        {
            return;
        }

        var configuration = this.Configuration ??= new ElectricSpikeSkillConfiguration();
        var healthFactor = 1f - (configuration.HealthCostPercent / 100f);
        var manaFactor = 1f - (configuration.ManaCostPercent / 100f);
        foreach (var partyMember in player.Party?.PartyList.OfType<Player>().Where(m => m.Observers.Contains(player)) ?? [])
        {
            await partyMember.ScaleAsync(Stats.CurrentHealth, healthFactor).ConfigureAwait(false);
            await partyMember.ScaleAsync(Stats.CurrentMana, manaFactor).ConfigureAwait(false);
        }
    }
}
