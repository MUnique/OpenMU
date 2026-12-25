// <copyright file="PlayerInMemoryContext.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.InMemory;

using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using MUnique.OpenMU.Persistence.BasicModel;
using Nito.AsyncEx;

/// <summary>
/// In-memory context implementation for <see cref="IPlayerContext"/>.
/// </summary>
public class PlayerInMemoryContext : InMemoryContext, IPlayerContext
{
    // All contexts of one in-memory database share this lock.
    private static readonly ConditionalWeakTable<InMemoryRepositoryProvider, AsyncLock> LinkLocks = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="PlayerInMemoryContext"/> class.
    /// </summary>
    /// <param name="provider">The manager which holds the memory repositories.</param>
    public PlayerInMemoryContext(InMemoryRepositoryProvider provider)
        : base(provider)
    {
    }

    /// <inheritdoc/>
    public async ValueTask<MUnique.OpenMU.DataModel.Entities.LetterBody?> GetLetterBodyByHeaderIdAsync(Guid headerId, CancellationToken cancellationToken = default)
    {
        var allLetters = await this.Provider.GetRepository<LetterBody>().GetAllAsync(cancellationToken).ConfigureAwait(false);
        return allLetters.FirstOrDefault(body => body.Header.Id == headerId);
    }

    /// <inheritdoc/>
    public async ValueTask<MUnique.OpenMU.DataModel.Entities.AccountState?> AuthenticateAsync(string loginName, string password, CancellationToken cancellationToken = default)
    {
        var allAccounts = await this.Provider.GetRepository<Account>().GetAllAsync(cancellationToken).ConfigureAwait(false);
        var account = allAccounts.FirstOrDefault(a => a.LoginName == loginName && BCrypt.Net.BCrypt.Verify(password, a.PasswordHash));
        return account?.State;
    }

    /// <inheritdoc/>
    public async ValueTask<MUnique.OpenMU.DataModel.Entities.Account?> GetAccountByLoginNameAsync(string loginName, string password, CancellationToken cancellationToken = default)
    {
        var allAccounts = await this.Provider.GetRepository<Account>().GetAllAsync(cancellationToken).ConfigureAwait(false);
        return allAccounts.FirstOrDefault(account => account.LoginName == loginName && BCrypt.Net.BCrypt.Verify(password, account.PasswordHash));
    }

    /// <inheritdoc/>
    public async ValueTask<MUnique.OpenMU.DataModel.Entities.Account?> GetAccountByLoginNameAsync(string loginName, CancellationToken cancellationToken = default)
    {
        var allAccounts = await this.Provider.GetRepository<Account>().GetAllAsync(cancellationToken).ConfigureAwait(false);
        return allAccounts.FirstOrDefault(account => account.LoginName == loginName);
    }

    /// <inheritdoc/>
    public async ValueTask<IEnumerable<MUnique.OpenMU.DataModel.Entities.Account>> GetAccountsOrderedByLoginNameAsync(int skip, int count, CancellationToken cancellationToken = default)
    {
        var allAccounts = await this.Provider.GetRepository<Account>().GetAllAsync(cancellationToken).ConfigureAwait(false);
        return allAccounts.OrderBy(a => a.LoginName).Skip(skip).Take(count);
    }

    /// <inheritdoc/>
    public async ValueTask<AccountStatistics> GetAccountStatisticsAsync(DateTime registeredSince, CancellationToken cancellationToken = default)
    {
        var allAccounts = await this.Provider.GetRepository<Account>().GetAllAsync(cancellationToken).ConfigureAwait(false);
        var accounts = allAccounts.Where(a => !a.IsTemplate && !a.IsBot).ToList();
        return new AccountStatistics(
            accounts.Count,
            accounts.Count(a => a.RegistrationDate >= registeredSince),
            accounts.Count(a => a.State is MUnique.OpenMU.DataModel.Entities.AccountState.Banned or MUnique.OpenMU.DataModel.Entities.AccountState.TemporarilyBanned),
            accounts.Sum(a => a.Characters.Count));
    }

