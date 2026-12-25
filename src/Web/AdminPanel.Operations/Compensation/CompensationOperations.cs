// <copyright file="CompensationOperations.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Operations.Compensation;

using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Threading;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.Administration;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Web.AdminPanel.Operations.Characters;

/// <summary>Sends a gift to many characters or accounts, but never twice for the same campaign.</summary>
/// <param name="persistence">The persistence provider.</param>
/// <param name="configurations">The configuration source.</param>
/// <param name="servers">The server registry.</param>
/// <param name="sender">The sender for a single recipient.</param>
/// <param name="deliveries">The repository of the deliveries.</param>
/// <param name="executor">The audit executor.</param>
/// <param name="confirmations">The preview coordinator.</param>
/// <param name="settings">The write policy.</param>
/// <param name="time">The clock.</param>
/// <param name="logger">The logger.</param>
public sealed class CompensationOperations(
    IPersistenceContextProvider persistence,
    IDataSource<GameConfiguration> configurations,
    IServerProvider servers,
    CompensationSender sender,
    ICompensationRepository deliveries,
    AdminOperationExecutor executor,
    AdminChangeConfirmation confirmations,
    AdminWriteSettings settings,
    TimeProvider time,
    ILogger<CompensationOperations> logger)
{
    private const string SendOperation = "compensation_send";
    private const int MaximumCampaignLength = 100;
    private const int MaximumCampaigns = 50;
    private const int MaximumMessageLength = 500;

    // Longer entries can't be names. They would only bloat the result.
    private const int MaximumNameLength = 20;

    // A delivery takes much less time, so an older one isn't running anymore.
    private static readonly TimeSpan MaximumDeliveryDuration = TimeSpan.FromMinutes(5);

    private static readonly JsonSerializerOptions GiftJson = new()
    {
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Gets the maximum number of recipients of one batch.</summary>
    public static int MaximumRecipients => 1000;

    /// <summary>Previews who gets a gift, or sends it to exactly the recipients of the preview.</summary>
    /// <param name="request">The request.</param>
    /// <param name="apply">Whether to send the gift of the confirmed preview.</param>
    /// <param name="confirmationToken">The preview token.</param>
    /// <param name="cancellationToken">The cancellation token. The recipients which didn't get the gift yet when it's cancelled remain ready.</param>
    /// <returns>The recipients with their status.</returns>
    [AdminOperation(AdminRole.Administrator, ReadOnly = false)]
    public async ValueTask<CompensationBatch> SendAsync(CompensationRequest request, bool apply, string? confirmationToken, CancellationToken cancellationToken)
    {
        var actor = await AdminChangeExecution.RequireAsync(executor, settings, AdminRoles.Administrator, cancellationToken).ConfigureAwait(false);
        using var read = new ConfigurationReadScope();
        await read.LoadAsync(persistence, configurations, cancellationToken).ConfigureAwait(false);
        request = Validate(request, read.Configuration);
        var giftJson = DescribeGift(request);
        var itemName = request.Gift.Item is { } item
            ? ItemDescription.Create(GameMasterItemFactory.CreateItem(CharacterItemOperations.GetDefinition(read.Configuration, item.Group, item.Number), item)).ToString()
            : null;

        List<CompensationRecipient> others;
        List<CompensationTarget> targets;
        using (apply ? await confirmations.Gate.LockAsync(cancellationToken).ConfigureAwait(false) : null)
        {
            (targets, others) = await this.FindTargetsAsync(request, read.Configuration, giftJson, cancellationToken).ConfigureAwait(false);
            var change = JsonSerializer.SerializeToNode(new { giftJson, recipients = targets.Select(target => target.Id) })!.AsObject();
            var arguments = new { request.Campaign, request.AreLoginNames };
            if (!apply)
            {
                var token = targets.Count == 0
                    ? null
                    : confirmations.Preview(actor, SendOperation, arguments, change)["confirmationToken"]!.GetValue<string>();
                return new CompensationBatch([.. targets.Select(target => ToRecipient(target, CompensationStatus.Ready)), .. others], token, itemName);
            }

            confirmations.Consume(actor, SendOperation, arguments, change, confirmationToken);
        }

        // The gate isn't held while the gifts are sent: this can take a while, and the reservation of each delivery
        // already prevents that somebody gets the gift twice. The recipients are part of the stored deliveries.
        var results = await executor.ExecuteAsync(
            AdminRoles.Administrator,
            SendOperation,
            new { request.Campaign, gift = giftJson, recipients = targets.Count },
            async _ => new SendResult(await this.SendAllAsync(request, targets, giftJson, actor.Name, read.Configuration, cancellationToken).ConfigureAwait(false)),
            cancellationToken).ConfigureAwait(false);
        return new CompensationBatch([.. results.Recipients, .. others], null, itemName);
    }

    /// <summary>Gets the names of the characters which are in the game, except the ones of bots.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The names of the characters.</returns>
    [AdminOperation(AdminRole.Viewer)]
    [NotExposedToAgents("players_list returns the characters which are online.")]
    public async ValueTask<IReadOnlyList<string>> GetOnlineCharactersAsync(CancellationToken cancellationToken)
    {
        await executor.RequireAsync(AdminRoles.Viewer, cancellationToken).ConfigureAwait(false);
        var names = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var server in servers.Servers.OfType<IGameServer>().Where(server => server.ServerState == ServerState.Started).OfType<IGameServerAdministration>())
        {
            foreach (var player in await server.GetPlayerSnapshotAsync(cancellationToken).ConfigureAwait(false))
            {
                if (player.CharacterId != Guid.Empty && !string.IsNullOrEmpty(player.Character))
                {
                    names.Add(player.Character);
                }
            }
        }

        // The game servers don't tell which players are bots.
        using var context = persistence.CreateNewPlayerContext(await configurations.GetOwnerAsync(cancellationToken: cancellationToken).ConfigureAwait(false));
        var players = await context.FindAccountCharactersAsync(names, false, cancellationToken).ConfigureAwait(false);
        names.IntersectWith(players.Select(player => player.CharacterName!));
        return names.ToList();
    }

    /// <summary>Gets the latest campaigns.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The campaigns, newest first.</returns>
    [AdminOperation(AdminRole.Administrator)]
    public async ValueTask<IReadOnlyList<CompensationCampaign>> GetCampaignsAsync(CancellationToken cancellationToken)
    {
        await executor.RequireAsync(AdminRoles.Administrator, cancellationToken).ConfigureAwait(false);
        return await deliveries.GetCampaignsAsync(MaximumCampaigns, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Gets all deliveries of a campaign.</summary>
    /// <param name="campaign">The name of the campaign.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The deliveries, ordered by the recipient.</returns>
    [AdminOperation(AdminRole.Administrator)]
    public async ValueTask<IReadOnlyList<CompensationDelivery>> GetDeliveriesAsync(string campaign, CancellationToken cancellationToken)
    {
        await executor.RequireAsync(AdminRoles.Administrator, cancellationToken).ConfigureAwait(false);
        return await deliveries.GetDeliveriesAsync(campaign, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Closes a delivery whose outcome isn't known, after an administrator checked whether the recipient has the gift.</summary>
    /// <param name="deliveryId">The identifier of the delivery.</param>
    /// <param name="wasDelivered">Whether the recipient has the gift. If not, it can be sent again.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    [AdminOperation(AdminRole.Administrator, ReadOnly = false)]
    public async ValueTask ResolveAsync(Guid deliveryId, bool wasDelivered, CancellationToken cancellationToken)
        => await executor.ExecuteAsync(
            AdminRoles.Administrator,
            "compensation_resolve",
            new { deliveryId, wasDelivered },
            async _ =>
            {
                var startedBefore = time.GetUtcNow().UtcDateTime - MaximumDeliveryDuration;
                if (!await deliveries.TryClosePendingAsync(deliveryId, wasDelivered ? CompensationOutcome.Delivered : CompensationOutcome.Failed, startedBefore, cancellationToken).ConfigureAwait(false))
                {
                    throw new AdminOperationException($"The outcome of the delivery is already known, or it was started less than {MaximumDeliveryDuration.TotalMinutes:0} minutes ago and could still be running.");
                }

                return new JsonObject { ["wasDelivered"] = wasDelivered };
            },
            cancellationToken).ConfigureAwait(false);

    private static CompensationRequest Validate(CompensationRequest request, GameConfiguration configuration)
    {
        var campaign = request.Campaign?.Trim() ?? string.Empty;
        if (campaign.Length is 0 or > MaximumCampaignLength || campaign.Any(char.IsControl))
        {
            throw new AdminOperationException($"The campaign needs a name of at most {MaximumCampaignLength} characters.", AdminOperationErrorKind.InvalidInput);
        }

        var gift = request.Gift;
        if (gift.Type == CompensationGiftType.Item)
        {
            if (gift.Item is not { } item
                || configuration.Items.FirstOrDefault(definition => definition.Group == item.Group && definition.Number == item.Number) is not { } definition
                || !GameMasterItemFactory.IsValid(definition, item))
            {
                throw new AdminOperationException("The item or one of its options is outside its configured definition.", AdminOperationErrorKind.InvalidInput);
            }

            gift = gift with { Amount = 0 };
        }
        else if (gift.Item is not null || gift.Amount <= 0 || !Enum.IsDefined(gift.Type))
        {
            throw new AdminOperationException("The gift needs a positive amount and no item.", AdminOperationErrorKind.InvalidInput);
        }
        else if (gift.Type == CompensationGiftType.Zen && gift.Amount > configuration.MaximumInventoryMoney)
        {
            // It could never be claimed from the inbox.
            throw new AdminOperationException($"An inventory can't hold more than {configuration.MaximumInventoryMoney} Zen.", AdminOperationErrorKind.InvalidInput);
        }
        else
        {
            // The gift is valid.
        }

        var recipients = request.Recipients.Select(name => name.Trim()).Where(name => name.Length > 0).Distinct(StringComparer.Ordinal).ToList();
        if (recipients.Count == 0 || recipients.Count > MaximumRecipients)
        {
            throw new AdminOperationException($"Add between 1 and {MaximumRecipients} recipients.", AdminOperationErrorKind.InvalidInput);
        }

        return request with { Campaign = campaign, Gift = gift, Recipients = recipients };
    }

    /// <summary>
    /// Describes the gift for the stored deliveries. For characters it also contains whether login names were used, because
    /// the same person could get the gift twice otherwise: once for the account and once for the character.
    /// </summary>
    private static string DescribeGift(CompensationRequest request)
        => JsonSerializer.Serialize(new { request.Gift.Type, request.Gift.Amount, request.Gift.Item, PerAccount = request.Gift.IsForAccount || request.AreLoginNames }, GiftJson);

    private static CompensationRecipient ToRecipient(CompensationTarget target, CompensationStatus status, string? message = null)
        => new(target.Name, target.LoginName, status, message);

    private static CompensationTarget CreateTarget(CompensationRequest request, IReadOnlyList<AccountCharacter> matches)
    {
        var first = matches[0];
        if (!request.AreLoginNames)
        {
            return new CompensationTarget(request.Gift.IsForAccount ? first.AccountId : first.CharacterId!.Value, first.CharacterName!, first.LoginName, matches);
        }

        var characters = matches.Where(match => match.CharacterId is not null).OrderByDescending(match => match.Experience).ThenBy(match => match.CharacterName, StringComparer.Ordinal).ToList();
        return new CompensationTarget(first.AccountId, first.LoginName, first.LoginName, characters);
    }

    private async ValueTask<(List<CompensationTarget> Targets, List<CompensationRecipient> Others)> FindTargetsAsync(CompensationRequest request, GameConfiguration configuration, string giftJson, CancellationToken cancellationToken)
    {
        var known = (await this.GetStoredAsync(request.Campaign, cancellationToken).ConfigureAwait(false)).ToDictionary(delivery => delivery.RecipientId);
        if (known.Values.FirstOrDefault(delivery => delivery.GiftJson != giftJson) is { } other)
        {
            throw new AdminOperationException($"The campaign '{other.Campaign}' was already used for another gift or kind of recipients: {other.GiftJson}. Use another name.");
        }

        using var context = persistence.CreateNewPlayerContext(configuration);
        var names = request.Recipients.Where(name => name.Length <= MaximumNameLength).ToList();
        var matches = await context.FindAccountCharactersAsync(names, request.AreLoginNames, cancellationToken).ConfigureAwait(false);

        // Each group is one existing character or account.
        var byName = matches.GroupBy(match => (Name: request.AreLoginNames ? match.LoginName : match.CharacterName!, match.AccountId))
            .ToLookup(group => group.Key.Name, group => group.ToList(), StringComparer.OrdinalIgnoreCase);
        var targets = new Dictionary<Guid, CompensationTarget>();
        var others = new Dictionary<string, CompensationRecipient>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in request.Recipients)
        {
            var candidates = byName[name].ToList();
            var exact = candidates.FirstOrDefault(candidate => (request.AreLoginNames ? candidate[0].LoginName : candidate[0].CharacterName) == name);
            if (exact is null && candidates.Count != 1)
            {
                var shownName = name.Length <= MaximumNameLength ? name : name[..MaximumNameLength];
                others.TryAdd(shownName, new CompensationRecipient(shownName, null, candidates.Count == 0 ? CompensationStatus.NotFound : CompensationStatus.Ambiguous));
                continue;
            }

            var target = CreateTarget(request, exact ?? candidates[0]);
            targets.TryAdd(target.Id, target);
        }

        var handled = targets.Values.Where(target => known.TryGetValue(target.Id, out var delivery) && delivery.Outcome != CompensationOutcome.Failed).ToList();
        return (targets.Values.Except(handled).ToList(), [.. handled.Select(target => ToRecipient(target, CompensationStatus.AlreadyHandled)), .. others.Values]);
    }

    private async ValueTask<IReadOnlyList<CompensationDelivery>> GetStoredAsync(string campaign, CancellationToken cancellationToken)
    {
        try
        {
            return await deliveries.GetDeliveriesAsync(campaign, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not (AdminOperationException or OperationCanceledException))
        {
            throw new AdminOperationException("The previous deliveries can't be read, so nothing was sent. Check the admin database connection.", AdminOperationErrorKind.Unavailable, exception);
        }
    }

    private async ValueTask<IReadOnlyList<CompensationRecipient>> SendAllAsync(CompensationRequest request, IReadOnlyList<CompensationTarget> targets, string giftJson, string sentBy, GameConfiguration configuration, CancellationToken cancellationToken)
    {
        var results = new List<CompensationRecipient>();
        foreach (var target in targets)
        {
            // A started delivery isn't cancelled, because its outcome would be unknown.
            results.Add(cancellationToken.IsCancellationRequested
                ? ToRecipient(target, CompensationStatus.Ready)
                : await this.SendToAsync(request, target, giftJson, sentBy, configuration).ConfigureAwait(false));
        }

        return results;
    }

    private async ValueTask<CompensationRecipient> SendToAsync(CompensationRequest request, CompensationTarget target, string giftJson, string sentBy, GameConfiguration configuration)
    {
        CompensationReservation reservation;
        var attempt = new CompensationDelivery
        {
            Id = Guid.NewGuid(),
            Campaign = request.Campaign,
            CampaignKey = CompensationDelivery.GetCampaignKey(request.Campaign),
            RecipientId = target.Id,
            RecipientName = target.Name,
            GiftJson = giftJson,
            SentBy = sentBy,
            StartedAt = time.GetUtcNow().UtcDateTime,
        };
        using var reserveTimeout = new CancellationTokenSource(TimeSpan.FromMinutes(1));
        try
        {
            reservation = await deliveries.TryReserveAsync(attempt, reserveTimeout.Token).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "The delivery to {Recipient} for the campaign {Campaign} couldn't be stored, so nothing was sent.", target.Name, request.Campaign);
            return await this.ReleaseAttemptAsync(target, attempt).ConfigureAwait(false);
        }

        if (reservation.HasOtherGift)
        {
            return ToRecipient(target, CompensationStatus.Failed, "Another gift was sent under the name of this campaign in the meantime, so nothing was sent. Use another name.");
        }

        if (reservation.DeliveryId is not { } deliveryId)
        {
            return ToRecipient(target, CompensationStatus.AlreadyHandled);
        }

        CompensationRecipient result;
        try
        {
            // The reservation could have waited for the one of another administrator, which must not shorten this time.
            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(1));
            var inboxNumber = await sender.SendAsync(target, request.Gift, request.Campaign, deliveryId, sentBy, configuration, timeout.Token).ConfigureAwait(false);
            result = inboxNumber is null
                ? ToRecipient(target, CompensationStatus.Delivered)
                : ToRecipient(target, CompensationStatus.Inbox, $"The character can't get it directly now. It waits as #{inboxNumber} in its inbox.");
        }
        catch (AdminOperationException exception) when (exception.Kind != AdminOperationErrorKind.Uncertain)
        {
            result = ToRecipient(target, CompensationStatus.Failed, exception.Message);
        }
        catch (Exception exception)
        {
            // The stored delivery stays pending, so that a retry can't send the gift a second time.
            logger.LogError(exception, "It's unknown whether {Recipient} got the gift of the campaign {Campaign}.", target.Name, request.Campaign);
            return ToRecipient(target, CompensationStatus.Unclear, "It's unknown whether the gift arrived. Check it, and then resolve the delivery.");
        }

        try
        {
            using var completeTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await deliveries.CompleteAsync(deliveryId, result.Status == CompensationStatus.Failed ? CompensationOutcome.Failed : CompensationOutcome.Delivered, result.Message is { Length: > MaximumMessageLength } message ? message[..MaximumMessageLength] : result.Message, completeTimeout.Token).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            // It stays pending, which blocks further deliveries as well.
            logger.LogError(exception, "The outcome {Status} of the delivery to {Recipient} for the campaign {Campaign} couldn't be stored.", result.Status, target.Name, request.Campaign);
        }

        return result;
    }

    /// <summary>
    /// Releases the reservation of an attempt which sent nothing. The reservation may have been stored although it failed,
    /// e.g. when the connection was lost after the commit, and would block the recipient.
    /// </summary>
    private async ValueTask<CompensationRecipient> ReleaseAttemptAsync(CompensationTarget target, CompensationDelivery attempt)
    {
        const string failure = "The delivery couldn't be stored, so nothing was sent.";
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var stored = (await deliveries.GetDeliveriesAsync(attempt.Campaign, timeout.Token).ConfigureAwait(false)).FirstOrDefault(delivery => delivery.RecipientId == target.Id);
            if (stored is null || stored.Outcome == CompensationOutcome.Failed)
            {
                return ToRecipient(target, CompensationStatus.Failed, failure);
            }

            // A repeated attempt keeps the identifier of the first one. The database stores the time in microseconds.
            var isOwn = stored.Outcome == CompensationOutcome.Pending
                && (stored.Id == attempt.Id || (stored.SentBy == attempt.SentBy && (stored.StartedAt - attempt.StartedAt).Duration() <= TimeSpan.FromMicroseconds(1)));
            if (!isOwn)
            {
                return ToRecipient(target, CompensationStatus.AlreadyHandled);
            }

            await deliveries.CompleteAsync(stored.Id, CompensationOutcome.Failed, failure, timeout.Token).ConfigureAwait(false);
            return ToRecipient(target, CompensationStatus.Failed, failure);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "It's unknown whether the delivery to {Recipient} for the campaign {Campaign} was stored.", target.Name, attempt.Campaign);
            return ToRecipient(target, CompensationStatus.Unclear, "This attempt sent nothing, but the delivery may have been stored. If the campaign shows it as unclear, allow a retry.");
        }
    }

    private sealed record SendResult(IReadOnlyList<CompensationRecipient> Recipients);
}
