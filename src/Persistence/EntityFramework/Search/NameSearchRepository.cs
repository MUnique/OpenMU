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
    /// <summary>
    /// The collations which know the case of all letters, while the default collation of the database could only know the
    /// ASCII ones. The first one is missing when PostgreSQL was built without ICU, and the others in older versions.
    /// </summary>
    private static readonly string[] UnicodeCollations = ["und-x-icu", "pg_c_utf8", "C.utf8"];

    /// <summary>Somebody waits for the result while typing, so a slow query isn't worth to be finished.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    /// <summary>The collation expression of the queries. It's empty when there is no suitable collation.</summary>
    private string? _collation;

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<NameMatch>> SearchAsync(string text, int limit, CancellationToken cancellationToken = default)
    {
        await using var context = new EntityDataContext();
        context.Database.SetCommandTimeout(Timeout);
        this._collation ??= (await context.Database.SqlQuery<string>($"""
                SELECT collname::text AS "Value" FROM pg_collation
                WHERE collname = ANY({UnicodeCollations}) AND collencoding IN (-1, pg_char_to_encoding(getdatabaseencoding()))
                ORDER BY array_position({UnicodeCollations}, collname::text) LIMIT 1
                """)
            .ToListAsync(cancellationToken).ConfigureAwait(false)).Select(name => $"COLLATE \"{name}\"").SingleOrDefault() ?? string.Empty;
        var rows = await context.Database.SqlQueryRaw<NameMatchRow>(
            CreateQuery(this._collation),
            new NpgsqlParameter("text", SearchText.RemoveAccents(text.Trim())),
            new NpgsqlParameter("limit", limit)).ToListAsync(cancellationToken).ConfigureAwait(false);
        return rows.OrderBy(row => row.Kind).Select(row => new NameMatch((NameMatchKind)row.Kind, row.Id, row.Name, row.AccountName)).ToList();
    }

    /// <summary>Creates the query. The numbers of the kinds are the values of <see cref="NameMatchKind"/>.</summary>
    private static string CreateQuery(string collation) => $"""
        (SELECT 0 AS "Kind", a."Id", a."LoginName"::text AS "Name", NULL::text AS "AccountName"
            FROM data."Account" a WHERE NOT a."IsTemplate" AND {PositionIn("a.\"LoginName\"", collation)} > 0
            ORDER BY {PositionIn("a.\"LoginName\"", collation)} > 1, a."LoginName" LIMIT @limit)
        UNION ALL
        (SELECT 1, c."Id", c."Name"::text, a."LoginName"::text
            FROM data."Character" c JOIN data."Account" a ON a."Id" = c."AccountId" WHERE NOT a."IsTemplate" AND {PositionIn("c.\"Name\"", collation)} > 0
            ORDER BY {PositionIn("c.\"Name\"", collation)} > 1, c."Name" LIMIT @limit)
        UNION ALL
        (SELECT 2, g."Id", g."Name"::text, NULL
            FROM guild."Guild" g WHERE {PositionIn("g.\"Name\"", collation)} > 0
            ORDER BY {PositionIn("g.\"Name\"", collation)} > 1, g."Name" LIMIT @limit)
        """;

    /// <summary>
    /// Creates the expression of the position of the text in a name. It does the same as <see cref="SearchText.Fold"/>,
    /// which is only expensive for the names with other characters than ASCII ones. The collation of the ASCII ones is
    /// specified, because the one of the database could have its own rules, e.g. the Turkish one for the letter I.
    /// </summary>
    private static string PositionIn(string column, string collation) => $"""
        position({Lower("@text", collation)} IN CASE WHEN octet_length({column}) = char_length({column}) THEN lower({column} COLLATE "C") {collation}
            ELSE lower(regexp_replace(normalize({column}, NFD), '[\u0300-\u036f]', '', 'g') {collation}) END)
        """;

    /// <summary>
    /// The database changes the case of the searched text as well, because without a suitable collation, it would do it
    /// differently than .NET.
    /// </summary>
    private static string Lower(string text, string collation) => $"""
        CASE WHEN octet_length({text}) = char_length({text}) THEN lower({text} COLLATE "C") {collation} ELSE lower({text} {collation}) END
        """;
}
