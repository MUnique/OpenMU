// <copyright file="ShowMonsterSkillAnimationPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameServer.RemoteView.World;

using System.Runtime.InteropServices;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Views;
using MUnique.OpenMU.GameLogic.Views.World;
using MUnique.OpenMU.Network.Packets.ServerToClient;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// The default implementation of the <see cref="IShowMonsterSkillAnimationPlugIn"/> which is forwarding everything to the game client with specific data packets.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.ShowMonsterSkillAnimationPlugIn_Name), Description = nameof(PlugInResources.ShowMonsterSkillAnimationPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("4216E4EA-4385-4C40-97DE-A9F61DB8E80B")]
public sealed class ShowMonsterSkillAnimationPlugIn : IShowMonsterSkillAnimationPlugIn
{
    private readonly RemotePlayer _player;

    /// <summary>
    /// Initializes a new instance of the <see cref="ShowMonsterSkillAnimationPlugIn"/> class.
    /// </summary>
    /// <param name="player">The player.</param>
    public ShowMonsterSkillAnimationPlugIn(RemotePlayer player) => this._player = player;

    /// <inheritdoc />
    public async ValueTask ShowMonsterSkillAnimationAsync(IAttacker monster, IAttackable target, short skillNumber)
    {
        // The client searches the target by the id as it is, so the flag for a successful skill can't be set.
        await this._player.Connection.SendMonsterSkillAnimationAsync((ushort)skillNumber, monster.GetId(this._player), target.GetId(this._player)).ConfigureAwait(false);
    }
}
