// <copyright file="PlayerContext.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.EntityFramework;

using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.Persistence.EntityFramework.Model;

/// <summary>
/// Persistence context which is used by in-game players.
/// </summary>
internal class PlayerContext : CachingEntityFrameworkContext, IPlayerContext
{
    /// <summary>
    /// The first key of the advisory locks of the login ticket issuance (ASCII "LTIK"), the second is the account's.
    /// </summary>
    private const int LoginTicketLockClass = 0x4C54494B;

    /// <summary>
    /// Initializes a new instance of the <see cref="PlayerContext" /> class.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <param name="repositoryProvider">The repository provider.</param>
    /// <param name="logger">The logger.</param>
    public PlayerContext(DbContext context, IContextAwareRepositoryProvider repositoryProvider, ILogger<PlayerContext> logger)
        : base(context, repositoryProvider, null, logger)
    {
    }

    /// <inheritdoc/>
    public async ValueTask<DataModel.Entities.LetterBody?> GetLetterBodyByHeaderIdAsync(Guid headerId, CancellationToken cancellationToken = default)
    {
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        using var context = this.RepositoryProvider.ContextStack.UseContext(this);
        if (this.RepositoryProvider.GetRepository<LetterBody, LetterBodyRepository>() is { } repository)
        {
            return await repository.GetBodyByHeaderIdAsync(headerId, cancellationToken).ConfigureAwait(false);
        }

        return null;
    }

    /// <inheritdoc/>
    public async ValueTask<bool> CanSaveLetterAsync(Interfaces.LetterHeader letterHeader, CancellationToken cancellationToken = default)
    {
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        if (letterHeader is not Model.LetterHeader persistentHeader)
        {
            return false;
        }

        var receiverId = await this.Context.Set<Character>()
            .Where(c => c.Name == letterHeader.ReceiverName)
            .Select(c => (Guid?)c.Id)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        if (receiverId is not { } id)
        {
            return false;
        }

        // Just the foreign key is required to save the letter, so we don't load and track the whole receiver.
        persistentHeader.ReceiverId = id;
        return true;
    }

    /// <inheritdoc />
    public async ValueTask<bool> TrySetLetterReceiverAsync(Interfaces.LetterHeader letterHeader, Guid characterId, CancellationToken cancellationToken = default)
    {
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        var name = await this.Context.Set<Character>()
            .Where(c => c.Id == characterId)
            .Select(c => c.Name)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        if (name is null || letterHeader is not Model.LetterHeader persistentHeader)
        {
            return false;
        }

        persistentHeader.ReceiverName = name;
        persistentHeader.ReceiverId = characterId;
        return true;
    }

