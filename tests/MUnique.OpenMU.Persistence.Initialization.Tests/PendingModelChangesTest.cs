// <copyright file="PendingModelChangesTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.EntityFrameworkCore;
using MUnique.OpenMU.Persistence.EntityFramework;
using MUnique.OpenMU.Persistence.EntityFramework.AdminAuth;

/// <summary>
/// Tests that every change of the data model has a migration. The corresponding warning of the entity framework is
/// ignored (see <see cref="ConnectionConfigurator"/>), so a forgotten migration would only be noticed when a query fails.
/// It compares the model with the model snapshot of the migrations, so it doesn't need a database.
/// </summary>
[TestFixture]
internal class PendingModelChangesTest
{
    /// <summary>
    /// Tests that there is a migration for every change of the game database.
    /// </summary>
    [Test]
    public void GameDatabaseHasNoPendingModelChanges()
    {
        using var context = new EntityDataContextFactory().CreateDbContext([]);
        AssertNoPendingModelChanges(context);
    }

    /// <summary>
    /// Tests that there is a migration for every change of the database schema of the admin panel.
    /// </summary>
    [Test]
    public void AdminPanelHasNoPendingModelChanges()
    {
        using var context = new AdminPanelContextFactory().CreateDbContext([]);
        AssertNoPendingModelChanges(context);
    }

    private static void AssertNoPendingModelChanges(DbContext context)
    {
        Assert.That(
            context.Database.HasPendingModelChanges(),
            Is.False,
            $"The model of the {context.GetType().Name} changed without a migration. See src/Persistence/EntityFramework/Migrations/Cheatsheet.md about how to add one.");
    }
}
