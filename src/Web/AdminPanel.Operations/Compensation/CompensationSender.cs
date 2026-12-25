// <copyright file="CompensationSender.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Compensation;

using System.Globalization;
using System.Threading;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Administration;
using MUnique.OpenMU.GameLogic.Inbox;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Web.AdminPanel.Operations.Characters;
using MUnique.OpenMU.Web.AdminPanel.Services;

/// <summary>Delivers a gift to a single recipient, no matter if it's online.</summary>
/// <param name="servers">The server registry.</param>
/// <param name="guard">The guard which determines who holds an account.</param>
/// <param name="editor">The editor for offline characters.</param>
/// <param name="coins">The service which grants cash shop coins.</param>
/// <param name="persistence">The persistence provider.</param>
/// <param name="friends">The friend server, which forwards letters to the game servers.</param>
/// <param name="logger">The logger.</param>
public sealed class CompensationSender(IServerProvider servers, OfflineAccountGuard guard, OfflineCharacterEditor editor, CashShopCoinService coins, IPersistenceContextProvider persistence, IFriendServer friends, ILogger<CompensationSender> logger)
{
    /// <summary>Delivers a gift. When a character can't get it right now, e.g. because its inventory is full, it's put into its inbox.</summary>
    /// <param name="target">The recipient.</param>
    /// <param name="gift">The gift.</param>
    /// <param name="campaign">The name of the campaign.</param>
    /// <param name="deliveryId">The identifier of the stored delivery.</param>
    /// <param name="sentBy">The name of the administrator.</param>
    /// <param name="configuration">The game configuration.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The number of the entry in the inbox of the character; <c>null</c>, if the gift was delivered directly.</returns>
    /// <exception cref="AdminOperationException">The gift wasn't delivered; or it's not known, if it's <see cref="AdminOperationErrorKind.Uncertain"/>.</exception>
    /// <remarks>After any other exception it's not known whether the gift was delivered.</remarks>
    internal async ValueTask<int?> SendAsync(CompensationTarget target, CompensationGift gift, string campaign, Guid deliveryId, string sentBy, GameConfiguration configuration, CancellationToken cancellationToken)
    {
        var reference = $"compensation:{deliveryId:N}";
        if (gift.IsForAccount)
        {
            // The reference makes the grant idempotent, even if the delivery is repeated.
            var (status, _) = await coins.GrantAsync(target.LoginName, Enum.Parse<CashShopCoinType>(gift.Type.ToString()), gift.Amount, campaign, reference, sentBy, cancellationToken).ConfigureAwait(false);
            if (status is not (CashShopCoinGrantStatus.Created or CashShopCoinGrantStatus.AlreadyGranted))
            {
                throw new AdminOperationException("The account doesn't exist anymore.");
            }

            return null;
        }

        if (target.Characters.Count == 0)
        {
            throw new AdminOperationException("The account has no character.");
        }

        // The outcome of a previous attempt could have been unknown, although the gift is in the inbox.
        if (await this.FindInInboxAsync(reference, configuration, cancellationToken).ConfigureAwait(false) is { } number)
        {
            return number;
        }

        var recipient = target.Characters[0];
        try
        {
            if (await this.FindLiveCharacterAsync(target, cancellationToken).ConfigureAwait(false) is var (server, player))
            {
                recipient = target.Characters.First(character => character.CharacterId == player.CharacterId);
                await SendToLiveCharacterAsync(server, player, gift, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                await this.SendToOfflineCharacterAsync(target, gift, configuration, cancellationToken).ConfigureAwait(false);
            }

            return null;
        }
        catch (AdminOperationException exception) when (exception.Kind == AdminOperationErrorKind.Conflict && !cancellationToken.IsCancellationRequested && InboxSender.CanBeClaimed(configuration))
        {
            // It certainly wasn't delivered. When a service is unavailable instead, a retry can still deliver it directly.
            logger.LogInformation(exception, "The gift of the campaign {Campaign} couldn't be delivered to {Character} directly, so it's put into the inbox.", campaign, recipient.CharacterName);
            return await this.SendToInboxAsync(recipient, gift, campaign, reference, configuration, cancellationToken).ConfigureAwait(false) ?? throw new AdminOperationException(exception.Message, exception.Kind, exception);
        }
    }

    private static async ValueTask SendToLiveCharacterAsync(IGameServerAdministration server, LivePlayerInfo player, CompensationGift gift, CancellationToken cancellationToken)
    {
        var result = gift.Item is { } item
            ? await server.GiveItemAsync(player.Character, player.CharacterId, item, cancellationToken).ConfigureAwait(false)
            : await server.ChangeMoneyAsync(player.Character, player.CharacterId, gift.Amount, cancellationToken).ConfigureAwait(false);
        if (!result.Succeeded)
        {
            throw new AdminOperationException(result.Error ?? "The game server refused the gift.");
        }
    }

    /// <summary>Gets the culture for the language of an account; English, if it's unknown.</summary>
    private static CultureInfo GetCulture(string languageIsoCode)
        => CultureInfo.GetCultures(CultureTypes.NeutralCultures).FirstOrDefault(culture => culture.TwoLetterISOLanguageName == languageIsoCode || culture.ThreeLetterISOLanguageName == languageIsoCode)
           ?? CultureInfo.InvariantCulture;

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

    private async ValueTask SendToOfflineCharacterAsync(CompensationTarget target, CompensationGift gift, GameConfiguration configuration, CancellationToken cancellationToken)
    {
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

    private async ValueTask<int?> FindInInboxAsync(string reference, GameConfiguration configuration, CancellationToken cancellationToken)
    {
        try
        {
            using var context = persistence.CreateNewPlayerContext(configuration);
            return await context.GetInboxEntryNumberAsync(reference, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            throw new AdminOperationException("The inbox couldn't be read, so nothing was sent. Retry it later.", AdminOperationErrorKind.Unavailable, exception);
        }
    }

    /// <summary>Puts the gift into the inbox and announces it with a letter.</summary>
    /// <returns>The number of the entry in the inbox; <c>null</c>, if it certainly wasn't added.</returns>
    /// <remarks>After an exception it's not known whether it was added.</remarks>
    private async ValueTask<int?> SendToInboxAsync(AccountCharacter recipient, CompensationGift gift, string campaign, string reference, GameConfiguration configuration, CancellationToken cancellationToken)
    {
        IReadOnlyList<TemporaryItem> items = gift.Item is { } item
            ? [GameMasterItemFactory.CreateItem(CharacterItemOperations.GetDefinition(configuration, item.Group, item.Number), item)]
            : [];
        var parcel = new InboxParcel(recipient.CharacterId!.Value, recipient.CharacterName!, null, campaign, reference, items, gift.Amount, GetCulture(recipient.LanguageIsoCode));
        InboxDelivery? delivery;
        try
        {
            delivery = await InboxSender.SendAsync(persistence, configuration, parcel, cancellationToken).ConfigureAwait(false);
        }
        catch (PersistenceConflictException exception)
        {
            logger.LogError(exception, "The gift of the campaign {Campaign} couldn't be put into the inbox of {Character}.", campaign, recipient.CharacterName);
            return null;
        }

        if (delivery?.Letter is { } letter)
        {
            try
            {
                await friends.ForwardLetterAsync(letter).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                // The gift and the letter are saved. The player sees the letter at the next login.
                logger.LogWarning(exception, "The letter about the gift couldn't be forwarded to {Character}.", recipient.CharacterName);
            }
        }

        return delivery?.Number;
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
