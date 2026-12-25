// <copyright file="ConfigurationSearchIndexCache.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Services;

using System.Diagnostics;
using System.Threading;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Web.AdminPanel.Operations.GlobalSearch;

/// <summary>
/// Caches configuration search entries for fast header search navigation.
/// </summary>
public class ConfigurationSearchIndexCache : IDisposable
{
    /// <summary>
    /// The time after a load without success in which it isn't tried again. Otherwise, every key which somebody presses
    /// in the search would try it.
    /// </summary>
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(30);

    private readonly IMigratableDatabaseContextProvider _persistenceContextProvider;
    private readonly IDataSource<GameConfiguration> _configDataSource;
    private readonly ILogger<ConfigurationSearchIndexCache> _logger;
    private readonly SetupService _setupService;
    private readonly ItemNameSnapshot _itemNames;
    private readonly TimeProvider _timeProvider;
    private readonly SemaphoreSlim _loadingLock = new(1, 1);

    private bool _isLoaded;
    private Exception? _lastFailure;
    private DateTimeOffset? _nextTry;
    private IReadOnlyList<ConfigurationSearchEntry> _entries = Array.Empty<ConfigurationSearchEntry>();

    /// <summary>
    /// Initializes a new instance of the <see cref="ConfigurationSearchIndexCache"/> class.
    /// </summary>
    /// <param name="persistenceContextProvider">The persistence context provider.</param>
    /// <param name="configDataSource">The configuration data source.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="setupService">The setup service.</param>
    /// <param name="itemNames">The names of the items, which change with a new database as well.</param>
    /// <param name="timeProvider">The time provider.</param>
    public ConfigurationSearchIndexCache(
        IMigratableDatabaseContextProvider persistenceContextProvider,
        IDataSource<GameConfiguration> configDataSource,
        ILogger<ConfigurationSearchIndexCache> logger,
        SetupService setupService,
        ItemNameSnapshot itemNames,
        TimeProvider timeProvider)
    {
        this._persistenceContextProvider = persistenceContextProvider;
        this._configDataSource = configDataSource;
        this._logger = logger;
        this._setupService = setupService;
        this._itemNames = itemNames;
        this._timeProvider = timeProvider;

        this._setupService.DatabaseInitialized += this.OnDatabaseInitializedAsync;

        _ = Task.Run(async () =>
        {
            try
            {
                await this.EnsureLoadedAsync().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                this._logger.LogDebug(ex, "Could not warmup configuration search index.");
            }
        });
    }

    /// <summary>
    /// Gets a value indicating whether the cache was loaded at least once.
    /// </summary>
    public bool IsLoaded => this._isLoaded;

    /// <summary>
    /// Gets a value indicating whether the last try to load the cache found a database without a configuration.
    /// </summary>
    public bool IsNotInstalled { get; private set; }

    /// <summary>
    /// Gets the cached entries.
    /// </summary>
    public IReadOnlyList<ConfigurationSearchEntry> Entries => this._entries;

    /// <inheritdoc/>
    public void Dispose()
    {
        this._setupService.DatabaseInitialized -= this.OnDatabaseInitializedAsync;
        this._loadingLock.Dispose();
    }

    /// <summary>
    /// Ensures the cache is populated, if there is a configuration. A failed try is repeated by a later call,
    /// but not in the next seconds.
    /// </summary>
    /// <param name="cancellationToken">The cancellation token. It only cancels waiting, because others could need the entries as well.</param>
    /// <returns>A task.</returns>
    /// <exception cref="InvalidOperationException">The entries couldn't be loaded.</exception>
    public async Task EnsureLoadedAsync(CancellationToken cancellationToken = default)
    {
        if (this._isLoaded)
        {
            return;
        }

        await this._loadingLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        await this.LoadAndReleaseLockAsync().WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task LoadAndReleaseLockAsync()
    {
        try
        {
            if (this._isLoaded)
            {
                return;
            }

            if (this._timeProvider.GetUtcNow() < this._nextTry)
            {
                if (this._lastFailure is not null)
                {
                    throw new InvalidOperationException("The configuration couldn't be loaded.", this._lastFailure);
                }

                return;
            }

            IReadOnlyList<ConfigurationSearchEntry>? entries;
            try
            {
                entries = await this.LoadEntriesAsync().ConfigureAwait(false);
                this._lastFailure = null;
            }
            catch (Exception ex)
            {
                this._logger.LogWarning(ex, "Could not load the configuration search index.");
                this._lastFailure = ex;
                throw new InvalidOperationException("The configuration couldn't be loaded.", ex);
            }
            finally
            {
                this._nextTry = this._timeProvider.GetUtcNow() + RetryDelay;
            }

            this.IsNotInstalled = entries is null;
            if (entries is not null)
            {
                this._entries = entries;
                this._isLoaded = true;
            }
        }
        finally
        {
            this._loadingLock.Release();
        }
    }

    private async ValueTask OnDatabaseInitializedAsync()
    {
        await this._loadingLock.WaitAsync().ConfigureAwait(false);
        try
        {
            this._entries = Array.Empty<ConfigurationSearchEntry>();
            this._isLoaded = false;
            this._nextTry = null;
            this._itemNames.Clear();
        }
        finally
        {
            this._loadingLock.Release();
        }

        try
        {
            await this.EnsureLoadedAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            this._logger.LogDebug(ex, "Could not load configuration search index on database initialization.");
        }
    }

    /// <summary>
    /// Loads the entries.
    /// </summary>
    /// <returns>The entries; <c>null</c>, if no configuration is installed yet.</returns>
    private async Task<IReadOnlyList<ConfigurationSearchEntry>?> LoadEntriesAsync()
    {
        var stopwatch = Stopwatch.StartNew();
        if (!await this._persistenceContextProvider.CanConnectToDatabaseAsync().ConfigureAwait(false))
        {
            throw new InvalidOperationException("The database is unavailable.");
        }

        if (!await this._persistenceContextProvider.DatabaseExistsAsync().ConfigureAwait(false))
        {
            return null;
        }

        using var context = this._persistenceContextProvider.CreateNewConfigurationContext();
        var gameConfigurationId = await context.GetDefaultGameConfigurationIdAsync(default).ConfigureAwait(false);
        if (gameConfigurationId is not { } id || id == Guid.Empty)
        {
            return null;
        }

        var gameConfiguration = await this._configDataSource.GetOwnerAsync(id).ConfigureAwait(false);
        this._logger.LogInformation("Configuration search data loaded in {0} ms.", stopwatch.ElapsedMilliseconds);
        stopwatch.Restart();

        var result = await ConfigurationSearchIndexer.BuildSearchIndexAsync(gameConfiguration, id).ConfigureAwait(false);
        stopwatch.Stop();
        this._logger.LogInformation(
            "Configuration search index loaded with {0} entries in {1} ms.",
            result.Count,
            stopwatch.ElapsedMilliseconds);
        return result;
    }
}
