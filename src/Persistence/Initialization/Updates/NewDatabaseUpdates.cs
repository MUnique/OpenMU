// <copyright file="NewDatabaseUpdates.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

/// <summary>
/// Marks the updates of a version as installed on a database which was just initialized.
/// </summary>
/// <remarks>
/// The initialized data already contains the changes of the updates. Plug-in data is installed separately through
/// <see cref="IPlugInDataSource"/>, not through configuration updates.
/// </remarks>
internal static class NewDatabaseUpdates
{
    /// <summary>
    /// Marks the updates as installed.
    /// </summary>
    /// <param name="context">The context of the initialization.</param>
    /// <param name="updates">The updates of the initialized version.</param>
    public static ValueTask InstallAsync(IContext context, IEnumerable<IConfigurationUpdatePlugIn> updates)
    {
        foreach (var update in updates)
        {
            var entry = context.CreateNew<DataModel.Configuration.ConfigurationUpdate>();
            entry.Key = update.Key;
            entry.Version = update.Version;
            entry.Name = update.Name;
            entry.Description = update.Description;
            entry.CreatedAt = update.CreatedAt;
            entry.UpdatedAt = update.UpdatedAt;
            entry.InstalledAt = DateTime.UtcNow;
        }

        return default;
    }
}
