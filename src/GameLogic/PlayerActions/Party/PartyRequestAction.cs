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
            if (await TryAutoAcceptIntoExistingPartyAsync(player, toRequest).ConfigureAwait(false))
            {
                return;
            }

            await player.ShowLocalizedBlueMessageAsync(nameof(PlayerMessage.PlayerIsAlreadyInParty), toRequest.Name).ConfigureAwait(false);
            return;
        }

        if (player.Party != null && !Equals(player.Party.PartyMaster, player))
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
        await using (var context = await toRequest.PlayerState.TryBeginAdvanceToAsync(
            PlayerState.PartyRequest,
            () => player.IsAlive
                && toRequest.IsAlive
                && !player.IsInteractionBlocked
                && !toRequest.IsInteractionBlocked
                && !ReferenceEquals(player, toRequest)
                && toRequest.Party is null
                && toRequest.LastPartyRequester is null).ConfigureAwait(false))
        {
            if (!context.Allowed)
            {
                return;
            }

            invitation = toRequest.BeginPartyInvitation(player);
        }

        await SendPartyRequestAsync(invitation).ConfigureAwait(false);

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

    private static async ValueTask SendPartyRequestAsync(PartyInvitation invitation)
    {
        if (!invitation.IsCurrent)
        {
            return;
        }

        if (await PartyRequestHandler.TryAutoAcceptPartyRequestAsync(invitation.Recipient, invitation.Requester).ConfigureAwait(false))
        {
            return;
        }

        await invitation.TryPresentAsync(() => invitation.Recipient.InvokeViewPlugInAsync<IShowPartyRequestPlugIn>(
            p => p.ShowPartyRequestAsync(invitation.Requester))).ConfigureAwait(false);
    }

    /// <summary>
    /// Tries to auto-accept a request to a player who is already in a party, e.g. a server-side bot
    /// or an offline party master. A bot member leaves its party for a living player.
    /// </summary>
    private static async ValueTask<bool> TryAutoAcceptIntoExistingPartyAsync(Player requester, Player target)
    {
        var isBot = target.Account?.IsBot == true;
        return target.Party != null
            && (isBot || Equals(target.Party.PartyMaster, target))
            && await PartyRequestHandler.TryAutoAcceptPartyRequestAsync(target, requester).ConfigureAwait(false);
    }
}