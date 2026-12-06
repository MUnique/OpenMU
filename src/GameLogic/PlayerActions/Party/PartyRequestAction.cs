// <copyright file="PartyRequestAction.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Party;

using System.ComponentModel;
using MUnique.OpenMU.GameLogic.MuHelper;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameLogic.Views.Party;

/// <summary>
/// The party request action.
/// </summary>
public class PartyRequestAction
{
    /// <summary>
    /// Handles the party request from the <paramref name="player"/> to <paramref name="toRequest"/>.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="toRequest">The player which receives the request.</param>
    public async ValueTask HandlePartyRequestAsync(Player player, Player toRequest)
    {
        var isPartyMember = player.Party != null && !Equals(player.Party.PartyMaster, player);
        if (player.CurrentMiniGame?.Definition.AllowParty is false)
        {
            await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.PartyNotPossibleDuringEvent)).ConfigureAwait(false);
            return;
        }

        if (await IsPartyDeniedAsync(player, toRequest).ConfigureAwait(false))
        {
            return;
        }

        if (toRequest.Party != null || toRequest.LastPartyRequester != null)
        {
            // A server-side bot is asked as well when it is a plain member of its (bot) party: a living
            // player takes precedence over the bot's own company, so it leaves that party and joins the
            // inviter (see BotPartyHandler). Everyone else keeps the original rule - only the master of a
            // party can answer an invitation.
            var isBot = toRequest.Account?.IsBot == true;
            if (toRequest.Party != null && (isBot || Equals(toRequest.Party.PartyMaster, toRequest)))
            {
                if (await PartyRequestHandler.TryAutoAcceptPartyRequestAsync(toRequest, player).ConfigureAwait(false))
                {
                    return;
                }
            }

            await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.PlayerIsAlreadyInParty), toRequest.Name).ConfigureAwait(false);
            return;
        }

        if (isPartyMember)
        {
            await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.YouAreNotPartyMaster)).ConfigureAwait(false);
            return;
        }

        if (toRequest is Offline.OfflinePlayer)
        {
            if (await PartyRequestHandler.TryAutoAcceptPartyRequestAsync(toRequest, player).ConfigureAwait(false))
            {
                return;
            }

            await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.PlayerIsAlreadyInParty), toRequest.Name).ConfigureAwait(false);
            return;
        }

        PartyInvitation invitation;
        await using (var context = await toRequest.PlayerState.TryBeginAdvanceToAsync(PlayerState.PartyRequest).ConfigureAwait(false))
        {
            context.Allowed &= player.IsAlive
                && toRequest.IsAlive
                && !ReferenceEquals(player, toRequest)
                && toRequest.Party is null
                && toRequest.LastPartyRequester is null;
            if (!context.Allowed)
            {
                return;
            }

            invitation = toRequest.BeginPartyInvitation(player);
        }

        if (invitation.IsCurrent)
        {
            await this.SendPartyRequestAsync(invitation).ConfigureAwait(false);
        }

        if (!player.IsAlive || !toRequest.IsAlive)
        {
            await invitation.ClearIfCurrentAsync().ConfigureAwait(false);
            return;
        }

        await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.RequestedPlayerForParty), toRequest.Name).ConfigureAwait(false);
    }

    /// <summary>
    /// Determines whether a <see cref="IPartyRequestingPlugIn"/> denies the party between the players.
    /// </summary>
    /// <param name="requester">The player which requested the party.</param>
    /// <param name="target">The requested player.</param>
    /// <returns><c>true</c>, if the party is denied; otherwise, <c>false</c>.</returns>
    internal static async ValueTask<bool> IsPartyDeniedAsync(Player requester, Player target)
    {
        if (requester.GameContext.PlugInManager.GetPlugInPoint<IPartyRequestingPlugIn>() is not { } plugInPoint)
        {
            return false;
        }

        var eventArgs = new CancelEventArgs();
        await plugInPoint.PartyRequestingAsync(requester, target, eventArgs).ConfigureAwait(false);
        return eventArgs.Cancel;
    }

    private async ValueTask SendPartyRequestAsync(PartyInvitation invitation)
    {
        if (!invitation.IsCurrent)
        {
            return;
        }

        if (await PartyRequestHandler.TryAutoAcceptPartyRequestAsync(invitation.Recipient, invitation.Requester).ConfigureAwait(false))
        {
            return;
        }

        if (!invitation.IsCurrent)
        {
            return;
        }

        await invitation.Recipient.InvokeViewPlugInAsync<IShowPartyRequestPlugIn>(p => p.ShowPartyRequestAsync(invitation.Requester)).ConfigureAwait(false);
    }
}