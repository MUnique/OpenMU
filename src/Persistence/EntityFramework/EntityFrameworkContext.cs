// <copyright file="EntityFrameworkContext.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.EntityFramework;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.EntityFramework.Model;

/// <summary>
/// A implementation of <see cref="EntityFrameworkContextBase"/> which doesn't cache and always asks the database for objects.
/// </summary>
internal class EntityFrameworkContext : EntityFrameworkContextBase, ICharacterStatUpdateContext
{
    /// <summary>
    /// Initializes a new instance of the <see cref="EntityFrameworkContext" /> class.
    /// </summary>
    /// <param name="context">The db context.</param>
    /// <param name="loggerFactory">The logger factory.</param>
    /// <param name="repositoryProvider">The repository provider.</param>
    /// <param name="isOwner">If set to <c>true</c>, this instance owns the <see cref="EntityFrameworkContextBase.Context" />. That means it will be disposed when this instance will be disposed.</param>
    /// <param name="changeListener">The change listener.</param>
    public EntityFrameworkContext(DbContext context, ILoggerFactory loggerFactory, IContextAwareRepositoryProvider repositoryProvider, bool isOwner, IConfigurationChangeListener? changeListener)
        : base(context, repositoryProvider, isOwner, changeListener, loggerFactory.CreateLogger<EntityFrameworkContext>())
    {
    }

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<DataModel.Entities.Character>> GetCharactersWithStatsAboveAsync(IReadOnlyCollection<Guid> definitionIds, float maximum)
    {
        var characters = await CreateCharacterStatUpdateQuery(this.Context, definitionIds, maximum).ToListAsync().ConfigureAwait(false);
        foreach (var character in characters)
        {
            // A filtered Include marks this collection loaded. Later startup updates may need all stats.
            this.Context.Entry(character).Collection(c => c.RawAttributes).IsLoaded = false;
        }

        return characters;
    }

    /// <summary>
    /// Filters the affected owners and stats in the database, without recursive repository loading.
    /// </summary>
    /// <param name="context">The database context.</param>
    /// <param name="definitionIds">The affected attribute definition identifiers.</param>
    /// <param name="maximum">The threshold which must be exceeded.</param>
    /// <returns>The tracked query.</returns>
    internal static IQueryable<Character> CreateCharacterStatUpdateQuery(DbContext context, IReadOnlyCollection<Guid> definitionIds, float maximum)
    {
        var ids = definitionIds.Select(id => (Guid?)id).ToArray();
        return context.Set<Character>()
            .IgnoreAutoIncludes()
            .AsTracking()
            .Where(character => character.RawAttributes.Any(stat => ids.Contains(stat.DefinitionId) && stat.Value > maximum))
            .Include(character => character.RawAttributes.Where(stat => ids.Contains(stat.DefinitionId) && stat.Value > maximum))
            .ThenInclude(stat => stat.RawDefinition);
    }
}
