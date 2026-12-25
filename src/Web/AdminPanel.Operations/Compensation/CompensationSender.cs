// <copyright file="CompensationSender.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Compensation;

using System.Threading;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Web.AdminPanel.Operations.Characters;
using MUnique.OpenMU.Web.AdminPanel.Services;

/// <summary>Delivers a gift to a single recipient, no matter if it's online.</summary>
/// <param name="servers">The server registry.</param>
/// <param name="guard">The guard which determines who holds an account.</param>
/// <param name="editor">The editor for offline characters.</param>
/// <param name="coins">The service which grants cash shop coins.</param>
public sealed class CompensationSender(IServerProvider servers, OfflineAccountGuard guard, OfflineCharacterEditor editor, CashShopCoinService coins)
{
    /// <summary>Delivers a gift.</summary>
    /// <param name="target">The recipient.</param>
    /// <param name="gift">The gift.</param>
    /// <param name="campaign">The name of the campaign.</param>
    /// <param name="deliveryId">The identifier of the stored delivery.</param>
    /// <param name="sentBy">The name of the administrator.</param>
    /// <param name="configuration">The game configuration.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <exception cref="AdminOperationException">The gift wasn't delivered; or it's not known, if it's <see cref="AdminOperationErrorKind.Uncertain"/>.</exception>
    /// <remarks>After any other exception it's not known whether the gift was delivered.</remarks>
    internal async ValueTask SendAsync(CompensationTarget target, CompensationGift gift, string campaign, Guid deliveryId, string sentBy, GameConfiguration configuration, CancellationToken cancellationToken)
    {
        if (gift.IsForAccount)
        {
            // The identifier of the delivery makes the grant idempotent, even if the delivery is repeated.
            var (status, _) = await coins.GrantAsync(target.LoginName, Enum.Parse<CashShopCoinType>(gift.Type.ToString()), gift.Amount, campaign, $"compensation:{deliveryId:N}", sentBy, cancellationToken).ConfigureAwait(false);
            if (status is not (CashShopCoinGrantStatus.Created or CashShopCoinGrantStatus.AlreadyGranted))
            {
                throw new AdminOperationException("The account doesn't exist anymore.");
            }

            return;
        }

        if (await this.FindLiveCharacterAsync(target, cancellationToken).ConfigureAwait(false) is var (server, player))
        {
            var result = gift.Item is { } item
                ? await server.GiveItemAsync(player.Character, player.CharacterId, item, cancellationToken).ConfigureAwait(false)
                : await server.ChangeMoneyAsync(player.Character, player.CharacterId, gift.Amount, cancellationToken).ConfigureAwait(false);
            if (!result.Succeeded)
            {
                throw new AdminOperationException(result.Error ?? "The game server refused the gift.");
            }

            return;
        }

        if (target.Characters.Count == 0)
        {
            throw new AdminOperationException("The account has no character.");
        }

        try
        {
            await editor.ApplyAsync(configuration, target.LoginName, target.Characters[0].CharacterId!.Value, PrepareAsync, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not AdminOperationException)
        {
            // A failure while saving has its own exception, so nothing was written yet.
            throw new AdminOperationException("The character couldn't be loaded, so nothing was sent. Retry it later.", AdminOperationErrorKind.Unavailable, exception);
        }

        ValueTask<CharacterChange> PrepareAsync(CharacterEdit edit) => gift.Item is { } item
            ? CharacterItemOperations.PrepareItemsAsync(edit, [new CharacterItemRequest(item)], false)
            : ValueTask.FromResult(PrepareMoney(edit, gift.Amount));
    }

    private static CharacterChange PrepareMoney(CharacterEdit edit, int amount)
    {
        var inventory = CharacterStorageGrid.GetStorage(edit, false);
        var money = (long)inventory.Money + amount;
        if (money > edit.Configuration.MaximumInventoryMoney)
        {
            throw new AdminOperationException("The inventory can't hold the resulting amount of money.");
        }

        return new CharacterChange(new() { ["money"] = inventory.Money }, new() { ["money"] = money }, ApplyAsync);

        ValueTask ApplyAsync()
        {
            inventory.Money = (int)money;
            return ValueTask.CompletedTask;
        }
    }

    /// <summary>Finds the recipient in the game.</summary>
    /// <param name="target">The recipient.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The character and its game server; <c>null</c>, if the account is offline.</returns>
    private async ValueTask<(IGameServerAdministration Server, LivePlayerInfo Player)?> FindLiveCharacterAsync(CompensationTarget target, CancellationToken cancellationToken)
    {
        try
        {
            var (presence, serverId) = await guard.GetHolderAsync(target.LoginName, cancellationToken).ConfigureAwait(false);
            if (presence == AccountPresence.Offline)
            {
                return null;
            }

            if (servers.Servers.OfType<IGameServer>().FirstOrDefault(server => server.Id == serverId) is IGameServerAdministration administration)
            {
                foreach (var character in target.Characters)
                {
                    if (await administration.GetPlayerAsync(character.CharacterName!, cancellationToken).ConfigureAwait(false) is { } player
                        && player.CharacterId == character.CharacterId)
                    {
                        return (administration, player);
                    }
                }
            }
        }
        catch (Exception exception) when (exception is not AdminOperationException)
        {
            // Nothing was sent yet, so this must not be reported as an unknown outcome.
            throw new AdminOperationException("The game server didn't answer. Retry it later.", AdminOperationErrorKind.Unavailable, exception);
        }

        throw new AdminOperationException("The account is online, but the character isn't ready: it's trading, entering the game or another character is played. Retry it later.");
    }
}
