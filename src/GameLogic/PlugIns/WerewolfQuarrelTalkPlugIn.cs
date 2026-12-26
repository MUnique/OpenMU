// <copyright file="WerewolfQuarrelTalkPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns;

using System.Runtime.InteropServices;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.PlayerActions;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Handles talking to the Werewolf Quarrel in Crywolf, which lets players enter the Barracks of Balgass.
/// </summary>
/// <remarks>
/// The entrance itself is handled by the <see cref="EnterBarracksOfBalgassAction"/>, which requires that this NPC is still opened.
/// </remarks>
[Guid("36A98BB8-3120-4742-BC2E-6FB17001EA67")]
[PlugIn]
[Display(Name = nameof(PlugInResources.WerewolfQuarrelTalkPlugIn_Name), Description = nameof(PlugInResources.WerewolfQuarrelTalkPlugIn_Description), ResourceType = typeof(PlugInResources))]
public class WerewolfQuarrelTalkPlugIn : NpcTalkPlugInBase
{
    /// <summary>
    /// The number of the 'Werewolf Quarrel' in Crywolf.
    /// </summary>
    internal const short WerewolfQuarrelNumber = 407;

    /// <inheritdoc />
    public override short DefaultNpcNumber => WerewolfQuarrelNumber;

    /// <inheritdoc />
    protected override ValueTask PlayerTalksToConfiguredNpcAsync(Player player, NonPlayerCharacter npc, NpcTalkEventArgs eventArgs)
    {
        // The client opens the dialog itself, so we don't need to do anything here.
        eventArgs.HasBeenHandled = true;
        eventArgs.LeavesDialogOpen = true;
        return ValueTask.CompletedTask;
    }
}