    /// <inheritdoc/>
    public async ValueTask<IReadOnlyList<MiniGameRankingSummary>> GetMiniGameLeaderboardAsync(IReadOnlyCollection<Guid> miniGameIds, DateTime? since, int count, CancellationToken cancellationToken = default)
    {
        var allAccounts = await this.Provider.GetRepository<Account>().GetAllAsync(cancellationToken).ConfigureAwait(false);
        var characters = allAccounts
            .Where(a => !a.IsTemplate && !a.IsBot)
            .SelectMany(a => a.Characters)
            .ToDictionary(c => c.GetId());
        var entries = await this.Provider.GetRepository<MiniGameRankingEntry>().GetAllAsync(cancellationToken).ConfigureAwait(false);
        return entries
            .Where(e => e.MiniGame is { } miniGame && miniGameIds.Contains(miniGame.GetId()) && (since is null || e.Timestamp >= since))
            .Where(e => e.Character is not null)
            .GroupBy(e => e.Character!.GetId())
            .Where(g => characters.ContainsKey(g.Key))
            .Select(g =>
            {
                var character = characters[g.Key];
                return new MiniGameRankingSummary(g.Key, character.Name, character.CharacterClass?.GetId(), g.Sum(e => (long)e.Score), g.Max(e => e.Score), g.Count());
            })
            .OrderByDescending(s => s.TotalScore)
            .ThenByDescending(s => s.BestScore)
            .ThenBy(s => s.CharacterName)
            .Take(count)
            .ToList();
    }

    /// <inheritdoc/>
    public async ValueTask<IEnumerable<MUnique.OpenMU.DataModel.Entities.Account>> SearchAccountsAsync(string searchTerm, int skip, int count, CancellationToken cancellationToken = default)
    {
        var allAccounts = await this.Provider.GetRepository<Account>().GetAllAsync(cancellationToken).ConfigureAwait(false);
        return allAccounts
            .Where(a => a.LoginName.Contains(searchTerm, StringComparison.InvariantCultureIgnoreCase)
                        || a.Characters.Any(c => c.Name.Contains(searchTerm, StringComparison.InvariantCultureIgnoreCase)))
            .OrderBy(a => a.LoginName)
            .Skip(skip)
            .Take(count);
    }

    /// <inheritdoc />
    public async ValueTask<(IReadOnlyList<DataModel.Entities.Account> Accounts, int Total)> SearchAccountPageAsync(string text, DataModel.Entities.AccountState? state, int offset, int limit, CancellationToken cancellationToken = default)
    {
        var accounts = await this.Provider.GetRepository<Account>().GetAllAsync(cancellationToken).ConfigureAwait(false);
        var matches = accounts.Where(a => (state == null || a.State == state)
            && (a.LoginName.Contains(text, StringComparison.OrdinalIgnoreCase) || a.EMail.Contains(text, StringComparison.OrdinalIgnoreCase)
                || a.Characters.Any(c => c.Name.Contains(text, StringComparison.OrdinalIgnoreCase)))).OrderBy(a => a.LoginName).ThenBy(a => a.GetId()).ToList();
        return (matches.Skip(offset).Take(limit).ToList(), matches.Count);
    }

    /// <inheritdoc/>
    public async ValueTask<DateTime?> GetAccountBanUntilAsync(string loginName, CancellationToken cancellationToken = default)
    {
        var accounts = await this.Provider.GetRepository<Account>().GetAllAsync(cancellationToken).ConfigureAwait(false);
        return accounts.FirstOrDefault(a => a.LoginName == loginName)?.BanUntil;
    }

    /// <inheritdoc/>
    public async ValueTask<(IReadOnlyList<DataModel.Entities.Account> Accounts, int Total)> GetBannedAccountsAsync(int offset, int limit, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var accounts = await this.Provider.GetRepository<Account>().GetAllAsync(cancellationToken).ConfigureAwait(false);
        var matches = accounts
            .Where(a => a.State == DataModel.Entities.AccountState.Banned
                || (a.State == DataModel.Entities.AccountState.TemporarilyBanned && (a.BanUntil is null || a.BanUntil > now)))
            .OrderBy(a => a.State == DataModel.Entities.AccountState.TemporarilyBanned ? 0 : 1)
            .ThenBy(a => a.BanUntil ?? DateTime.MaxValue)
            .ThenBy(a => a.LoginName, StringComparer.Ordinal)
            .ToList();
        return (matches.Skip(offset).Take(limit).ToList(), matches.Count);
    }

