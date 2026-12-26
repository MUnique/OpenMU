// <copyright file="EconomyRepository.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.EntityFramework.Economy;

using System.Data;
using System.Threading;
using Microsoft.EntityFrameworkCore;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Persistence.Economy;
using MUnique.OpenMU.Persistence.EntityFramework.AdminAuth;
using Npgsql;

/// <summary>Counts and searches the items of all players with queries, so that no account has to be loaded.</summary>
/// <param name="users">The repository which owns the migrations of the admin schema.</param>
public sealed class EconomyRepository(IAdminUserRepository users) : IEconomyRepository, IDisposable
{
    /// <summary>
    /// The storages of the players (owner), and the places of their items (place).
    /// The numbers of the places are the values of <see cref="ItemPlace"/>.
    /// </summary>
    private const string Places = """
        WITH player AS (
            SELECT "Id", "LoginName", "VaultId" FROM data."Account" WHERE NOT "IsBot" AND NOT "IsTemplate"
        ), owner AS (
            SELECT c."InventoryId" AS storage, p."LoginName" AS login, c."Name"::text AS name, 0 AS place
                FROM data."Character" c JOIN player p ON p."Id" = c."AccountId" WHERE c."InventoryId" IS NOT NULL
            UNION ALL
            SELECT p."VaultId", p."LoginName", NULL, 1 FROM player p WHERE p."VaultId" IS NOT NULL
            UNION ALL
            SELECT e."AttachmentsId", p."LoginName", c."Name"::text, 3
                FROM data."InboxEntry" e
                JOIN data."Character" c ON c."Id" = e."CharacterId"
                JOIN player p ON p."Id" = c."AccountId"
                WHERE e."AttachmentsId" IS NOT NULL
        ), place AS (
            SELECT i."Id" AS item, o.login, o.name, o.place FROM owner o JOIN data."Item" i ON i."ItemStorageId" = o.storage
            UNION ALL
            SELECT w."ItemId", p."LoginName", c."Name"::text, 2
                FROM data."WaitingItem" w
                JOIN data."Character" c ON c."Id" = w."CharacterId"
                JOIN player p ON p."Id" = c."AccountId"
                WHERE w."ItemId" IS NOT NULL
        )
        """;

    /// <summary>The columns of an <see cref="EconomyItemRow"/> without its options and group.</summary>
    private const string ItemColumns = """
        i."Id", i."DefinitionId", p.login AS "LoginName", p.name AS "CharacterName", p.place AS "Place", i."ItemSlot" AS "Slot",
        i."Level", i."Durability", i."HasSkill", i."SocketCount"
        """;

    private const string OptionColumns = """
        (SELECT string_agg(l."ItemOptionId" || ':' || l."Level" || ':' || l."Index", ',' ORDER BY l."Index", l."Id")
            FROM data."ItemOptionLink" l WHERE l."ItemId" = i."Id") AS "Options",
        (SELECT string_agg(s."ItemOfItemSetId"::text, ',') FROM data."ItemItemOfItemSet" s WHERE s."ItemId" = i."Id") AS "Sets"
        """;

    /// <summary>These reports read many items, so only one of them runs at the same time.</summary>
    private readonly SemaphoreSlim _lock = new(1);

    /// <summary>The search for duplicates takes the longest time, so the other reports don't wait for it.</summary>
    private readonly SemaphoreSlim _duplicatesLock = new(1);

    /// <inheritdoc />
    public void Dispose()
    {
        this._lock.Dispose();
        this._duplicatesLock.Dispose();
    }

