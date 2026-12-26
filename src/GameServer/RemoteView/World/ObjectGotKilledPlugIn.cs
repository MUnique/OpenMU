// <copyright file="ObjectGotKilledPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameServer.RemoteView.World;

using System.Runtime.InteropServices;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Properties;
using MUnique.OpenMU.GameLogic.Views;
using MUnique.OpenMU.GameLogic.Views.World;
using MUnique.OpenMU.Network.Packets.ServerToClient;
using MUnique.OpenMU.PlugIns;
using PlugInResources = MUnique.OpenMU.GameServer.Properties.PlugInResources;

/// <summary>
/// The default implementation of the <see cref="IObjectGotKilledPlugIn"/> which is forwarding everything to the game client with specific data packets.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.ObjectGotKilledPlugIn_Name), Description = nameof(PlugInResources.ObjectGotKilledPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("fbe6666e-4425-4f33-b7c7-fc9b5fa36430")]
public class ObjectGotKilledPlugIn : IObjectGotKilledPlugIn
{
    private readonly RemotePlayer _player;

    /// <summary>
    /// Initializes a new instance of the <see cref="ObjectGotKilledPlugIn"/> class.
    /// </summary>
    /// <param name="player">The player.</param>
    public ObjectGotKilledPlugIn(RemotePlayer player) => this._player = player;

    /// <inheritdoc/>
    public async ValueTask ObjectGotKilledAsync(IAttackable killedObject, IAttacker? killerObject)
    {
        if (this._player.Connection is not { } connection)
        {
            return;
        }

        var killedId = killedObject.GetId(this._player);
        var killerId = killerObject.GetId(this._player);
        var skillId = killedObject.LastDeath?.SkillNumber.ToUnsigned() ?? 0;
        var isCombo = killedObject.LastDeath?.FinalHit.Attributes.HasFlag(DamageAttributes.Combo) ?? false;
        skillId = isCombo ? ShowSkillAnimationPlugIn.ComboSkillId : skillId;
        await connection.SendObjectGotKilledAsync(killedId, skillId, killerId).ConfigureAwait(false);
        if (this._player == killedObject && killerObject.GetResponsiblePlayer() is { } killerPlayer
            && this._player.DuelRoom?.AreDuelists(this._player, killerPlayer) is not true)
        {
            await this._player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.YouGotKilledBy), killerPlayer.Name).ConfigureAwait(false);
        }
    }
}