// <copyright file="InboxEntryRepository.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.EntityFramework;

using System.Threading;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.Persistence.EntityFramework.Json;
using MUnique.OpenMU.Persistence.EntityFramework.Model;

/// <summary>
/// Repository for the entries of the inboxes, which loads them with their items.
/// </summary>
/// <remarks>
/// The generic way doesn't work here: the repository of the items only knows the ones of the configuration, e.g. of
/// merchants, so an entry would look empty. The items of an account are loaded with a json query for the same reason.
/// </remarks>
internal class InboxEntryRepository : GenericRepository<InboxEntry>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="InboxEntryRepository" /> class.
    /// </summary>
    /// <param name="repositoryProvider">The repository provider.</param>
    /// <param name="loggerFactory">The logger factory.</param>
    public InboxEntryRepository(IContextAwareRepositoryProvider repositoryProvider, ILoggerFactory loggerFactory)
        : base(repositoryProvider, loggerFactory, null)
    {
    }

    /// <inheritdoc />
    public override async ValueTask<InboxEntry?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        (this.RepositoryProvider as ICacheAwareRepositoryProvider)?.EnsureCachesForCurrentGameConfiguration();

        using var context = this.GetContext();
        if (context.Context.ChangeTracker.Entries<InboxEntry>().FirstOrDefault(entry => entry.Entity.Id == id) is { } tracked)
        {
            return tracked.Entity;
        }

        await context.Context.Database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var objectLoader = new AccountJsonObjectLoader((this.RepositoryProvider as CacheAwareRepositoryProvider)?.ConfigurationReferences);
            var entry = await objectLoader.LoadObjectAsync<InboxEntry>(id, context.Context, cancellationToken).ConfigureAwait(false);
            if (entry is not null)
            {
                context.Context.Attach(entry);
            }

            return entry;
        }
        finally
        {
            await context.Context.Database.CloseConnectionAsync().ConfigureAwait(false);
        }
    }
}