    /// <inheritdoc />
    public ValueTask<EconomyCount> CountAsync(IReadOnlyCollection<Guid> definitionIds, CancellationToken cancellationToken = default)
        => this.ReadAsync(
            async context =>
            {
                // A storage is counted once, even if it had several owners by mistake.
                // The money of an inbox goes to the inventory when it's claimed, so it's counted there already.
                var totals = await context.Database.SqlQueryRaw<EconomyTotalsRow>(
                    $"""
                    {Places}
                    SELECT
                        coalesce(sum(s."Money") FILTER (WHERE o.place IN (0, 3)), 0)::bigint AS "InventoryZen",
                        coalesce(sum(s."Money") FILTER (WHERE o.place = 1), 0)::bigint AS "VaultZen",
                        (SELECT count(*) FROM player)::int AS "Accounts",
                        (SELECT count(*) FROM data."Character" c JOIN player p ON p."Id" = c."AccountId")::int AS "Characters"
                    FROM (SELECT storage, min(place) AS place FROM owner GROUP BY storage) o JOIN data."ItemStorage" s ON s."Id" = o.storage
                    """).ToListAsync(cancellationToken).ConfigureAwait(false);
                var items = await context.Database.SqlQueryRaw<EconomyAmountRow>(
                    $"""
                    {Places}
                    SELECT i."DefinitionId", i."Level", count(*) AS "Items", sum(i."Durability") AS "Durability"
                    FROM data."Item" i
                    WHERE i."DefinitionId" = ANY(@definitions) AND i."Id" IN (SELECT item FROM place)
                    GROUP BY i."DefinitionId", i."Level"
                    """,
                    new NpgsqlParameter("definitions", definitionIds.ToArray())).ToListAsync(cancellationToken).ConfigureAwait(false);
                var unreadable = await CountUnreadableAsync(context, cancellationToken).ConfigureAwait(false);
                var total = totals.Single();
                return new EconomyCount(
                    total.InventoryZen,
                    total.VaultZen,
                    total.Accounts,
                    total.Characters,
                    items.Select(item => new ItemAmount(item.DefinitionId, (byte)item.Level, item.Items, item.Durability)).ToList(),
                    unreadable);
            },
            this._lock,
            cancellationToken);

    /// <inheritdoc />
    public ValueTask<StoredItemPage> FindItemsAsync(Guid definitionId, byte minimumLevel, int offset, int limit, CancellationToken cancellationToken = default)
        => this.ReadAsync(
            async context =>
            {
                var totals = await context.Database.SqlQueryRaw<EconomyAmountRow>(
                    $"""
                    {Places}
                    SELECT @definition AS "DefinitionId", 0::smallint AS "Level", count(*) AS "Items", coalesce(sum(i."Durability"), 0) AS "Durability"
                    FROM place p JOIN data."Item" i ON i."Id" = p.item
                    WHERE i."DefinitionId" = @definition AND i."Level" >= @level
                    """,
                    new NpgsqlParameter("definition", definitionId),
                    new NpgsqlParameter("level", (short)minimumLevel)).ToListAsync(cancellationToken).ConfigureAwait(false);
                var rows = await context.Database.SqlQueryRaw<EconomyItemRow>(
                    $"""
                    {Places}
                    SELECT {ItemColumns}, {OptionColumns}, 0::bigint AS "GroupNumber", 0::bigint AS "GroupSize", 0::bigint AS "GroupCount"
                    FROM place p JOIN data."Item" i ON i."Id" = p.item
                    WHERE i."DefinitionId" = @definition AND i."Level" >= @level
                    ORDER BY i."Level" DESC, i."Durability" DESC, p.login, p.name NULLS LAST, i."ItemSlot", i."Id"
                    OFFSET @offset LIMIT @limit
                    """,
                    new NpgsqlParameter("definition", definitionId),
                    new NpgsqlParameter("level", (short)minimumLevel),
                    new NpgsqlParameter("offset", offset),
                    new NpgsqlParameter("limit", limit)).ToListAsync(cancellationToken).ConfigureAwait(false);
                return new StoredItemPage(rows.Select(row => row.ToItem()).ToList(), (int)totals.Single().Items, totals.Single().Durability);
            },
            this._lock,
            cancellationToken);

