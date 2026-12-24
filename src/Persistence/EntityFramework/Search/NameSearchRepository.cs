// <copyright file="NameSearchRepository.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.EntityFramework.Search;

using System.Threading;
using Microsoft.EntityFrameworkCore;
using MUnique.OpenMU.Persistence.Search;
using Npgsql;

/// <summary>Finds names with one query, which returns only a few matches of each kind.</summary>
public sealed class NameSearchRepository : INameSearchRepository
{
    /// <summary>Somebody waits for the result while typing, so a slow query isn't worth to be finished.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    /// <summary>The numbers of the kinds are the values of <see cref="NameMatchKind"/>.</summary>
    private static readonly string Query = $"""
        (SELECT 0 AS "Kind", a."Id", a."LoginName"::text AS "Name", NULL::text AS "AccountName"
            FROM data."Account" a WHERE NOT a."IsTemplate" AND {PositionIn("a.\"LoginName\"")} > 0
            ORDER BY {PositionIn("a.\"LoginName\"")} > 1, a."LoginName" LIMIT @limit)
        UNION ALL
        (SELECT 1, c."Id", c."Name"::text, a."LoginName"::text
            FROM data."Character" c JOIN data."Account" a ON a."Id" = c."AccountId" WHERE NOT a."IsTemplate" AND {PositionIn("c.\"Name\"")} > 0
            ORDER BY {PositionIn("c.\"Name\"")} > 1, c."Name" LIMIT @limit)
        UNION ALL
        (SELECT 2, g."Id", g."Name"::text, NULL
            FROM guild."Guild" g WHERE {PositionIn("g.\"Name\"")} > 0
            ORDER BY {PositionIn("g.\"Name\"")} > 1, g."Name" LIMIT @limit)
        """;

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<NameMatch>> SearchAsync(string text, int limit, CancellationToken cancellationToken = default)
    {
        await using var context = new EntityDataContext();
        context.Database.SetCommandTimeout(Timeout);
        var rows = await context.Database.SqlQueryRaw<NameMatchRow>(
            Query,
            new NpgsqlParameter("text", SearchText.Fold(text.Trim())),
            new NpgsqlParameter("limit", limit)).ToListAsync(cancellationToken).ConfigureAwait(false);
        return rows.OrderBy(row => row.Kind).Select(row => new NameMatch((NameMatchKind)row.Kind, row.Id, row.Name, row.AccountName)).ToList();
    }

    /// <summary>
    /// Creates the expression of the position of the text in a name. It does the same as <see cref="SearchText.Fold"/>,
    /// which is only expensive for the names with other characters than ASCII ones. Their case depends on the collation,
    /// and the default one of the database could only know ASCII letters.
    /// </summary>
    private static string PositionIn(string column) => $"""
        position(@text IN CASE WHEN octet_length({column}) = char_length({column}) THEN lower({column})
            ELSE lower(regexp_replace(normalize({column}, NFD), '[\u0300-\u036f]', '', 'g') COLLATE "und-x-icu") END)
        """;
}
