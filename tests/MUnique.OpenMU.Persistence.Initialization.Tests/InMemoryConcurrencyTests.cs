// <copyright file="InMemoryConcurrencyTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.Persistence.InMemory;

/// <summary>
/// Tests the in-memory persistence with concurrent contexts, like the ones of several game servers.
/// </summary>
[TestFixture]
internal class InMemoryConcurrencyTests
{
    private const int ContextCount = 8;
    private const int ObjectsPerContext = 2000;

    /// <summary>
    /// Tests that contexts can create, load, delete and save at the same time, without failing or losing an object.
    /// </summary>
    [Test]
    public async ValueTask ConcurrentContextsAsync()
    {
        var provider = new InMemoryPersistenceContextProvider();

        await Task.WhenAll(Enumerable.Range(0, ContextCount).Select(_ => Task.Run(() => UseContextAsync(provider)))).ConfigureAwait(false);

        using var context = provider.CreateNewContext();
        var accounts = await context.GetAsync<Account>().ConfigureAwait(false);
        Assert.That(accounts.Count(), Is.EqualTo(ContextCount * ObjectsPerContext / 2));
    }

    private static async Task UseContextAsync(InMemoryPersistenceContextProvider provider)
    {
        using var context = provider.CreateNewContext();
        for (var i = 0; i < ObjectsPerContext; i++)
        {
            var account = context.CreateNew<Account>();
            if (i % 2 == 0)
            {
                await context.DeleteAsync(account).ConfigureAwait(false);
            }

            await context.SaveChangesAsync().ConfigureAwait(false);
            if (i % 100 == 0)
            {
                _ = (await context.GetAsync<Account>().ConfigureAwait(false)).Count(a => a.LoginName is null);
            }
        }
    }
}