    /// <inheritdoc />
    public ValueTask<DuplicateScan> FindDuplicatesAsync(IReadOnlyCollection<Guid> rareOptionTypeIds, Guid socketOptionTypeId, int minimumOptions, int offset, int limit, CancellationToken cancellationToken = default)
        => this.ReadAsync(
            async context =>
            {
                var severalPlaces = await context.Database.SqlQueryRaw<EconomyItemRow>(
                    $"""
                    {Places}, several AS (
                        SELECT item, row_number() OVER (ORDER BY item) AS number, count(*) AS size, count(*) OVER () AS total
                        FROM place WHERE item IN (SELECT "Id" FROM data."Item" WHERE "DefinitionId" IS NOT NULL)
                        GROUP BY item HAVING count(*) > 1
                    )
                    SELECT {ItemColumns}, {OptionColumns}, s.number AS "GroupNumber", s.size AS "GroupSize", s.total AS "GroupCount"
                    FROM several s JOIN place p ON p.item = s.item JOIN data."Item" i ON i."Id" = s.item
                    WHERE s.number <= @items
                    ORDER BY s.number, p.place, p.login, p.name
                    """,
                    new NpgsqlParameter("items", IEconomyRepository.MaximumItemsInSeveralPlaces)).ToListAsync(cancellationToken).ConfigureAwait(false);

                // The level is not compared, because one of the copies could have been upgraded.
                // The first group is always read, because the rows contain the number of all groups.
                var identical = await context.Database.SqlQueryRaw<EconomyItemRow>(
                    $"""
                    {Places}, rare AS (
                        SELECT l."ItemId" AS item FROM data."ItemOptionLink" l
                            JOIN config."IncreasableItemOption" o ON o."Id" = l."ItemOptionId" WHERE o."OptionTypeId" = ANY(@types)
                        UNION
                        SELECT s."ItemId" FROM data."ItemItemOfItemSet" s
                            JOIN config."ItemOfItemSet" o ON o."Id" = s."ItemOfItemSetId" WHERE o."AncientSetDiscriminator" <> 0
                    ), option AS (
                        SELECT l."ItemId" AS item, count(*) AS options, string_agg(entry.text, ',' ORDER BY entry.text) AS signature
                        FROM data."ItemOptionLink" l
                            JOIN rare ON rare.item = l."ItemId"
                            LEFT JOIN config."IncreasableItemOption" o ON o."Id" = l."ItemOptionId"
                            CROSS JOIN LATERAL (SELECT l."ItemOptionId" || ':' || l."Level" || ':' || CASE WHEN o."OptionTypeId" = @socket THEN l."Index" ELSE 0 END AS text) entry
                        GROUP BY l."ItemId"
                        HAVING count(*) >= @minimum AND count(*) = count(l."ItemOptionId")
                    ), candidate AS (
                        SELECT p.item, p.login, p.name, p.place, option.options, concat_ws(
                            '|', i."DefinitionId", i."HasSkill", i."SocketCount", option.signature,
                            (SELECT string_agg(s."ItemOfItemSetId"::text, ',' ORDER BY s."ItemOfItemSetId") FROM data."ItemItemOfItemSet" s WHERE s."ItemId" = p.item)) AS signature
                        FROM place p JOIN option ON option.item = p.item JOIN data."Item" i ON i."Id" = p.item
                        WHERE i."DefinitionId" IS NOT NULL
                    ), duplicate AS (
                        SELECT signature, max(options) AS options, count(DISTINCT item) AS size
                        FROM candidate GROUP BY signature
                        HAVING count(DISTINCT item) > 1
                    ), ranked AS (
                        SELECT signature, size, row_number() OVER (ORDER BY options DESC, size DESC, signature) AS number, count(*) OVER () AS total
                        FROM duplicate
                    ), member AS (
                        SELECT c.item, c.login, c.name, c.place, r.number, r.size, r.total,
                            row_number() OVER (PARTITION BY r.number ORDER BY c.login, c.name NULLS LAST, c.item) AS position
                        FROM ranked r JOIN candidate c ON c.signature = r.signature
                            WHERE r.number = 1 OR (r.number > @offset AND r.number <= @offset + @limit)
                    )
                    SELECT {ItemColumns}, {OptionColumns}, p.number AS "GroupNumber", p.size AS "GroupSize", p.total AS "GroupCount"
                    FROM member p JOIN data."Item" i ON i."Id" = p.item
                    WHERE p.position <= @items
                    ORDER BY p.number, p.position
                    """,
                    new NpgsqlParameter("types", rareOptionTypeIds.ToArray()),
                    new NpgsqlParameter("socket", socketOptionTypeId),
                    new NpgsqlParameter("minimum", minimumOptions),
                    new NpgsqlParameter("offset", (long)offset),
                    new NpgsqlParameter("limit", (long)limit),
                    new NpgsqlParameter("items", IEconomyRepository.MaximumItemsPerGroup)).ToListAsync(cancellationToken).ConfigureAwait(false);
                return new DuplicateScan(
                    severalPlaces.Select(row => row.ToItem()).ToList(),
                    (int)(severalPlaces.FirstOrDefault()?.GroupCount ?? 0),
                    identical.Where(row => row.GroupNumber > offset).GroupBy(row => row.GroupNumber).Select(rows => new IdenticalItems(rows.Select(row => row.ToItem()).ToList(), (int)rows.First().GroupSize)).ToList(),
                    (int)(identical.FirstOrDefault()?.GroupCount ?? 0),
                    await CountUnreadableAsync(context, cancellationToken).ConfigureAwait(false));
            },
            this._duplicatesLock,
            cancellationToken);