    /// <inheritdoc/>
    public async ValueTask<bool> CanSaveLetterAsync(Interfaces.LetterHeader letterHeader, CancellationToken cancellationToken = default)
    {
        return true;
    }

    /// <inheritdoc />
    public async ValueTask<bool> TrySetLetterReceiverAsync(Interfaces.LetterHeader letterHeader, Guid characterId, CancellationToken cancellationToken = default)
    {
        var accounts = await this.Provider.GetRepository<Account>().GetAllAsync(cancellationToken).ConfigureAwait(false);
        if (accounts.SelectMany(account => account.Characters).FirstOrDefault(character => character.Id == characterId) is not { } receiver)
        {
            return false;
        }

        letterHeader.ReceiverName = receiver.Name;
        return true;
    }

    /// <inheritdoc />
    public async ValueTask<bool> TryDeleteCharacterAsync(Guid characterId, CancellationToken cancellationToken = default)
    {
        if ((await this.GetUnclaimedInboxEntriesAsync(characterId, cancellationToken).ConfigureAwait(false)).Count > 0)
        {
            return false;
        }

        var accounts = await this.Provider.GetRepository<Account>().GetAllAsync(cancellationToken).ConfigureAwait(false);
        if (accounts.FirstOrDefault(account => account.Characters.Any(character => character.Id == characterId)) is { } owner)
        {
            var character = owner.Characters.First(c => c.Id == characterId);
            owner.Characters.Remove(character);
            await this.DeleteAsync(character).ConfigureAwait(false);
        }

        return true;
    }

    /// <inheritdoc />
    public async ValueTask<DataModel.Entities.Account?> GetAccountByCharacterNameAsync(string characterName, CancellationToken cancellationToken = default)
    {
        var allAccounts = await this.Provider.GetRepository<Account>().GetAllAsync(cancellationToken).ConfigureAwait(false);
        return allAccounts.FirstOrDefault(account => account.Characters.Any(c => c.Name == characterName));
    }

