// <copyright file="SetupService.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence;

using System.Threading;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Network.PlugIns;
using MUnique.OpenMU.PlugIns;
using Nito.AsyncEx.Synchronous;

/// <summary>
/// Service that allows set the server database up.
/// </summary>
public class SetupService
{
    private readonly IMigratableDatabaseContextProvider _contextProvider;

    private readonly PlugInManager _plugInManager;

    private ICollection<IDataInitializationPlugIn>? _availableInitializationPlugIns;

    /// <summary>
    /// Initializes a new instance of the <see cref="SetupService"/> class.
    /// </summary>
    /// <param name="contextProvider">The context provider.</param>
    /// <param name="plugInManager">The plugin manager.</param>
    public SetupService(IMigratableDatabaseContextProvider contextProvider, PlugInManager plugInManager)
    {
        this._contextProvider = contextProvider;
        this._plugInManager = plugInManager;
    }

    /// <summary>
    /// Occurs before the database gets re-created, so that the subscribers can stop
    /// accessing it until the initialization is finished.
    /// </summary>
    public event AsyncEventHandler? DatabaseInitializing;

    /// <summary>
    /// Occurs when the database got initialized.
    /// </summary>
    public event AsyncEventHandler? DatabaseInitialized;

    /// <summary>
    /// Gets a value indicating whether the data of the last (re-)initialization of the database
    /// was restored from a backup or snapshot, instead of being created by a data initialization.
    /// </summary>
    /// <remarks>
    /// Subscribers of <see cref="DatabaseInitialized"/> can use it to adapt only freshly created data.
    /// </remarks>
    public bool IsDataRestoredFromBackup { get; private set; }

    /// <summary>
    /// Gets the versions.
    /// </summary>
    public ICollection<IDataInitializationPlugIn> Versions => this._availableInitializationPlugIns
        ??= (this._plugInManager.GetStrategyProvider<string, IDataInitializationPlugIn>() ?? throw new InvalidOperationException("No data initialization plugins were found."))
        .AvailableStrategies
        .OrderByDescending(s => s.Caption)
        .ToList();

    /// <summary>
    /// Gets a value indicating whether this application can connect to a database.
    /// </summary>
    public bool CanConnectToDatabase
    {
        get
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            return this._contextProvider.CanConnectToDatabaseAsync(cts.Token).WaitAndUnwrapException();
        }
    }

    /// <summary>
    /// Gets a value indicating whether the data is installed.
    /// </summary>
    public bool IsInstalled
    {
        get
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            return this._contextProvider.DatabaseExistsAsync(cts.Token).WaitAndUnwrapException();
        }
    }

    /// <summary>
    /// Gets a value indicating whether the database requires an update.
    /// </summary>
    public bool IsUpdateRequired
    {
        get
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            return !this._contextProvider.IsDatabaseUpToDateAsync(cts.Token).WaitAndUnwrapException();
        }
    }

    /// <summary>
    /// Gets a value indicating whether the data is initialized.
    /// </summary>
    public async ValueTask<bool> IsDataInitializedAsync()
    {
        return await this.GetDataInitializationStateAsync().ConfigureAwait(false) == DataInitializationState.Initialized;
    }

    /// <summary>
    /// Gets the state of the data initialization.
    /// In contrast to <see cref="IsDataInitializedAsync"/>, it tells a failed check
    /// apart from an actually empty database.
    /// </summary>
    /// <returns>The state of the data initialization.</returns>
    public async ValueTask<DataInitializationState> GetDataInitializationStateAsync()
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            using var context = this._contextProvider.CreateNewConfigurationContext();
            var id = await context.GetDefaultGameConfigurationIdAsync(cts.Token).ConfigureAwait(false);
            return id is not null ? DataInitializationState.Initialized : DataInitializationState.NotInitialized;
        }
        catch
        {
            return DataInitializationState.Unknown;
        }
    }

    /// <summary>
    /// Gets the current game client definition.
    /// </summary>
    public async ValueTask<ClientVersion?> GetCurrentGameClientVersionAsync()
    {
        using var context = this._contextProvider.CreateNewConfigurationContext();
        var definition = (await context.GetAsync<GameClientDefinition>().ConfigureAwait(false)).FirstOrDefault();
        return definition is { } ? new ClientVersion(definition.Season, definition.Episode, definition.Language) : null;
    }

    /// <summary>
    /// Installs the updates asynchronous.
    /// </summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    public async Task InstallUpdatesAsync(CancellationToken cancellationToken)
    {
        await this._contextProvider.ApplyAllPendingUpdatesAsync().ConfigureAwait(false);
        await this._contextProvider.WaitForUpdatedDatabaseAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Restores the database with the given action, which is responsible for creating the database
    /// and filling it with data. In contrast to <see cref="CreateDatabaseAsync(Func{Task})"/>, the database is
    /// not created before - a snapshot brings its own schema.
    /// </summary>
    /// <param name="restore">The action which restores the database.</param>
    public async Task RestoreDatabaseAsync(Func<Task> restore)
    {
        if (this.DatabaseInitializing is { } initializingHandler)
        {
            await initializingHandler.Invoke().ConfigureAwait(false);
        }

        await restore().ConfigureAwait(false);
        this._contextProvider.ResetCache();
        this.IsDataRestoredFromBackup = true;

        if (this.DatabaseInitialized is { } eventHandler)
        {
            await eventHandler.Invoke().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Creates the database.
    /// </summary>
    /// <param name="dataInitialization">The data initialization action.</param>
    public Task CreateDatabaseAsync(Func<Task> dataInitialization)
    {
        return this.CreateDatabaseAsync(dataInitialization, false).AsTask();
    }

    /// <summary>
    /// Creates the database.
    /// </summary>
    /// <param name="dataInitialization">The data initialization action.</param>
    /// <param name="restoresBackup">If set to <c>true</c>, the <paramref name="dataInitialization"/> restores a backup
    /// instead of creating new data, see <see cref="IsDataRestoredFromBackup"/>.</param>
    public async ValueTask CreateDatabaseAsync(Func<Task> dataInitialization, bool restoresBackup)
    {
        if (this.DatabaseInitializing is { } initializingHandler)
        {
            await initializingHandler.Invoke().ConfigureAwait(false);
        }

        using var update = await this._contextProvider.ReCreateDatabaseAsync().ConfigureAwait(false);
        await dataInitialization().ConfigureAwait(false);
        this.IsDataRestoredFromBackup = restoresBackup;
        if (this.DatabaseInitialized is { } eventHandler)
        {
            // We have to invoke the subscribers one after another, because a multicast
            // delegate would just return the ValueTask of the last subscriber. The
            // subscribers rely on their registration order, so they must not run in parallel.
            foreach (var subscriber in eventHandler.GetInvocationList().OfType<AsyncEventHandler>())
            {
                await subscriber.Invoke().ConfigureAwait(false);
            }
        }
    }
}