    /// <inheritdoc />
    public async ValueTask SaveSampleAsync(EconomySample sample, CancellationToken cancellationToken = default)
    {
        await using var context = await this.CreateAdminContextAsync(cancellationToken).ConfigureAwait(false);
        await context.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO admin."EconomySample" ("Date", "CountedAt", "InventoryZen", "VaultZen", "JewelsJson")
            VALUES ({sample.Date}, {sample.CountedAt}, {sample.InventoryZen}, {sample.VaultZen}, {sample.JewelsJson})
            ON CONFLICT ("Date") DO UPDATE SET "CountedAt" = EXCLUDED."CountedAt", "InventoryZen" = EXCLUDED."InventoryZen",
                "VaultZen" = EXCLUDED."VaultZen", "JewelsJson" = EXCLUDED."JewelsJson"
            """,
            cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<EconomySample>> GetSamplesAsync(DateOnly from, CancellationToken cancellationToken = default)
    {
        await using var context = await this.CreateAdminContextAsync(cancellationToken).ConfigureAwait(false);
        return await context.EconomySamples.AsNoTracking().Where(sample => sample.Date >= from)
            .OrderBy(sample => sample.Date).ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async ValueTask<UnreadableItems> CountUnreadableAsync(DbContext context, CancellationToken cancellationToken)
    {
        var rows = await context.Database.SqlQueryRaw<UnreadableItemsRow>(
            $"""
            {Places}
            SELECT
                (SELECT count(*) FROM data."Item" i
                    WHERE NOT EXISTS (SELECT 1 FROM data."Character" c WHERE c."InventoryId" = i."ItemStorageId")
                        AND NOT EXISTS (SELECT 1 FROM data."Account" a WHERE a."VaultId" = i."ItemStorageId")
                        AND NOT EXISTS (SELECT 1 FROM config."MonsterDefinition" m WHERE m."MerchantStoreId" = i."ItemStorageId")
                        AND NOT EXISTS (SELECT 1 FROM data."WaitingItem" w WHERE w."ItemId" = i."Id")
                        AND NOT EXISTS (SELECT 1 FROM data."InboxEntry" e WHERE e."AttachmentsId" = i."ItemStorageId")
                        AND NOT EXISTS (SELECT 1 FROM config."QuestReward" q WHERE q."ItemRewardId" = i."Id"))::int AS "WithoutOwner",
                (SELECT count(*) FROM data."Item" i WHERE i."DefinitionId" IS NULL AND i."Id" IN (SELECT item FROM place))::int AS "WithoutDefinition",
                (SELECT count(DISTINCT l."ItemId") FROM data."ItemOptionLink" l WHERE l."ItemOptionId" IS NULL AND l."ItemId" IN (SELECT item FROM place))::int AS "WithIncompleteOptions"
            """).ToListAsync(cancellationToken).ConfigureAwait(false);
        var row = rows.Single();
        return new UnreadableItems(row.WithoutOwner, row.WithoutDefinition, row.WithIncompleteOptions);
    }

    /// <summary>Runs the queries of a report with one snapshot of the database.</summary>
    private async ValueTask<T> ReadAsync<T>(Func<DbContext, Task<T>> read, SemaphoreSlim readLock, CancellationToken cancellationToken)
    {
        await readLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using var context = new EntityDataContext();
            context.Database.SetCommandTimeout(TimeSpan.FromMinutes(2));
            await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken).ConfigureAwait(false);
            return await read(context).ConfigureAwait(false);
        }
        finally
        {
            readLock.Release();
        }
    }

    private async ValueTask<AdminPanelContext> CreateAdminContextAsync(CancellationToken cancellationToken)
    {
        if (!await users.EnsureStorageAsync(cancellationToken).ConfigureAwait(false))
        {
            throw new InvalidOperationException("The storage of the admin panel is unavailable.");
        }

        return new AdminPanelContext();
    }
}