    /// <inheritdoc />
    public async ValueTask<Guid?> GetAccountIdByCharacterNameAsync(string characterName, CancellationToken cancellationToken = default)
    {
        var account = await this.GetAccountByCharacterNameAsync(characterName, cancellationToken).ConfigureAwait(false);
        return account?.GetId();
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<DataModel.Entities.CastleSiegePendingReward>> GetPendingCastleSiegeRewardsAsync(
        Guid characterId,
        CancellationToken cancellationToken = default)
    {
        var pendingRewards = await this.Provider.GetRepository<CastleSiegePendingReward>()
            .GetAllAsync(cancellationToken)
            .ConfigureAwait(false);
        return pendingRewards.Where(reward => reward.CharacterId == characterId).ToList();
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<DataModel.Entities.CashShopStorageItem>> GetCashShopStorageItemsAsync(
        Guid accountId,
        CancellationToken cancellationToken = default)
    {
        var items = await this.Provider.GetRepository<CashShopStorageItem>()
            .GetAllAsync(cancellationToken)
            .ConfigureAwait(false);
        return items
            .Where(item => item.AccountId == accountId)
            .OrderBy(item => item.AddedAt)
            .ThenBy(item => item.Id)
            .ToList();
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<DataModel.Entities.InboxEntry>> GetUnclaimedInboxEntriesAsync(
        Guid characterId,
        CancellationToken cancellationToken = default)
    {
        var entries = await this.Provider.GetRepository<InboxEntry>().GetAllAsync(cancellationToken).ConfigureAwait(false);
        return entries.Where(entry => entry.CharacterId == characterId && entry.ClaimedAt is null).OrderBy(entry => entry.Number).ToList();
    }

    /// <inheritdoc />
    public async ValueTask<int?> GetInboxEntryNumberAsync(string reference, CancellationToken cancellationToken = default)
    {
        var entries = await this.Provider.GetRepository<InboxEntry>().GetAllAsync(cancellationToken).ConfigureAwait(false);
        return entries.FirstOrDefault(entry => entry.Reference == reference)?.Number;
    }

    /// <inheritdoc />
    public async ValueTask<int> GetNextInboxNumberAsync(Guid characterId, CancellationToken cancellationToken = default)
    {
        var entries = await this.Provider.GetRepository<InboxEntry>().GetAllAsync(cancellationToken).ConfigureAwait(false);
        return entries.Where(entry => entry.CharacterId == characterId).Select(entry => entry.Number).DefaultIfEmpty().Max() + 1;
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<DataModel.Entities.CashShopCoinGrant>> GetPendingCashShopCoinGrantsAsync(
        Guid accountId,
        CancellationToken cancellationToken = default)
    {
        var grants = await this.Provider.GetRepository<CashShopCoinGrant>()
            .GetAllAsync(cancellationToken)
            .ConfigureAwait(false);
        return grants
            .Where(grant => grant.AccountId == accountId && grant.AppliedAt is null)
            .OrderBy(grant => grant.CreatedAt)
            .ToList();
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<DataModel.Entities.CashShopCoinGrant>> GetLatestCashShopCoinGrantsAsync(
        Guid accountId,
        int maximumCount,
        CancellationToken cancellationToken = default)
    {
        var grants = await this.Provider.GetRepository<CashShopCoinGrant>()
            .GetAllAsync(cancellationToken)
            .ConfigureAwait(false);
        return grants
            .Where(grant => grant.AccountId == accountId)
            .OrderByDescending(grant => grant.CreatedAt)
            .Take(maximumCount)
            .ToList();
    }

    /// <inheritdoc />
    public async ValueTask<DataModel.Entities.CashShopCoinGrant?> GetCashShopCoinGrantByReferenceAsync(
        string reference,
        CancellationToken cancellationToken = default)
    {
        var grants = await this.Provider.GetRepository<CashShopCoinGrant>()
            .GetAllAsync(cancellationToken)
            .ConfigureAwait(false);
        return grants.FirstOrDefault(grant => grant.Reference == reference);
    }

    /// <inheritdoc />
    public async ValueTask<Guid?> GetAccountIdByLoginNameAsync(string loginName, CancellationToken cancellationToken = default)
    {
        var accounts = await this.Provider.GetRepository<Account>()
            .GetAllAsync(cancellationToken)
            .ConfigureAwait(false);
        return accounts.FirstOrDefault(account => account.LoginName == loginName)?.Id;
    }

    /// <inheritdoc />
    public async ValueTask<DataModel.Entities.CharacterStatus?> GetCharacterStatusAsync(string characterName, CancellationToken cancellationToken = default)
    {
        var characters = await this.Provider.GetRepository<Character>()
            .GetAllAsync(cancellationToken)
            .ConfigureAwait(false);
        return characters.FirstOrDefault(character => character.Name == characterName)?.CharacterStatus;
    }

    /// <inheritdoc />
    public async ValueTask<DateTime?> GetAccountChatBanUntilAsync(
        Guid accountId,
        CancellationToken cancellationToken = default)
    {
        var accounts = await this.Provider.GetRepository<Account>()
            .GetAllAsync(cancellationToken)
            .ConfigureAwait(false);
        return accounts.FirstOrDefault(account => account.Id == accountId)?.ChatBanUntil;
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<DataModel.Entities.GuildChatBinding>> GetGuildChatBindingsAsync(
        Guid guildId,
        Guid allianceMasterGuildId,
        CancellationToken cancellationToken = default)
    {
        var bindings = await this.Provider.GetRepository<GuildChatBinding>()
            .GetAllAsync(cancellationToken)
            .ConfigureAwait(false);
        return bindings
            .Where(binding => (binding.GuildId == guildId && binding.Scope == DataModel.Entities.GuildChatScope.Guild)
                              || (binding.GuildId == allianceMasterGuildId && binding.Scope == DataModel.Entities.GuildChatScope.Alliance))
            .Cast<DataModel.Entities.GuildChatBinding>()
            .ToList();
    }

    /// <inheritdoc />
    public async ValueTask<(Guid AccountId, string? CharacterName, string? PreviousUserId)?> TryLinkAccountAsync(
        string provider,
        string codeHash,
        DateTime nowUtc,
        string externalUserId,
        string externalUserName,
        CancellationToken cancellationToken)
    {
        using var l = await GetProviderLock(this.Provider).LockAsync(cancellationToken).ConfigureAwait(false);
        if (await this.GetAccountExternalLinkByCodeAsync(provider, codeHash, cancellationToken).ConfigureAwait(false) is not { } link
            || link.CodeExpiresAt is not { } expiresAt || expiresAt < nowUtc)
        {
            return null;
        }

        if (await this.GetAccountExternalLinkByUserAsync(provider, externalUserId, cancellationToken).ConfigureAwait(false) is { } previous
            && previous.AccountId != link.AccountId)
        {
            await this.DeleteAsync(previous).ConfigureAwait(false);
        }

        var previousUserId = link.ExternalUserId;
        link.ExternalUserId = externalUserId;
        link.ExternalUserName = externalUserName;
        link.LinkedAt = nowUtc;
        link.CodeHash = null;
        link.CodeExpiresAt = null;
        await this.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return (link.AccountId, link.CharacterName, previousUserId == externalUserId ? null : previousUserId);
    }

    /// <inheritdoc />
    public async ValueTask<DataModel.Entities.AccountExternalLink?> GetAccountExternalLinkAsync(
        Guid accountId,
        string provider,
        CancellationToken cancellationToken = default)
    {
        var links = await this.Provider.GetRepository<AccountExternalLink>()
            .GetAllAsync(cancellationToken)
            .ConfigureAwait(false);
        return links.FirstOrDefault(link => link.AccountId == accountId && link.Provider == provider);
    }

    /// <inheritdoc />
    public async ValueTask<DataModel.Entities.AccountExternalLink?> GetAccountExternalLinkByUserAsync(
        string provider,
        string externalUserId,
        CancellationToken cancellationToken = default)
    {
        var links = await this.Provider.GetRepository<AccountExternalLink>()
            .GetAllAsync(cancellationToken)
            .ConfigureAwait(false);
        return links.FirstOrDefault(link => link.Provider == provider && link.ExternalUserId == externalUserId);
    }

    /// <inheritdoc />
    public async ValueTask<DataModel.Entities.AccountExternalLink?> GetAccountExternalLinkByCodeAsync(
        string provider,
        string codeHash,
        CancellationToken cancellationToken = default)
    {
        var links = await this.Provider.GetRepository<AccountExternalLink>()
            .GetAllAsync(cancellationToken)
            .ConfigureAwait(false);
        return links.FirstOrDefault(link => link.Provider == provider && link.CodeHash == codeHash);
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyDictionary<string, Guid>> GetAccountIdsByCharacterNamesAsync(
        IReadOnlyCollection<string> characterNames,
        CancellationToken cancellationToken = default)
    {
        var accounts = await this.Provider.GetRepository<Account>()
            .GetAllAsync(cancellationToken)
            .ConfigureAwait(false);
        var result = new Dictionary<string, Guid>();
        foreach (var account in accounts)
        {
            foreach (var character in account.Characters.Where(c => characterNames.Contains(c.Name)))
            {
                result[character.Name] = account.Id;
            }
        }

        return result;
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<AccountCharacter>> FindAccountCharactersAsync(
        IReadOnlyCollection<string> names,
        bool areLoginNames,
        CancellationToken cancellationToken = default)
    {
        var accounts = await this.Provider.GetRepository<Account>()
            .GetAllAsync(cancellationToken)
            .ConfigureAwait(false);
        var nameSet = names.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return accounts.Where(account => !account.IsBot && !account.IsTemplate).SelectMany(account => areLoginNames
                ? account.Characters.DefaultIfEmpty().Where(_ => nameSet.Contains(account.LoginName)).Select(character => Create(account, character))
                : account.Characters.Where(character => nameSet.Contains(character.Name)).Select(character => Create(account, character)))
            .ToList();

        static AccountCharacter Create(Account account, MUnique.OpenMU.DataModel.Entities.Character? character)
            => new(account.Id, account.LoginName, character?.GetId(), character?.Name, character?.Experience ?? 0, account.LanguageIsoCode);
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<DataModel.Entities.AccountExternalLink>> GetAccountExternalLinksAsync(
        string provider,
        IReadOnlyCollection<Guid> accountIds,
        CancellationToken cancellationToken = default)
    {
        var links = await this.Provider.GetRepository<AccountExternalLink>()
            .GetAllAsync(cancellationToken)
            .ConfigureAwait(false);
        return links.Where(link => link.Provider == provider && accountIds.Contains(link.AccountId)).ToList();
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<DataModel.Entities.AccountExternalLink>> GetAccountExternalLinksAsync(
        Guid accountId,
        CancellationToken cancellationToken = default)
    {
        var links = await this.Provider.GetRepository<AccountExternalLink>()
            .GetAllAsync(cancellationToken)
            .ConfigureAwait(false);
        return links.Where(link => link.AccountId == accountId).OrderBy(link => link.Provider).ToList();
    }

    /// <inheritdoc />
    public async ValueTask<(string LoginName, DataModel.Entities.AccountState State)?> GetAccountLoginStateAsync(
        Guid accountId,
        CancellationToken cancellationToken = default)
    {
        var accounts = await this.Provider.GetRepository<Account>()
            .GetAllAsync(cancellationToken)
            .ConfigureAwait(false);
        return accounts.FirstOrDefault(account => account.Id == accountId) is { } found
            ? (found.LoginName, found.State)
            : null;
    }

    /// <inheritdoc />
    public async ValueTask<DataModel.Entities.LoginTicket?> GetLoginTicketByHashAsync(
        string tokenHash,
        CancellationToken cancellationToken = default)
    {
        using var l = await GetProviderLock(this.Provider).LockAsync(cancellationToken).ConfigureAwait(false);
        var tickets = await this.Provider.GetRepository<LoginTicket>()
            .GetAllAsync(cancellationToken)
            .ConfigureAwait(false);
        return tickets.FirstOrDefault(ticket => ticket.TokenHash == tokenHash);
    }

    /// <inheritdoc />
    public async ValueTask<bool> TryUseLoginTicketAsync(
        Guid ticketId,
        DateTime nowUtc,
        CancellationToken cancellationToken = default)
    {
        using var l = await GetProviderLock(this.Provider).LockAsync(cancellationToken).ConfigureAwait(false);
        var tickets = await this.Provider.GetRepository<LoginTicket>()
            .GetAllAsync(cancellationToken)
            .ConfigureAwait(false);
        if (tickets.FirstOrDefault(ticket => ticket.Id == ticketId) is not { UsedAt: null } ticket
            || ticket.ExpiresAt <= nowUtc)
        {
            return false;
        }

        ticket.UsedAt = nowUtc;
        return true;
    }

    /// <inheritdoc />
    public async ValueTask<bool> TryAddLoginTicketAsync(
        Guid accountId,
        string tokenHash,
        DateTime createdAtUtc,
        DateTime expiresAtUtc,
        int maximumUnexpired,
        CancellationToken cancellationToken = default)
    {
        using var l = await GetProviderLock(this.Provider).LockAsync(cancellationToken).ConfigureAwait(false);
        var tickets = await this.Provider.GetRepository<LoginTicket>()
            .GetAllAsync(cancellationToken)
            .ConfigureAwait(false);
        if (tickets.Count(ticket => ticket.AccountId == accountId && ticket.ExpiresAt > createdAtUtc) >= maximumUnexpired)
        {
            return false;
        }

        var ticket = this.CreateNew<LoginTicket>();
        ticket.AccountId = accountId;
        ticket.TokenHash = tokenHash;
        ticket.CreatedAt = createdAtUtc;
        ticket.ExpiresAt = expiresAtUtc;
        return true;
    }

    /// <inheritdoc />
    public async ValueTask DeleteExpiredLoginTicketsAsync(
        DateTime nowUtc,
        CancellationToken cancellationToken = default)
    {
        using var l = await GetProviderLock(this.Provider).LockAsync(cancellationToken).ConfigureAwait(false);
        var repository = this.Provider.GetRepository<LoginTicket>();
        var tickets = await repository.GetAllAsync(cancellationToken).ConfigureAwait(false);
        foreach (var expired in tickets.Where(ticket => ticket.ExpiresAt <= nowUtc).ToList())
        {
            await repository.DeleteAsync(expired).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async ValueTask<DataModel.Entities.GensMember?> GetGensMemberAsync(
        Guid characterId,
        CancellationToken cancellationToken = default)
    {
        var members = await this.Provider.GetRepository<GensMember>()
            .GetAllAsync(cancellationToken)
            .ConfigureAwait(false);
        return members.FirstOrDefault(member => member.CharacterId == characterId);
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<CharacterSummary>> GetCharacterRankingAsync(
        Guid levelAttributeId,
        Guid masterLevelAttributeId,
        Guid resetsAttributeId,
        int count,
        IReadOnlyCollection<Guid>? characterClassIds = null,
        CancellationToken cancellationToken = default)
    {
        var accounts = await this.Provider.GetRepository<Account>()
            .GetAllAsync(cancellationToken)
            .ConfigureAwait(false);

        return accounts
            .Where(account => !account.IsBot && !account.IsTemplate)
            .SelectMany(account => account.Characters)
            .Where(character => character.CharacterStatus == DataModel.Entities.CharacterStatus.Normal)
            .Where(character => characterClassIds is null || (character.CharacterClass is { } characterClass && characterClassIds.Contains(characterClass.GetId())))
            .OrderByDescending(character => GetValue(character, resetsAttributeId))
            .ThenByDescending(character => GetValue(character, masterLevelAttributeId))
            .ThenByDescending(character => GetValue(character, levelAttributeId))
            .ThenByDescending(character => character.MasterExperience)
            .ThenByDescending(character => character.Experience)
            .Take(count)
            .Select(character => ToSummary(character, levelAttributeId, masterLevelAttributeId, resetsAttributeId))
            .ToList();
    }

    /// <inheritdoc />
    public async ValueTask<CharacterSummary?> GetCharacterSummaryAsync(
        string characterName,
        Guid levelAttributeId,
        Guid masterLevelAttributeId,
        Guid resetsAttributeId,
        CancellationToken cancellationToken = default)
    {
        var accounts = await this.Provider.GetRepository<Account>()
            .GetAllAsync(cancellationToken)
            .ConfigureAwait(false);

        return accounts
            .SelectMany(account => account.Characters)
            .Where(character => character.Name == characterName)
            .Select(character => ToSummary(character, levelAttributeId, masterLevelAttributeId, resetsAttributeId))
            .FirstOrDefault();
    }

    /// <inheritdoc />
    public async ValueTask<DataModel.Entities.Character?> GetRankedCharacterAsync(string characterName, CancellationToken cancellationToken = default)
    {
        var accounts = await this.Provider.GetRepository<Account>()
            .GetAllAsync(cancellationToken)
            .ConfigureAwait(false);

        return accounts
            .Where(account => !account.IsBot && !account.IsTemplate)
            .SelectMany(account => account.Characters)
            .FirstOrDefault(character => character.Name == characterName && character.CharacterStatus == DataModel.Entities.CharacterStatus.Normal);
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyCollection<Guid>> GetDropItemGroupIdsOfCharactersAsync(CancellationToken cancellationToken = default)
    {
        var accounts = await this.Provider.GetRepository<Account>()
            .GetAllAsync(cancellationToken)
            .ConfigureAwait(false);
        return accounts
            .SelectMany(account => account.Characters)
            .SelectMany(character => character.DropItemGroups)
            .Select(group => group.GetId())
            .ToHashSet();
    }

    /// <inheritdoc />
    public async ValueTask<DataModel.Entities.GensAbuse?> GetGensAbuseAsync(
        Guid killerId,
        Guid victimId,
        CancellationToken cancellationToken = default)
    {
        var abuses = await this.Provider.GetRepository<GensAbuse>()
            .GetAllAsync(cancellationToken)
            .ConfigureAwait(false);
        return abuses.FirstOrDefault(abuse => abuse.KillerId == killerId && abuse.VictimId == victimId);
    }

    private static AsyncLock GetProviderLock(InMemoryRepositoryProvider provider) => LinkLocks.GetValue(provider, _ => new AsyncLock());

    private static float GetValue(DataModel.Entities.Character character, Guid attributeId)
        => character.Attributes.FirstOrDefault(a => a.Definition?.Id == attributeId)?.Value ?? 0;

    private static CharacterSummary ToSummary(DataModel.Entities.Character character, Guid levelAttributeId, Guid masterLevelAttributeId, Guid resetsAttributeId)
        => new(
            character.Name,
            (string?)character.CharacterClass?.Name ?? string.Empty,
            (int)GetValue(character, levelAttributeId),
            (int)GetValue(character, masterLevelAttributeId),
            (int)GetValue(character, resetsAttributeId),
            character.CharacterClass?.GetId());
}
