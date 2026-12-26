// <copyright file="AccountDataSourceTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using System.Threading;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.Persistence;
using BasicModel = MUnique.OpenMU.Persistence.BasicModel;

/// <summary>
/// Tests for the <see cref="AccountDataSource"/>, which the admin panel shares between all account pages.
/// </summary>
[TestFixture]
public class AccountDataSourceTest
{
    /// <summary>
    /// Another account is loaded into a new context, because the context of the previous one still tracks
    /// its objects, e.g. an item which has been traded to the other account since then.
    /// </summary>
    [Test]
    public async Task OtherAccountIsLoadedIntoNewContextAsync()
    {
        var first = new BasicModel.Account { Id = Guid.NewGuid() };
        var second = new BasicModel.Account { Id = Guid.NewGuid() };
        var firstContext = CreateContext(first);
        var secondContext = CreateContext(second);
        using var source = CreateSource(firstContext, secondContext);

        Assert.That(await source.GetOwnerAsync(first.Id).ConfigureAwait(false), Is.SameAs(first));
        Assert.That(await source.GetOwnerAsync(second.Id).ConfigureAwait(false), Is.SameAs(second));

        firstContext.Verify(c => c.Dispose(), Times.Once);
        firstContext.Verify(c => c.GetByIdAsync<Account>(second.Id, It.IsAny<CancellationToken>()), Times.Never);
        Assert.That(await source.GetContextAsync(default).ConfigureAwait(false), Is.SameAs(secondContext.Object));
    }

    /// <summary>
    /// Unsaved changes are never discarded by loading another account.
    /// </summary>
    [Test]
    public async Task ContextWithChangesIsKeptAsync()
    {
        var first = new BasicModel.Account { Id = Guid.NewGuid() };
        var second = new BasicModel.Account { Id = Guid.NewGuid() };
        var firstContext = CreateContext(first, second);
        firstContext.SetupGet(c => c.HasChanges).Returns(true);
        using var source = CreateSource(firstContext, CreateContext());

        await source.GetOwnerAsync(first.Id).ConfigureAwait(false);
        Assert.That(await source.GetOwnerAsync(second.Id).ConfigureAwait(false), Is.SameAs(second));

        firstContext.Verify(c => c.Dispose(), Times.Never);
    }

    private static AccountDataSource CreateSource(params Mock<IPlayerContext>[] contexts)
    {
        var configurationSource = new Mock<IDataSource<GameConfiguration>>();
        configurationSource.Setup(s => s.GetOwnerAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(new GameConfiguration());
        var provider = new Mock<IPersistenceContextProvider>();
        var sequence = provider.SetupSequence(p => p.CreateNewPlayerContext(It.IsAny<GameConfiguration>()));
        foreach (var context in contexts)
        {
            sequence = sequence.Returns(context.Object);
        }

        return new AccountDataSource(NullLogger<DataSourceBase<Account>>.Instance, provider.Object, configurationSource.Object);
    }

    private static Mock<IPlayerContext> CreateContext(params BasicModel.Account[] accounts)
    {
        var context = new Mock<IPlayerContext>();
        foreach (var account in accounts)
        {
            context.Setup(c => c.GetByIdAsync<Account>(account.Id, It.IsAny<CancellationToken>())).ReturnsAsync((Account)account);
        }

        return context;
    }
}
