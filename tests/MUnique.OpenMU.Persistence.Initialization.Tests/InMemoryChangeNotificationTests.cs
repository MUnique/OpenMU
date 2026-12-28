// <copyright file="InMemoryChangeNotificationTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Moq;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Tests the change notifications of the in-memory persistence, which is used by the demo mode.
/// </summary>
[TestFixture]
internal class InMemoryChangeNotificationTests
{
    /// <summary>
    /// Tests that saving publishes the changes, except while the notifications are suspended.
    /// The server start relies on it: it saves the plugin configurations while they're being resolved,
    /// so a notification would request them again, without an end.
    /// </summary>
    [Test]
    public async ValueTask NoNotificationWhileSuspendedAsync()
    {
        var publisher = new Mock<IConfigurationChangePublisher>();
        var provider = new InMemoryPersistenceContextProvider(publisher.Object);
        using var context = provider.CreateNewTypedContext(typeof(PlugInConfiguration), false);
        var configuration = context.CreateNew<PlugInConfiguration>();

        using (context.SuspendChangeNotifications())
        {
            using (context.SuspendChangeNotifications())
            {
                await context.SaveChangesAsync().ConfigureAwait(false);
            }

            await context.SaveChangesAsync().ConfigureAwait(false);
        }

        publisher.Verify(p => p.ConfigurationChangedAsync(It.IsAny<Type>(), It.IsAny<Guid>(), It.IsAny<object>()), Times.Never);

        await context.SaveChangesAsync().ConfigureAwait(false);

        publisher.Verify(p => p.ConfigurationChangedAsync(typeof(PlugInConfiguration), It.IsAny<Guid>(), configuration), Times.Once);
    }
}
