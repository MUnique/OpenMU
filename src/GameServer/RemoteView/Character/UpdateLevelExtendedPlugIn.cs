// <copyright file="UpdateLevelExtendedPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameServer.RemoteView.Character;

using System.Runtime.InteropServices;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.Properties;
using MUnique.OpenMU.GameLogic.Views.Character;
using MUnique.OpenMU.Network.Packets.ServerToClient;
using MUnique.OpenMU.Network.PlugIns;
using MUnique.OpenMU.PlugIns;
using PlugInResources = MUnique.OpenMU.GameServer.Properties.PlugInResources;

/// <summary>
/// The extended implementation of the <see cref="IUpdateLevelPlugIn"/> which is forwarding everything to the game client with specific data packets.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.UpdateLevelExtendedPlugIn_Name), Description = nameof(PlugInResources.UpdateLevelExtendedPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("6F358202-6678-4417-9537-D8739AEF78C2")]
[MinimumClient(106, 3, ClientLanguage.Invariant)]
public class UpdateLevelExtendedPlugIn : IUpdateLevelPlugIn
{
    private readonly RemotePlayer _player;

    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateLevelExtendedPlugIn"/> class.
    /// </summary>
    /// <param name="player">The player.</param>
    public UpdateLevelExtendedPlugIn(RemotePlayer player) => this._player = player;

    /// <inheritdoc/>
    public async ValueTask UpdateLevelAsync()
    {
        var selectedCharacter = this._player.SelectedCharacter;
        var charStats = this._player.Attributes;
        var connection = this._player.Connection;
        if (selectedCharacter is null || charStats is null || connection is null)
        {
            return;
        }

        await connection.SendCharacterLevelUpdateExtendedAsync(
            (ushort)charStats[Stats.Level],
            selectedCharacter.LevelUpPoints.ToUInt16Clamped(),
            (uint)charStats[Stats.MaximumHealth],
            (uint)charStats[Stats.MaximumMana],
            (uint)charStats[Stats.MaximumShield],
            (uint)charStats[Stats.MaximumAbility],
            (ushort)selectedCharacter.UsedFruitPoints,
            selectedCharacter.GetMaximumFruitPoints(),
            (ushort)selectedCharacter.UsedNegFruitPoints,
            selectedCharacter.GetMaximumFruitPoints()).ConfigureAwait(false);

        await connection.SendFreePointsExtendedAsync(
            (uint)Math.Max(0, selectedCharacter.LevelUpPoints))
            .ConfigureAwait(false);

        await this._player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.LevelUpCongrats), charStats[Stats.Level]).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async ValueTask UpdateMasterLevelAsync()
    {
        var selectedCharacter = this._player.SelectedCharacter;
        var charStats = this._player.Attributes;
        var connection = this._player.Connection;
        if (selectedCharacter is null || charStats is null || connection is null)
        {
            return;
        }

        await connection.SendMasterCharacterLevelUpdateExtendedAsync(
            (ushort)charStats[Stats.MasterLevel],
            (ushort)charStats[Stats.MasterPointsPerLevelUp],
            (ushort)selectedCharacter.MasterLevelUpPoints,
            (ushort)this._player.GameContext.Configuration.MaximumMasterLevel,
            (uint)charStats[Stats.MaximumHealth],
            (uint)charStats[Stats.MaximumMana],
            (uint)charStats[Stats.MaximumShield],
            (uint)charStats[Stats.MaximumAbility]).ConfigureAwait(false);

        await this._player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.MasterLevelUpCongrats), charStats[Stats.MasterLevel]).ConfigureAwait(false);
    }
}