    /// <inheritdoc />
    public async ValueTask<bool> TryDeleteCharacterAsync(Guid characterId, CancellationToken cancellationToken = default)
    {
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        using var c = this.RepositoryProvider.ContextStack.UseContext(this);
        await using var transaction = await this.Context.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

        // Adding an inbox entry locks the row of its character by the foreign key. So, an entry which is being added is
        // awaited here, and later ones have to wait for the end of this transaction and are rejected then.
        await this.Context.Database.ExecuteSqlAsync($"""SELECT 1 FROM data."Character" WHERE "Id" = {characterId} FOR UPDATE""", cancellationToken).ConfigureAwait(false);
        if (await this.Context.Set<InboxEntry>().AnyAsync(entry => entry.CharacterId == characterId && entry.ClaimedAt == null, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        var accountId = await this.Context.Set<Account>()
            .Where(account => account.RawCharacters.Any(character => character.Id == characterId))
            .Select(account => account.Id)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        var accounts = this.RepositoryProvider.GetRepository<Account, AccountRepository>() ?? throw new InvalidOperationException("The account repository is missing.");
        var letters = this.RepositoryProvider.GetRepository<LetterBody, LetterBodyRepository>() ?? throw new InvalidOperationException("The letter repository is missing.");
        if (accountId == Guid.Empty
            || await accounts.GetByIdAsync(accountId, cancellationToken).ConfigureAwait(false) is not { } owner
            || owner.Characters.FirstOrDefault(character => character.GetId() == characterId) is not { } deletedCharacter)
        {
            // It was never saved, or it's deleted already.
            return true;
        }

        // The foreign key of the bodies would prevent the deletion of the letters.
        foreach (var letter in deletedCharacter.Letters.ToList())
        {
            if (await letters.GetBodyByHeaderIdAsync(letter.Id, cancellationToken).ConfigureAwait(false) is { } body)
            {
                this.DeleteInternal(body);
            }
        }

        owner.Characters.Remove(deletedCharacter);
        this.DeleteInternal(deletedCharacter);
        await this.Context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return true;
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
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await this.Context.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        var links = this.Context.Set<AccountExternalLink>();
        var pending = await links.AsNoTracking()
            .FirstOrDefaultAsync(link => link.Provider == provider && link.CodeHash == codeHash && link.CodeExpiresAt >= nowUtc, cancellationToken)
            .ConfigureAwait(false);
        if (pending is null)
        {
            return null;
        }

        // Deletion and consumption commit together. A losing redeemer rolls back the deletion, too.
        await links.Where(link => link.Provider == provider && link.ExternalUserId == externalUserId && link.AccountId != pending.AccountId)
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
        var consumed = await links.Where(link => link.Id == pending.Id && link.CodeHash == codeHash && link.CodeExpiresAt >= nowUtc)
            .ExecuteUpdateAsync(
                setters => setters
                .SetProperty(link => link.ExternalUserId, externalUserId)
                .SetProperty(link => link.ExternalUserName, externalUserName)
                .SetProperty(link => link.LinkedAt, nowUtc)
                .SetProperty(link => link.CodeHash, (string?)null)
                .SetProperty(link => link.CodeExpiresAt, (DateTime?)null),
                cancellationToken)
            .ConfigureAwait(false);
        if (consumed != 1)
        {
            return null;
        }

        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return (pending.AccountId, pending.CharacterName, pending.ExternalUserId == externalUserId ? null : pending.ExternalUserId);
    }

    /// <inheritdoc />
    public async ValueTask<DataModel.Entities.AccountState?> AuthenticateAsync(string loginName, string password, CancellationToken cancellationToken = default)
    {
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        using (this.RepositoryProvider.ContextStack.UseContext(this))
        {
            if (this.RepositoryProvider.GetRepository<Account, AccountRepository>() is { } accountRepository)
            {
                return await accountRepository.AuthenticateAsync(loginName, password, cancellationToken).ConfigureAwait(false);
            }
        }

        return null;
    }

    /// <inheritdoc />
    public async ValueTask<DataModel.Entities.Account?> GetAccountByLoginNameAsync(string loginName, string password, CancellationToken cancellationToken = default)
    {
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        using (this.RepositoryProvider.ContextStack.UseContext(this))
        {
            if (this.RepositoryProvider.GetRepository<Account, AccountRepository>() is { } accountRepository)
            {
                return await accountRepository.GetAccountByLoginNameAsync(loginName, password, cancellationToken).ConfigureAwait(false);
            }
        }

        return null;
    }

    /// <inheritdoc />
    public async ValueTask<DataModel.Entities.Account?> GetAccountByLoginNameAsync(string loginName, CancellationToken cancellationToken = default)
    {
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        using (this.RepositoryProvider.ContextStack.UseContext(this))
        {
            if (this.RepositoryProvider.GetRepository<Account, AccountRepository>() is { } accountRepository)
            {
                return await accountRepository.GetAccountByLoginNameAsync(loginName, cancellationToken).ConfigureAwait(false);
            }
        }

        return null;
    }

    /// <inheritdoc />
    public async ValueTask<IEnumerable<DataModel.Entities.Account>> GetAccountsOrderedByLoginNameAsync(int skip, int count, CancellationToken cancellationToken = default)
    {
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        using (this.RepositoryProvider.ContextStack.UseContext(this))
        {
            return await this.Context.Set<Account>().AsNoTracking().OrderBy(a => a.LoginName).Skip(skip).Take(count).ToListAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async ValueTask<IEnumerable<DataModel.Entities.Account>> SearchAccountsAsync(string searchTerm, int skip, int count, CancellationToken cancellationToken = default)
    {
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        using (this.RepositoryProvider.ContextStack.UseContext(this))
        {
            // Invariant: this one runs in .NET, so it must not depend on the server's locale - in a
            // Turkish one, "I".ToLower() is a dotless "ı" and the term would match nothing. The
            // ToLower() calls inside the query below are a different matter: they are translated to
            // the database's own lower(), which is why they cannot take a culture.
            var term = searchTerm.ToLowerInvariant();
            return await this.Context.Set<Account>().AsNoTracking()
                .Where(a => a.LoginName.ToLower().Contains(term)
                            || a.RawCharacters.Any(c => c.Name.ToLower().Contains(term)))
                .OrderBy(a => a.LoginName)
                .Skip(skip)
                .Take(count)
                .ToListAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async ValueTask<(IReadOnlyList<DataModel.Entities.Account> Accounts, int Total)> SearchAccountPageAsync(string text, DataModel.Entities.AccountState? state, int offset, int limit, CancellationToken cancellationToken = default)
    {
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        using var scope = this.RepositoryProvider.ContextStack.UseContext(this);
        var term = text.ToLowerInvariant();
        var query = this.Context.Set<Account>().AsNoTracking()
            .Where(a => (state == null || a.State == state)
                && (a.LoginName.ToLower().Contains(term) || a.EMail.ToLower().Contains(term)
                    || a.RawCharacters.Any(c => c.Name.ToLower().Contains(term))));
        var total = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        var accounts = await query.OrderBy(a => a.LoginName).ThenBy(a => a.Id).Skip(offset).Take(limit).ToListAsync(cancellationToken).ConfigureAwait(false);
        return (accounts, total);
    }

    /// <inheritdoc />
    public async ValueTask<DateTime?> GetAccountBanUntilAsync(string loginName, CancellationToken cancellationToken = default)
    {
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        using var scope = this.RepositoryProvider.ContextStack.UseContext(this);
        return await this.Context.Set<Account>().AsNoTracking()
            .Where(a => a.LoginName == loginName)
            .Select(a => a.BanUntil)
            .FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask<(IReadOnlyList<DataModel.Entities.Account> Accounts, int Total)> GetBannedAccountsAsync(int offset, int limit, CancellationToken cancellationToken = default)
    {
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        using var scope = this.RepositoryProvider.ContextStack.UseContext(this);
        var now = DateTime.UtcNow;
        var query = this.Context.Set<Account>().AsNoTracking()
            .Where(a => a.State == DataModel.Entities.AccountState.Banned
                || (a.State == DataModel.Entities.AccountState.TemporarilyBanned && (a.BanUntil == null || a.BanUntil > now)));
        var total = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        var accounts = await query
            .OrderBy(a => a.State == DataModel.Entities.AccountState.TemporarilyBanned ? 0 : 1)
            .ThenBy(a => a.BanUntil == null)
            .ThenBy(a => a.BanUntil)
            .ThenBy(a => a.LoginName)
            .Skip(offset).Take(limit).ToListAsync(cancellationToken).ConfigureAwait(false);
        return (accounts, total);
    }

    /// <inheritdoc />
    public async ValueTask<AccountStatistics> GetAccountStatisticsAsync(DateTime registeredSince, CancellationToken cancellationToken = default)
    {
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        using (this.RepositoryProvider.ContextStack.UseContext(this))
        {
            var accounts = this.Context.Set<Account>().AsNoTracking().Where(a => !a.IsTemplate && !a.IsBot);
            var accountCount = await accounts.CountAsync(cancellationToken).ConfigureAwait(false);
            var newAccountCount = await accounts.CountAsync(a => a.RegistrationDate >= registeredSince, cancellationToken).ConfigureAwait(false);
            var now = DateTime.UtcNow;
            var bannedAccountCount = await accounts
                .CountAsync(a => a.State == DataModel.Entities.AccountState.Banned || (a.State == DataModel.Entities.AccountState.TemporarilyBanned && (a.BanUntil == null || a.BanUntil > now)), cancellationToken)
                .ConfigureAwait(false);
            var characterCount = await accounts.SelectMany(a => a.RawCharacters).CountAsync(cancellationToken).ConfigureAwait(false);
            return new AccountStatistics(accountCount, newAccountCount, bannedAccountCount, characterCount);
        }
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<MiniGameRankingSummary>> GetMiniGameLeaderboardAsync(IReadOnlyCollection<Guid> miniGameIds, DateTime? since, int count, CancellationToken cancellationToken = default)
    {
        if (miniGameIds.Count == 0 || count <= 0)
        {
            return [];
        }

        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        using (this.RepositoryProvider.ContextStack.UseContext(this))
        {
            return await CreateMiniGameLeaderboardQuery(this.Context, miniGameIds, since, count)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async ValueTask<DataModel.Entities.Account?> GetAccountByCharacterNameAsync(string characterName, CancellationToken cancellationToken = default)
    {
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        using (this.RepositoryProvider.ContextStack.UseContext(this))
        {
            if (this.RepositoryProvider.GetRepository<Account, AccountRepository>() is { } accountRepository)
            {
                return await accountRepository.GetAccountByCharacterNameAsync(characterName, cancellationToken).ConfigureAwait(false);
            }
        }

        return null;
    }

    /// <inheritdoc />
    public async ValueTask<Guid?> GetAccountIdByCharacterNameAsync(string characterName, CancellationToken cancellationToken = default)
    {
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        using (this.RepositoryProvider.ContextStack.UseContext(this))
        {
            return await this.Context.Set<Account>()
                .Where(account => account.RawCharacters.Any(character => character.Name == characterName))
                .Select(account => (Guid?)account.Id)
                .FirstOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<DataModel.Entities.CastleSiegePendingReward>> GetPendingCastleSiegeRewardsAsync(
        Guid characterId,
        CancellationToken cancellationToken = default)
    {
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        using (this.RepositoryProvider.ContextStack.UseContext(this))
        {
            return await this.Context.Set<CastleSiegePendingReward>()
                .Where(reward => reward.CharacterId == characterId)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<DataModel.Entities.CashShopStorageItem>> GetCashShopStorageItemsAsync(
        Guid accountId,
        CancellationToken cancellationToken = default)
    {
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        using (this.RepositoryProvider.ContextStack.UseContext(this))
        {
            return await this.Context.Set<CashShopStorageItem>()
                .Where(item => item.AccountId == accountId)
                .OrderBy(item => item.AddedAt)
                .ThenBy(item => item.Id)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<DataModel.Entities.InboxEntry>> GetUnclaimedInboxEntriesAsync(
        Guid characterId,
        CancellationToken cancellationToken = default)
    {
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        using (this.RepositoryProvider.ContextStack.UseContext(this))
        {
            var ids = await this.Context.Set<InboxEntry>()
                .Where(entry => entry.CharacterId == characterId && entry.ClaimedAt == null)
                .OrderBy(entry => entry.Number)
                .Select(entry => entry.Id)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            var entries = new List<DataModel.Entities.InboxEntry>(ids.Count);
            var repository = this.RepositoryProvider.GetRepository<InboxEntry>();
            foreach (var id in ids)
            {
                // The repository loads the items as well. An entry which was claimed in this context, but
                // couldn't be saved yet, is still tracked with its new state, so it must be left out here.
                if (repository is not null
                    && await repository.GetByIdAsync(id, cancellationToken).ConfigureAwait(false) is { ClaimedAt: null } entry)
                {
                    entries.Add(entry);
                }
            }

            return entries;
        }
    }

    /// <inheritdoc />
    public async ValueTask<int?> GetInboxEntryNumberAsync(string reference, CancellationToken cancellationToken = default)
    {
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        return await this.Context.Set<InboxEntry>()
            .Where(entry => entry.Reference == reference)
            .Select(entry => (int?)entry.Number)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask<int> GetNextInboxNumberAsync(Guid characterId, CancellationToken cancellationToken = default)
    {
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        var last = await this.Context.Set<InboxEntry>()
            .Where(entry => entry.CharacterId == characterId)
            .MaxAsync(entry => (int?)entry.Number, cancellationToken)
            .ConfigureAwait(false);
        return (last ?? 0) + 1;
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<DataModel.Entities.CashShopCoinGrant>> GetPendingCashShopCoinGrantsAsync(
        Guid accountId,
        CancellationToken cancellationToken = default)
    {
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        using (this.RepositoryProvider.ContextStack.UseContext(this))
        {
            return await this.Context.Set<CashShopCoinGrant>()
                .Where(grant => grant.AccountId == accountId && grant.AppliedAt == null)
                .OrderBy(grant => grant.CreatedAt)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<DataModel.Entities.CashShopCoinGrant>> GetLatestCashShopCoinGrantsAsync(
        Guid accountId,
        int maximumCount,
        CancellationToken cancellationToken = default)
    {
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        using (this.RepositoryProvider.ContextStack.UseContext(this))
        {
            return await this.Context.Set<CashShopCoinGrant>()
                .Where(grant => grant.AccountId == accountId)
                .OrderByDescending(grant => grant.CreatedAt)
                .Take(maximumCount)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async ValueTask<DataModel.Entities.CashShopCoinGrant?> GetCashShopCoinGrantByReferenceAsync(
        string reference,
        CancellationToken cancellationToken = default)
    {
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        using (this.RepositoryProvider.ContextStack.UseContext(this))
        {
            return await this.Context.Set<CashShopCoinGrant>()
                .FirstOrDefaultAsync(grant => grant.Reference == reference, cancellationToken)
                .ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async ValueTask<Guid?> GetAccountIdByLoginNameAsync(string loginName, CancellationToken cancellationToken = default)
    {
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        using (this.RepositoryProvider.ContextStack.UseContext(this))
        {
            return await this.Context.Set<Account>()
                .Where(account => account.LoginName == loginName)
                .Select(account => (Guid?)account.Id)
                .FirstOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async ValueTask<DataModel.Entities.CharacterStatus?> GetCharacterStatusAsync(string characterName, CancellationToken cancellationToken = default)
    {
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        using (this.RepositoryProvider.ContextStack.UseContext(this))
        {
            return await this.Context.Set<Character>()
                .Where(character => character.Name == characterName)
                .Select(character => (DataModel.Entities.CharacterStatus?)character.CharacterStatus)
                .FirstOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async ValueTask<DateTime?> GetAccountChatBanUntilAsync(
        Guid accountId,
        CancellationToken cancellationToken = default)
    {
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        using (this.RepositoryProvider.ContextStack.UseContext(this))
        {
            return await this.Context.Set<Account>()
                .Where(account => account.Id == accountId)
                .Select(account => account.ChatBanUntil)
                .FirstOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<DataModel.Entities.GuildChatBinding>> GetGuildChatBindingsAsync(
        Guid guildId,
        Guid allianceMasterGuildId,
        CancellationToken cancellationToken = default)
    {
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        using (this.RepositoryProvider.ContextStack.UseContext(this))
        {
            return await CreateGuildChatBindingsQuery(this.Context, guildId, allianceMasterGuildId)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async ValueTask<DataModel.Entities.AccountExternalLink?> GetAccountExternalLinkAsync(
        Guid accountId,
        string provider,
        CancellationToken cancellationToken = default)
    {
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        using (this.RepositoryProvider.ContextStack.UseContext(this))
        {
            return await this.Context.Set<AccountExternalLink>()
                .FirstOrDefaultAsync(link => link.AccountId == accountId && link.Provider == provider, cancellationToken)
                .ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async ValueTask<DataModel.Entities.AccountExternalLink?> GetAccountExternalLinkByUserAsync(
        string provider,
        string externalUserId,
        CancellationToken cancellationToken = default)
    {
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        using (this.RepositoryProvider.ContextStack.UseContext(this))
        {
            return await this.Context.Set<AccountExternalLink>()
                .FirstOrDefaultAsync(link => link.Provider == provider && link.ExternalUserId == externalUserId, cancellationToken)
                .ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async ValueTask<DataModel.Entities.AccountExternalLink?> GetAccountExternalLinkByCodeAsync(
        string provider,
        string codeHash,
        CancellationToken cancellationToken = default)
    {
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        using (this.RepositoryProvider.ContextStack.UseContext(this))
        {
            return await this.Context.Set<AccountExternalLink>()
                .FirstOrDefaultAsync(link => link.Provider == provider && link.CodeHash == codeHash, cancellationToken)
                .ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyDictionary<string, Guid>> GetAccountIdsByCharacterNamesAsync(
        IReadOnlyCollection<string> characterNames,
        CancellationToken cancellationToken = default)
    {
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        using (this.RepositoryProvider.ContextStack.UseContext(this))
        {
            var rows = await CreateAccountIdsByCharacterNamesQuery(this.Context.Set<Account>(), characterNames)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            return rows.ToDictionary(row => row.Name, row => row.AccountId);
        }
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<AccountCharacter>> FindAccountCharactersAsync(
        IReadOnlyCollection<string> names,
        bool areLoginNames,
        CancellationToken cancellationToken = default)
    {
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        using (this.RepositoryProvider.ContextStack.UseContext(this))
        {
            return await CreateAccountCharactersQuery(this.Context.Set<Account>(), names, areLoginNames)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<DataModel.Entities.AccountExternalLink>> GetAccountExternalLinksAsync(
        string provider,
        IReadOnlyCollection<Guid> accountIds,
        CancellationToken cancellationToken = default)
    {
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        using (this.RepositoryProvider.ContextStack.UseContext(this))
        {
            return await this.Context.Set<AccountExternalLink>()
                .Where(link => link.Provider == provider && accountIds.Contains(link.AccountId))
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<DataModel.Entities.AccountExternalLink>> GetAccountExternalLinksAsync(
        Guid accountId,
        CancellationToken cancellationToken = default)
    {
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        using (this.RepositoryProvider.ContextStack.UseContext(this))
        {
            return await this.Context.Set<AccountExternalLink>()
                .Where(link => link.AccountId == accountId)
                .OrderBy(link => link.Provider)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async ValueTask<(string LoginName, DataModel.Entities.AccountState State)?> GetAccountLoginStateAsync(
        Guid accountId,
        CancellationToken cancellationToken = default)
    {
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        var account = await this.Context.Set<Account>()
            .AsNoTracking()
            .Where(a => a.Id == accountId)
            .Select(a => new { a.LoginName, a.State })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        return account is null ? null : (account.LoginName, account.State);
    }

    /// <inheritdoc />
    public async ValueTask<DataModel.Entities.LoginTicket?> GetLoginTicketByHashAsync(
        string tokenHash,
        CancellationToken cancellationToken = default)
    {
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        return await this.Context.Set<LoginTicket>()
            .AsNoTracking()
            .FirstOrDefaultAsync(ticket => ticket.TokenHash == tokenHash, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask<bool> TryUseLoginTicketAsync(
        Guid ticketId,
        DateTime nowUtc,
        CancellationToken cancellationToken = default)
    {
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);

        // A single conditional update, so the database lets only one of concurrent redeemers win.
        var used = await this.Context.Set<LoginTicket>()
            .Where(ticket => ticket.Id == ticketId && ticket.UsedAt == null && ticket.ExpiresAt > nowUtc)
            .ExecuteUpdateAsync(setters => setters.SetProperty(ticket => ticket.UsedAt, nowUtc), cancellationToken)
            .ConfigureAwait(false);
        return used == 1;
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
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        await using var transaction = await this.Context.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

        // Concurrent inserts don't see each other, so the issuers of an account take turns until the commit.
        // Accounts whose keys collide just take turns, too.
        var accountKey = BitConverter.ToInt32(accountId.ToByteArray(), 0);
        await this.Context.Database
            .ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({LoginTicketLockClass}, {accountKey})", cancellationToken)
            .ConfigureAwait(false);
        var unexpired = await this.Context.Set<LoginTicket>()
            .CountAsync(ticket => ticket.AccountId == accountId && ticket.ExpiresAt > createdAtUtc, cancellationToken)
            .ConfigureAwait(false);
        if (unexpired >= maximumUnexpired)
        {
            return false;
        }

        var ticket = new LoginTicket
        {
            Id = GuidV7.NewGuid(),
            AccountId = accountId,
            TokenHash = tokenHash,
            CreatedAt = createdAtUtc,
            ExpiresAt = expiresAtUtc,
        };
        this.Context.Add(ticket);
        try
        {
            await this.Context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            // Not left tracked: the context's own saves don't save it again, also if this one failed.
            this.Context.Entry(ticket).State = EntityState.Detached;
        }

        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc />
    public async ValueTask DeleteExpiredLoginTicketsAsync(
        DateTime nowUtc,
        CancellationToken cancellationToken = default)
    {
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        await this.Context.Set<LoginTicket>()
            .Where(ticket => ticket.ExpiresAt <= nowUtc)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask<DataModel.Entities.GensMember?> GetGensMemberAsync(
        Guid characterId,
        CancellationToken cancellationToken = default)
    {
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        using (this.RepositoryProvider.ContextStack.UseContext(this))
        {
            return await this.Context.Set<GensMember>()
                .FirstOrDefaultAsync(member => member.CharacterId == characterId, cancellationToken)
                .ConfigureAwait(false);
        }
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
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        using (this.RepositoryProvider.ContextStack.UseContext(this))
        {
            var entries = await CreateCharacterRankingQuery(this.Context.Set<Account>(), levelAttributeId, masterLevelAttributeId, resetsAttributeId, count, characterClassIds)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            return entries
                .Select(entry => new CharacterSummary(entry.Name, string.Empty, (int)entry.Level, (int)entry.MasterLevel, (int)entry.Resets, entry.CharacterClassId))
                .ToList();
        }
    }

    /// <inheritdoc />
    public async ValueTask<CharacterSummary?> GetCharacterSummaryAsync(
        string characterName,
        Guid levelAttributeId,
        Guid masterLevelAttributeId,
        Guid resetsAttributeId,
        CancellationToken cancellationToken = default)
    {
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        using (this.RepositoryProvider.ContextStack.UseContext(this))
        {
            var entry = await CreateCharacterSummaryQuery(this.Context.Set<Character>().Where(character => character.Name == characterName), levelAttributeId, masterLevelAttributeId, resetsAttributeId)
                .FirstOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false);

            return entry is null ? null : new CharacterSummary(entry.Name, string.Empty, (int)entry.Level, (int)entry.MasterLevel, (int)entry.Resets, entry.CharacterClassId);
        }
    }

    /// <inheritdoc />
    public async ValueTask<DataModel.Entities.Character?> GetRankedCharacterAsync(string characterName, CancellationToken cancellationToken = default)
    {
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        using (this.RepositoryProvider.ContextStack.UseContext(this))
        {
            var characterId = await CreateRankedCharacterIdQuery(this.Context.Set<Account>(), characterName)
                .FirstOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false);
            if (characterId is { } id
                && this.RepositoryProvider.GetRepository<Account, AccountRepository>() is { } accountRepository)
            {
                return await accountRepository.GetCharacterByIdAsync(id, cancellationToken).ConfigureAwait(false);
            }
        }

        return null;
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyCollection<Guid>> GetDropItemGroupIdsOfCharactersAsync(CancellationToken cancellationToken = default)
    {
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        using (this.RepositoryProvider.ContextStack.UseContext(this))
        {
            return await this.Context.Set<CharacterDropItemGroup>()
                .Select(join => join.DropItemGroupId)
                .Distinct()
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async ValueTask<DataModel.Entities.GensAbuse?> GetGensAbuseAsync(
        Guid killerId,
        Guid victimId,
        CancellationToken cancellationToken = default)
    {
        using var l = await this.LockAsync(cancellationToken).ConfigureAwait(false);
        using (this.RepositoryProvider.ContextStack.UseContext(this))
        {
            return await this.Context.Set<GensAbuse>()
                .FirstOrDefaultAsync(abuse => abuse.KillerId == killerId && abuse.VictimId == victimId, cancellationToken)
                .ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Creates the query of <see cref="GetGuildChatBindingsAsync"/>.
    /// </summary>
    /// <param name="context">The database context.</param>
    /// <param name="guildId">The persistent identifier of the guild.</param>
    /// <param name="allianceMasterGuildId">The persistent identifier of the master guild of the alliance.</param>
    /// <returns>The query.</returns>
    internal static IQueryable<GuildChatBinding> CreateGuildChatBindingsQuery(DbContext context, Guid guildId, Guid allianceMasterGuildId)
    {
        return context.Set<GuildChatBinding>()
            .Where(binding => (binding.GuildId == guildId && binding.Scope == DataModel.Entities.GuildChatScope.Guild)
                              || (binding.GuildId == allianceMasterGuildId && binding.Scope == DataModel.Entities.GuildChatScope.Alliance));
    }

    /// <summary>
    /// Creates the query of <see cref="GetMiniGameLeaderboardAsync"/>.
    /// </summary>
    /// <param name="context">The database context.</param>
    /// <param name="miniGameIds">The identifiers of the mini game definitions.</param>
    /// <param name="since">The optional point in time (UTC) since which finished games are counted.</param>
    /// <param name="count">The maximum number of characters.</param>
    /// <returns>The query.</returns>
    internal static IQueryable<MiniGameRankingSummary> CreateMiniGameLeaderboardQuery(DbContext context, IReadOnlyCollection<Guid> miniGameIds, DateTime? since, int count)
    {
        var characters = context.Set<Account>()
            .Where(account => !account.IsTemplate && !account.IsBot)
            .SelectMany(account => account.RawCharacters);
        var scores = context.Set<MiniGameRankingEntry>()
            .Where(entry => entry.MiniGameId != null && miniGameIds.Contains(entry.MiniGameId.Value) && (since == null || entry.Timestamp >= since))
            .GroupBy(entry => entry.CharacterId)
            .Select(group => new
            {
                CharacterId = group.Key,
                TotalScore = group.Sum(entry => (long)entry.Score),
                BestScore = group.Max(entry => entry.Score),
                GameCount = group.Count(),
            });

        // EF can't order by the members of the projected record, so the ordering happens before the projection.
        return (from score in scores
                join character in characters on score.CharacterId equals (Guid?)character.Id
                orderby score.TotalScore descending, score.BestScore descending, character.Name
                select new { score, character.Id, character.Name, character.CharacterClassId })
            .Take(count)
            .Select(row => new MiniGameRankingSummary(row.Id, row.Name, row.CharacterClassId, row.score.TotalScore, row.score.BestScore, row.score.GameCount))
            .AsNoTracking();
    }

    /// <summary>
    /// Creates the query of the identifiers of the accounts of characters.
    /// </summary>
    /// <param name="accounts">The accounts.</param>
    /// <param name="characterNames">The names of the characters.</param>
    /// <returns>The query.</returns>
    internal static IQueryable<CharacterAccountRow> CreateAccountIdsByCharacterNamesQuery(IQueryable<Account> accounts, IReadOnlyCollection<string> characterNames)
    {
        return from account in accounts
               from character in account.RawCharacters
               where characterNames.Contains(character.Name)
               select new CharacterAccountRow(character.Name, account.Id);
    }

    /// <summary>
    /// Creates the query of characters and accounts by their names.
    /// </summary>
    /// <param name="accounts">The accounts.</param>
    /// <param name="names">The names.</param>
    /// <param name="areLoginNames">If set to <c>true</c>, the names are login names; otherwise, names of characters.</param>
    /// <returns>The query.</returns>
    internal static IQueryable<AccountCharacter> CreateAccountCharactersQuery(IQueryable<Account> accounts, IReadOnlyCollection<string> names, bool areLoginNames)
    {
        accounts = accounts.Where(account => !account.IsBot && !account.IsTemplate);

        // The collation of the database may not convert all letters, so the exact names are compared as well.
        var upperNames = names.Select(name => name.ToUpperInvariant()).ToList();
        if (areLoginNames)
        {
            return from account in accounts
                   where names.Contains(account.LoginName) || upperNames.Contains(account.LoginName.ToUpper())
                   from character in account.RawCharacters.DefaultIfEmpty()
                   select new AccountCharacter(account.Id, account.LoginName, character == null ? null : character.Id, character == null ? null : character.Name, character == null ? 0 : character.Experience, account.LanguageIsoCode);
        }

        return from account in accounts
               from character in account.RawCharacters
               where names.Contains(character.Name) || upperNames.Contains(character.Name.ToUpper())
               select new AccountCharacter(account.Id, account.LoginName, character.Id, character.Name, character.Experience, account.LanguageIsoCode);
    }

    /// <summary>
    /// Creates the query of the character ranking.
    /// </summary>
    /// <param name="accounts">The accounts.</param>
    /// <param name="levelAttributeId">The identifier of the attribute definition of the level.</param>
    /// <param name="masterLevelAttributeId">The identifier of the attribute definition of the master level.</param>
    /// <param name="resetsAttributeId">The identifier of the attribute definition of the resets.</param>
    /// <param name="count">The maximum number of entries.</param>
    /// <param name="characterClassIds">The identifiers of the character classes which are ranked; <c>null</c> for all classes.</param>
    /// <returns>The query.</returns>
    internal static IQueryable<CharacterRankingRow> CreateCharacterRankingQuery(
        IQueryable<Account> accounts,
        Guid levelAttributeId,
        Guid masterLevelAttributeId,
        Guid resetsAttributeId,
        int count,
        IReadOnlyCollection<Guid>? characterClassIds = null)
    {
        // EF can't order by the members of the projected record, so the ordering happens before the projection.
        var characters = CreateRankedCharactersQuery(accounts);
        if (characterClassIds is not null)
        {
            characters = characters.Where(character => character.CharacterClassId != null && characterClassIds.Contains(character.CharacterClassId.Value));
        }

        characters = characters
            .OrderByDescending(character => character.RawAttributes.Where(a => a.DefinitionId == resetsAttributeId).Select(a => a.Value).FirstOrDefault())
            .ThenByDescending(character => character.RawAttributes.Where(a => a.DefinitionId == masterLevelAttributeId).Select(a => a.Value).FirstOrDefault())
            .ThenByDescending(character => character.RawAttributes.Where(a => a.DefinitionId == levelAttributeId).Select(a => a.Value).FirstOrDefault())
            .ThenByDescending(character => character.MasterExperience)
            .ThenByDescending(character => character.Experience)
            .Take(count);

        return CreateCharacterSummaryQuery(characters, levelAttributeId, masterLevelAttributeId, resetsAttributeId);
    }

    /// <summary>
    /// Creates the query of the identifier of a character which can be ranked, for <see cref="GetRankedCharacterAsync"/>.
    /// </summary>
    /// <param name="accounts">The accounts.</param>
    /// <param name="characterName">The name of the character.</param>
    /// <returns>The query.</returns>
    internal static IQueryable<Guid?> CreateRankedCharacterIdQuery(IQueryable<Account> accounts, string characterName)
    {
        return CreateRankedCharactersQuery(accounts)
            .Where(character => character.Name == characterName)
            .Select(character => (Guid?)character.Id);
    }

    /// <summary>
    /// Creates the query which projects the characters to their summary.
    /// </summary>
    /// <param name="characters">The characters.</param>
    /// <param name="levelAttributeId">The identifier of the attribute definition of the level.</param>
    /// <param name="masterLevelAttributeId">The identifier of the attribute definition of the master level.</param>
    /// <param name="resetsAttributeId">The identifier of the attribute definition of the resets.</param>
    /// <returns>The query.</returns>
    internal static IQueryable<CharacterRankingRow> CreateCharacterSummaryQuery(
        IQueryable<Character> characters,
        Guid levelAttributeId,
        Guid masterLevelAttributeId,
        Guid resetsAttributeId)
    {
        return characters.Select(character => new CharacterRankingRow(
            character.Name,
            character.CharacterClassId,
            character.RawAttributes.Where(a => a.DefinitionId == levelAttributeId).Select(a => a.Value).FirstOrDefault(),
            character.RawAttributes.Where(a => a.DefinitionId == masterLevelAttributeId).Select(a => a.Value).FirstOrDefault(),
            character.RawAttributes.Where(a => a.DefinitionId == resetsAttributeId).Select(a => a.Value).FirstOrDefault()));
    }

    /// <summary>
    /// Creates the query of the characters which can be ranked: not of bots, templates and game masters.
    /// </summary>
    /// <param name="accounts">The accounts.</param>
    /// <returns>The query.</returns>
    private static IQueryable<Character> CreateRankedCharactersQuery(IQueryable<Account> accounts)
    {
        return accounts
            .Where(account => !account.IsBot && !account.IsTemplate)
            .SelectMany(account => account.RawCharacters)
            .Where(character => character.CharacterStatus == DataModel.Entities.CharacterStatus.Normal);
    }
}
