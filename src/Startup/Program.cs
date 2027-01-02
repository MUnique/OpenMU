// <copyright file="Program.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Startup;

using System;
using System.Collections.Concurrent;
using System.ComponentModel.Design;
using System.Diagnostics;
using System.IO;
using System.Text.Json.Serialization;
using System.Threading;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.ChatServer;
using MUnique.OpenMU.ConnectServer;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.Discord;
using MUnique.OpenMU.FriendServer;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameLogic.PlugIns.GameEvents;
using MUnique.OpenMU.GameLogic.TestActors;
using MUnique.OpenMU.GameServer;
using MUnique.OpenMU.GuildServer;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.LoginServer;
using MUnique.OpenMU.Network;
using MUnique.OpenMU.Network.Analyzer;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.AdminAuth;
using MUnique.OpenMU.Persistence.EntityFramework;
using MUnique.OpenMU.Persistence.EntityFramework.AdminAuth;
using MUnique.OpenMU.Persistence.EntityFramework.Json;
using MUnique.OpenMU.Persistence.Initialization;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.Persistence.Initialization.Version075;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.PlugIns;
using MUnique.OpenMU.Startup.TestActors;
using MUnique.OpenMU.Telemetry;
using MUnique.OpenMU.Web.AdminPanel;
using MUnique.OpenMU.Web.AdminPanel.API;
using MUnique.OpenMU.Web.AdminPanel.Mcp;
using MUnique.OpenMU.Web.Map;
using MUnique.OpenMU.Web.Map.Map;
using MUnique.OpenMU.Web.Shared;
using Nito.AsyncEx.Synchronous;
using Serilog;
using Serilog.Debugging;
using Serilog.Extensions.Logging;

/// <summary>
/// The startup class for an all-in-one game server.
/// </summary>
internal sealed class Program : IDisposable
{
    private static bool _confirmExit;
    private static SystemConfiguration? _systemConfiguration;

    private readonly IDictionary<int, IGameServer> _gameServers = new ConcurrentDictionary<int, IGameServer>();
    private readonly ManageableServerList _servers = new();
    private readonly Serilog.ILogger _logger;
    private readonly LoggerProviderCollection _loggerProviders = new();
    private readonly IConfiguration _configuration;
    private readonly IPlugInConfigurationDefaults _plugInConfigurationDefaults = new PlugInConfigurationDefaults();

    private IHost? _serverHost;

    /// <summary>
    /// Initializes a new instance of the <see cref="Program"/> class.
    /// </summary>
    public Program()
    {
        AppDomain.CurrentDomain.UnhandledException += this.OnUnhandledException;
        SelfLog.Enable(Console.Error);
        var configuration = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", false, true)
            .AddJsonFile($"appsettings.{Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Production"}.json", true, true)
            .AddEnvironmentVariables()
            .Build();

        this._configuration = configuration;
        this._logger = new LoggerConfiguration()
            .ReadFrom.Configuration(configuration)
            .WriteTo.Providers(this._loggerProviders)
            .CreateLogger();
    }

    /// <summary>
    /// Gets the resolved server time zone (from <see cref="SystemConfiguration.TimeZoneId"/>),
    /// used to interpret the times of periodic event schedules. Defaults to <see cref="TimeZoneInfo.Utc"/>.
    /// </summary>
    internal static TimeZoneInfo ServerTimeZone { get; private set; } = TimeZoneInfo.Utc;

    /// <summary>
    /// The main method.
    /// </summary>
    /// <param name="args">The command line args.</param>
    public static async Task Main(string[] args)
    {
        using var exitCts = new CancellationTokenSource();
        var exitToken = exitCts.Token;

        void OnCancelKeyPress(object? sender, ConsoleCancelEventArgs e)
        {
            if (_confirmExit)
            {
#pragma warning disable VSTHRD103 // The CancelKeyPress handler is synchronous and can't await CancelAsync.
                exitCts.Cancel();
#pragma warning restore VSTHRD103
                Console.CancelKeyPress -= OnCancelKeyPress;
                Console.WriteLine("\nBye! Press enter to finish");
            }
            else
            {
                _confirmExit = true;
                Console.Write("\nConfirm shutdown? (y/N) ");
            }
        }

        Console.CancelKeyPress += OnCancelKeyPress;

        AppDomain.CurrentDomain.ProcessExit += (sender, eventArgs) =>
        {
            if (!exitToken.IsCancellationRequested)
            {
#pragma warning disable VSTHRD103 // The ProcessExit handler is synchronous. The cancellation must be requested before it returns, because the process is already exiting.
                exitCts.Cancel();
#pragma warning restore VSTHRD103
                Debug.WriteLine("KILL");
            }
        };

        using var program = new Program();
        try
        {
            await program.InitializeAsync(args).ConfigureAwait(false);
        }
        catch (Exception ex) when (FindStartupCancellation(ex) is { } cancellation)
        {
            Console.WriteLine(cancellation.Message);
            Environment.ExitCode = 1;

            // The exit handler above cancels the source unless it's cancelled already, but it's disposed when we return.
            await exitCts.CancelAsync().ConfigureAwait(false);
            return;
        }

        while (!exitToken.IsCancellationRequested)
        {
            await Task.Delay(100).ConfigureAwait(false);

            if (_systemConfiguration?.ReadConsoleInput is true)
            {
                await HandleConsoleInputAsync(exitCts, exitToken).ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Program"/> class.
    /// </summary>
    /// <param name="args">The command line args.</param>
    public async Task InitializeAsync(string[] args)
    {
        JsonConverterRegistry.RegisterConverter(new LocalizedStringJsonConverter());
        JsonConverterRegistry.RegisterConverter(new BinaryAsHexJsonConverter());

        this._logger.Information("Creating host...");
        this._serverHost = await this.CreateHostAsync(args).ConfigureAwait(false);

        var autoStart = _systemConfiguration?.AutoStart is true
                        || args.Contains("-autostart")
                        || !this.IsAdminPanelEnabled(args);

        if (_systemConfiguration is { }
            && this._serverHost.Services.GetService<IIpAddressResolver>() is ConfigurableIpResolver resolver)
        {
            resolver.Configure(_systemConfiguration.IpResolver, _systemConfiguration.IpResolverParameter);
        }

        if (autoStart)
        {
            foreach (var chatServer in this._servers.OfType<ChatServer>())
            {
                await chatServer.StartAsync().ConfigureAwait(false);
            }

            foreach (var gameServer in this._gameServers.Values)
            {
                await gameServer.StartAsync().ConfigureAwait(false);
            }

            foreach (var connectServer in this._servers.OfType<IConnectServer>())
            {
                await connectServer.StartAsync().ConfigureAwait(false);
            }
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        this._serverHost?.StopAsync().WaitAndUnwrapException();
        this._serverHost?.Dispose();
    }

    /// <summary>
    /// Finds the <see cref="StartupCancelledException"/> in the given exception, which can be wrapped, e.g. when the
    /// context provider is created while the host resolves its services.
    /// </summary>
    /// <param name="exception">The exception.</param>
    /// <returns>The found cancellation; <c>null</c>, if there is none.</returns>
    private static StartupCancelledException? FindStartupCancellation(Exception exception)
    {
        return exception switch
        {
            StartupCancelledException cancellation => cancellation,
            AggregateException aggregate => aggregate.InnerExceptions.Select(FindStartupCancellation).FirstOrDefault(found => found is not null),
            { InnerException: { } inner } => FindStartupCancellation(inner),
            _ => null,
        };
    }

    private static void DisplayCommands()
    {
        var commandList = "help, exit, gc, pid";
        Console.WriteLine($"Commands available: {commandList}");
    }

    private static async Task HandleConsoleInputAsync(CancellationTokenSource exitCts, CancellationToken exitToken)
    {
        Console.Write("> ");
        var input = (await Console.In.ReadLineAsync(exitToken).ConfigureAwait(false))?.ToLower();

        switch (input)
        {
            case "y" when _confirmExit:
            case "exit":
                await exitCts.CancelAsync().ConfigureAwait(false);
                break;
            case "gc":
                GC.Collect();
                Console.WriteLine("Garbage Collected!");
                break;
            case "pid":
                var process = Process.GetCurrentProcess();
                var pid = process.Id.ToString();
                Console.WriteLine($"PID: {pid}");
                break;
            case "?":
            case "help":
                DisplayCommands();
                break;
            case "":
            case null:
                break;
            default:
                Console.WriteLine("Unknown command");
                DisplayCommands();
                break;
        }

        if (_confirmExit && !string.IsNullOrWhiteSpace(input))
        {
            _confirmExit = false;
        }
    }

    private static IPacketCaptureService CreatePacketCaptureService(IServiceProvider serviceProvider)
    {
        var serverProvider = serviceProvider.GetService<IServerProvider>()
                             ?? throw new InvalidOperationException($"{nameof(IServerProvider)} not registered.");
        var bufferSize = _systemConfiguration?.NetworkAnalyzerLiveBufferSize ?? 0;
        return new PacketCaptureService(
            serverProvider,
            bufferSize > 0 ? bufferSize : LiveCapturedConnection.DefaultMaximumPacketCount);
    }

    /// <summary>
    /// Determines whether the database schema and the mandatory configuration updates are applied
    /// at start without asking the user.
    /// </summary>
    /// <param name="contextProvider">The context provider.</param>
    /// <returns><c>true</c>, if <see cref="SystemConfiguration.AutoUpdateSchema"/> is set.</returns>
    private static async Task<bool> ShouldUpdateAutomaticallyAsync(IMigratableDatabaseContextProvider contextProvider)
    {
        return _systemConfiguration?.AutoUpdateSchema is true
               || await contextProvider.ShouldDoAutoSchemaUpdateAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Creates a plugin manager with the configuration update plugins, which are active according to their plugin configurations.
    /// </summary>
    /// <param name="contextProvider">The context provider.</param>
    /// <param name="loggerFactory">The logger factory.</param>
    /// <returns>The plugin manager.</returns>
    private static async Task<PlugInManager> CreateUpdatePlugInManagerAsync(IPersistenceContextProvider contextProvider, ILoggerFactory loggerFactory)
    {
        var plugInManager = new PlugInManager(null, loggerFactory, null, null);
        plugInManager.DiscoverAndRegisterPlugInsOf<IConfigurationUpdatePlugIn>();

        // An update which is deactivated in its plugin configuration isn't offered on the admin panel either.
        var updateTypeIds = plugInManager.KnownPlugInTypes.Select(type => type.GUID).ToHashSet();
        using var context = contextProvider.CreateNewTypedContext(typeof(PlugInConfiguration), false);
        var configurations = await context.GetAsync<PlugInConfiguration>().ConfigureAwait(false);
        plugInManager.ReadConfigurations(configurations.Where(configuration => updateTypeIds.Contains(configuration.TypeId)));
        return plugInManager;
    }

    private static async ValueTask ApplyPortOffsetAsync(string[] args, IPersistenceContextProvider contextProvider)
    {
        // The offset (e.g. -portOffset:100) lets a demo server run beside another instance on the same machine.
        // It's only applied to the freshly initialized in-memory data, because a database keeps the ports
        // between starts; there, they are changed in the admin panel instead.
        var offset = ServerPortOffset.Parse(args);
        if (offset == 0)
        {
            return;
        }

        using var context = contextProvider.CreateNewConfigurationContext();
        await ServerPortOffset.ApplyAsync(context, offset).ConfigureAwait(false);
    }

    private void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.IsTerminating)
        {
            this._logger.Fatal(e.ExceptionObject as Exception, "Unhandled exception leading to terminating application: {0}", e.ExceptionObject);
        }
        else
        {
            this._logger.Error(e.ExceptionObject as Exception, "Unhandled exception: {0}", e.ExceptionObject);
        }
    }

    /// <summary>
    /// Adds the logging with Serilog and, if an OTLP endpoint is configured, the export of
    /// logs, metrics and traces with OpenTelemetry.
    /// </summary>
    /// <param name="builder">The web application builder.</param>
    /// <remarks>
    /// Serilog stays in charge of the log levels, the console and the log files.
    /// It writes to the logger providers of the host as well, of which only the OpenTelemetry
    /// one is left - otherwise, the console of the host would get every entry twice.
    /// </remarks>
    private void AddLoggingAndTelemetry(WebApplicationBuilder builder)
    {
        if (!builder.Configuration.IsOtlpExportConfigured())
        {
            builder.Host.UseSerilog(this._logger);
            return;
        }

        builder.Logging.ClearProviders();
        builder.AddOpenTelemetry("openmu");

        var metricsRegistry = new MetricsRegistry();
        metricsRegistry.AddNetworkMeters();
        metricsRegistry.AddMeters(GameLogic.Metrics.Meters);
        builder.AddOpenTelemetryMetrics(metricsRegistry);

        builder.Host.UseSerilog(this._logger, providers: this._loggerProviders);
    }

    private async Task<IHost> CreateHostAsync(string[] args)
    {
        PlugInAssemblies.EnsureLoaded(
            typeof(GameLogic.GameContext),
            typeof(DataInitialization),
            typeof(OpenMU.GameServer.GameServer),
            typeof(Network.Connection));

        var addAdminPanel = this.IsAdminPanelEnabled(args);
        if (!ConnectionConfigurator.IsInitialized)
        {
            // It's already initialized, when tests start the server with a database of their own or more than once.
            await new ConfigFileDatabaseConnectionStringProvider().InitializeAsync(default).ConfigureAwait(false);
        }

        var builder = WebApplication.CreateBuilder(args);

        this.AddLoggingAndTelemetry(builder);
        if (addAdminPanel)
        {
            // The storage of the admin panel users has to be registered before the panel itself,
            // which only adds a fallback when nothing else is registered.
            builder.Services.AddAdminUserRepository();
            builder.Services.AddSingleton<IBackupService>(s =>
            {
                var contextProvider = s.GetRequiredService<IMigratableDatabaseContextProvider>();
                if (contextProvider is IPersistenceContextProvider persistenceContextProvider)
                {
                    return new BackupService(persistenceContextProvider, s.GetRequiredService<IAdminUserRepository>());
                }

                return new InMemoryBackupService(s.GetRequiredService<IPersistenceContextProvider>(), s.GetRequiredService<IAdminUserRepository>());
            });
            if (!args.Contains("-demo"))
            {
                // Snapshots and reports of the database are only possible when there is a real database.
                builder.Services.AddSingleton<IDatabaseSnapshotService, DatabaseSnapshotService>();
                builder.Services.AddGameDatabaseQueries();
            }

            builder.Services.AddSingleton(new MUnique.OpenMU.Web.AdminPanel.Operations.AdminAuditSettings { IsDemo = args.Contains("-demo") });
            builder.AddAdminPanel(includeMapApp: true);
            builder.Services.AddAdminMcp(builder.Configuration);
        }

        builder.Services.AddSingleton(this._servers)
            .AddSingleton<IList<IManageableServer>>(this._servers)
            .AddSingleton<IConfigurationChangePublisher, ConfigurationChangeHandler>()
            .AddSingleton<IConfigurationChangeListener, ConfigurationChangeListener>()
            .AddSingleton<ConfigurationChangeMediator>()
            .AddSingleton<IConfigurationChangeMediator>(s => s.GetRequiredService<ConfigurationChangeMediator>())
            .AddSingleton<IConfigurationChangeMediatorListener>(s => s.GetRequiredService<ConfigurationChangeMediator>())
            .AddSingleton(s => this.CreateIpResolver(s, args))
            .AddSingleton(this._gameServers)
            .AddSingleton(this._gameServers.Values)
            .AddSingleton(s =>
                this.DeterminePersistenceContextProviderAsync(
                    args,
                    s.GetService<ILoggerFactory>() ?? throw new InvalidOperationException($"{nameof(ILoggerFactory)} not registered."),
                    s.GetService<IConfigurationChangeListener>() ?? throw new InvalidOperationException($"{nameof(IConfigurationChangeListener)} not registered."),
                    s.GetService<IConfigurationChangePublisher>() ?? throw new InvalidOperationException($"{nameof(IConfigurationChangePublisher)} not registered."))
                    .WaitAndUnwrapException())
            .AddSingleton<IPersistenceContextProvider>(s => s.GetService<IMigratableDatabaseContextProvider>()!)
            .AddSingleton<Lazy<IPersistenceContextProvider>>(s => new(() => s.GetService<IMigratableDatabaseContextProvider>()!))
            .AddSingleton<ILoginServer, LoginServer>()
            .AddSingleton<IGuildServer, GuildServer>()
            .AddSingleton<IGuildServerAdministration>(s => (GuildServer)s.GetRequiredService<IGuildServer>())
            .AddSingleton<IFriendServer, FriendServer>()
            .AddDiscordIntegration(builder.Configuration.GetSection(DiscordSettings.SectionName), () => ServerTimeZone)
            .AddSingleton<IGameEventListener, GameEventPlugInListener>()
            .AddSingleton<ChatServer>()
            .AddSingleton<IChatServer>(s => s.GetService<ChatServer>()!)
            .AddSingleton<ConnectServerFactory>()
            .AddSingleton<ConnectServerContainer>()
            .AddSingleton<IConnectServerInstanceManager>(provider => provider.GetService<ConnectServerContainer>()!)
            .AddSingleton<GameServerContainer>()
            .AddSingleton<IGameServerInstanceManager>(provider => provider.GetService<GameServerContainer>()!)
            .AddSingleton<IEventPublisher>(provider => provider.GetRequiredService<GameServerContainer>().EventPublisher)
            .AddScoped<IMapFactory, JavascriptMapFactory>()
            .AddCircuitConnectionState()
            .AddSingleton<SetupService>()
            .AddSingleton<IEnumerable<IConnectServer>>(provider => provider.GetService<ConnectServerContainer>() ?? throw new Exception($"{nameof(ConnectServerContainer)} not registered."))
            .AddSingleton<IGuildChangePublisher, GuildChangeToGameServerPublisher>()
            .AddSingleton<IFriendNotifier, FriendNotifierToGameServer>()
            .AddSingleton<PlugInManager>()
            .AddSingleton<IServerProvider, LocalServerProvider>()
            .AddSingleton<IPacketCaptureService>(CreatePacketCaptureService)
            .AddSingleton<ICollection<PlugInConfiguration>>(this.PlugInConfigurationsFactory)
            .AddTransient<ReferenceHandler, ByDataSourceReferenceHandler>(provider =>
            {
                var persistenceContextProvider = provider.GetService<IPersistenceContextProvider>();
                var dataSource = new GameConfigurationDataSource(
                    provider.GetService<ILogger<GameConfigurationDataSource>>()!,
                    persistenceContextProvider!);
                using var configurationContext = persistenceContextProvider!.CreateNewConfigurationContext();
                var configId = configurationContext.GetDefaultGameConfigurationIdAsync(default).AsTask().WaitAndUnwrapException();
                if (configId is { } gameConfigurationId)
                {
                    dataSource.GetOwnerAsync(gameConfigurationId).AsTask().WaitAndUnwrapException();
                }
                else
                {
                    // The database doesn't contain a game configuration yet. It's created later,
                    // e.g. through the admin panel. The data source is then loaded again,
                    // see OnDatabaseInitializedAsync.
                    this._logger.Debug("No game configuration found in the database, so the data source is not loaded yet.");
                }

                var referenceHandler = new ByDataSourceReferenceHandler(dataSource);
                return referenceHandler;
            })
            .AddSingleton<IDataSource<GameConfiguration>, GameConfigurationDataSource>()
            .AddHostedService<ChatServerContainer>()
            .AddHostedService<GameServerContainer>()
            .AddHostedService(provider => provider.GetService<GameServerContainer>()!)
            .AddHostedService(provider => provider.GetService<ConnectServerContainer>()!)
            .AddNetworkObservation()
            .AddControllers().AddApplicationPart(typeof(ServerController).Assembly);

        this.AddActorControlEndpoint(builder.Services);

        var host = builder.Build();

        // The bot is listed with the other servers, e.g. in the admin panel.
        this._servers.Add(host.Services.GetRequiredService<DiscordIntegration>());

        // NpgsqlLoggingConfiguration.InitializeLogging(host.Services.GetRequiredService<ILoggerFactory>())
        this._logger.Information("Host created");

        if (addAdminPanel)
        {
            host.UseAdminMcpProtection();
            host.ConfigureAdminPanel();
            host.MapAdminMcp();
        }

        // When the server is started with an uninitialized database, the plugin configurations
        // are not available yet. They're created during the data initialization, so we have to
        // load them afterwards. The subscribers are invoked one after another in the order of
        // their registration, so we subscribe before the host is started (and with it, the
        // server containers) to get the plugins ready before the servers are restarted.
        var setupService = host.Services.GetRequiredService<SetupService>();
        if (args.Contains("-demo"))
        {
            // When the demo data is created again on the setup page, it comes with the default ports.
            // The offset has to be applied before the server containers restart the servers.
            ServerPortOffset.ApplyAfterReinitialization(setupService, host.Services.GetRequiredService<IPersistenceContextProvider>(), ServerPortOffset.Parse(args));
        }

        setupService.DatabaseInitialized += () => this.OnDatabaseInitializedAsync(host.Services);

        this._logger.Information("Starting host...");
        var stopwatch = new Stopwatch();
        stopwatch.Start();

        await host.StartAsync().ConfigureAwait(false);
        stopwatch.Stop();
        this._logger.Information("Host started, elapsed time: {elapsed}", stopwatch.Elapsed);
        this._logger.Information("Admin Panel bound to urls: {urls}", string.Join("; ", host.Urls));
        return host;
    }

    /// <summary>
    /// Adds the test actor control endpoint, but only when <c>OPENMU_ACTOR_PORT</c> names a
    /// port; it binds loopback unless <c>OPENMU_ACTOR_ADDRESS</c> says otherwise. It is
    /// unauthenticated development tooling and stays off by default, and it is registered after
    /// the server containers on purpose -
    /// hosted services are stopped in reverse order, so the actors are logged out (and their
    /// progress saved) before the game servers go down.
    /// </summary>
    /// <param name="services">The service collection.</param>
    private void AddActorControlEndpoint(IServiceCollection services)
    {
        if (ActorControlService.ConfiguredOptions is not { } actorOptions)
        {
            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ActorControlService.PortVariableName)))
            {
                this._logger.Warning("{portVariable} is set, but it or {addressVariable} is not valid; the actor control endpoint stays off.", ActorControlService.PortVariableName, ActorControlService.AddressVariableName);
            }

            return;
        }

        this._logger.Information("Actor control endpoint enabled on {endPoint}", actorOptions.EndPoint);
        services
            .AddSingleton(actorOptions)
            .AddSingleton<IGameServerContextLocator>(_ => new GameServerContextLocator(this._gameServers))
            .AddSingleton<IActorFactory, ActorFactory>()
            .AddSingleton<IActorRegistry, ActorRegistry>()
            .AddSingleton<BotsController>()
            .AddSingleton<ActorProtocolHandler>()
            .AddHostedService<ActorControlService>();
    }

    private IIpAddressResolver CreateIpResolver(IServiceProvider serviceProvider, string[] args)
    {
        (IpResolverType IpResolver, string? IpResolverParameter)? settings = default;
        if (_systemConfiguration is not null)
        {
            settings = (_systemConfiguration.IpResolver, _systemConfiguration.IpResolverParameter);
        }

        return IpAddressResolverFactory.CreateIpResolver(args, settings, serviceProvider.GetService<ILoggerFactory>()!);
    }

    private ICollection<PlugInConfiguration> PlugInConfigurationsFactory(IServiceProvider serviceProvider)
    {
        var persistenceContextProvider = serviceProvider.GetService<IPersistenceContextProvider>() ?? throw new Exception($"{nameof(IPersistenceContextProvider)} not registered.");
        using var context = persistenceContextProvider.CreateNewTypedContext(typeof(PlugInConfiguration), false);

        var configs = context.GetAsync<PlugInConfiguration>().AsTask().WaitAndUnwrapException().ToList();

        var gameConfigurationSource = new GameConfigurationDataSource(
            serviceProvider.GetService<ILogger<GameConfigurationDataSource>>()!,
            persistenceContextProvider);
        var referenceHandler = new ByDataSourceReferenceHandler(gameConfigurationSource);

        // We check if we miss any plugin configurations in the database. If we do, we try to add them.
        var pluginManager = new PlugInManager(null, serviceProvider.GetService<ILoggerFactory>()!, serviceProvider, referenceHandler);
        pluginManager.DiscoverAndRegisterPlugIns();

        var knownPlugInTypes = pluginManager.KnownPlugInTypes.ToDictionary(t => t.GUID, t => t);

        using var notificationSuspension = context.SuspendChangeNotifications();
        var typesWithMissingCustomConfigs = configs
            .Where(c => string.IsNullOrWhiteSpace(c.CustomConfiguration) && knownPlugInTypes.ContainsKey(c.TypeId))
            .ToList();
        if (typesWithMissingCustomConfigs.Any())
        {
            var gameConfiguration = ((IDataSource<GameConfiguration>)gameConfigurationSource).GetOwnerAsync().AsTask().WaitAndUnwrapException();
            typesWithMissingCustomConfigs.ForEach(c => this.CreateDefaultPlugInConfiguration(knownPlugInTypes[c.TypeId], c, gameConfiguration, referenceHandler));
            _ = context.SaveChangesAsync().AsTask().WaitAndUnwrapException();
        }

        var typesWithMissingConfigs = pluginManager.KnownPlugInTypes.Where(t => configs.All(c => c.TypeId != t.GUID)).ToList();
        if (!typesWithMissingConfigs.Any())
        {
            return configs;
        }

        configs.AddRange(this.CreateMissingPlugInConfigurations(typesWithMissingConfigs, persistenceContextProvider, referenceHandler));
        _ = context.SaveChangesAsync().AsTask().WaitAndUnwrapException();
        return configs;
    }

    private async ValueTask OnDatabaseInitializedAsync(IServiceProvider services)
    {
        await this.DiscardStaleConfigurationAsync(services).ConfigureAwait(false);

        try
        {
            if (services.GetService<PlugInManager>() is not { } plugInManager
                || services.GetService<IPersistenceContextProvider>() is not { } persistenceContextProvider)
            {
                return;
            }

            var configurations = await this.LoadPlugInConfigurationsAsync(plugInManager, persistenceContextProvider).ConfigureAwait(false);
            plugInManager.ReadConfigurations(configurations);

            if (services.GetService<ICollection<PlugInConfiguration>>() is { } registeredConfigurations)
            {
                // The registered collection was created before the data initialization
                // and would keep the outdated (or empty) configurations otherwise.
                registeredConfigurations.Clear();
                configurations.ForEach(registeredConfigurations.Add);
            }

            this._logger.Information("Applied {count} plugin configurations after the database initialization.", configurations.Count);
        }
        catch (Exception ex)
        {
            this._logger.Error(ex, "Error when applying the plugin configurations after the database initialization.");
        }
    }

    private async ValueTask DiscardStaleConfigurationAsync(IServiceProvider services)
    {
        try
        {
            // The shared data source still holds entities of the dropped database; reload them on next access.
            if (services.GetService<IDataSource<GameConfiguration>>() is { } dataSource)
            {
                await dataSource.ForceDiscardChangesAsync().ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            this._logger.Error(ex, "Error when discarding the stale game configuration after the database initialization.");
        }
    }

    private async ValueTask<List<PlugInConfiguration>> LoadPlugInConfigurationsAsync(PlugInManager plugInManager, IPersistenceContextProvider persistenceContextProvider)
    {
        if (plugInManager.CustomConfigReferenceHandler is ByDataSourceReferenceHandler referenceHandler)
        {
            // The data source of the reference handler was loaded (or not) before the data
            // initialization. Without reloading it, the references within the custom plugin
            // configurations would be resolved on the previous - now deleted - game configuration.
            var dataSource = referenceHandler.DataSource;
            await dataSource.ForceDiscardChangesAsync().ConfigureAwait(false);
            var gameConfiguration = await dataSource.GetOwnerAsync().ConfigureAwait(false);

            // The configurations of the data source are used, so that they stay alive
            // as long as the reference handler does.
            return gameConfiguration.PlugInConfigurations.ToList();
        }

        using var context = persistenceContextProvider.CreateNewTypedContext(typeof(PlugInConfiguration), false);
        return (await context.GetAsync<PlugInConfiguration>().ConfigureAwait(false)).ToList();
    }

    private IEnumerable<PlugInConfiguration> CreateMissingPlugInConfigurations(IEnumerable<Type> plugInTypes, IPersistenceContextProvider persistenceContextProvider, ReferenceHandler referenceHandler)
    {
        GameConfiguration? gameConfiguration;

        using (var context = persistenceContextProvider.CreateNewContext())
        {
            gameConfiguration = context.GetAsync<GameConfiguration>().AsTask().WaitAndUnwrapException().FirstOrDefault();
        }

        if (gameConfiguration is null)
        {
            // The database is not initialized yet - the plugin configurations are created
            // together with the game configuration.
            this._logger.Warning("No game configuration found in the database, so the missing plugin configurations can't be created yet.");
            yield break;
        }

        using var saveContext = persistenceContextProvider.CreateNewContext(gameConfiguration);
        saveContext.Attach(gameConfiguration);
        foreach (var plugInType in plugInTypes)
        {
            var plugInConfiguration = saveContext.CreateNew<PlugInConfiguration>();
            plugInConfiguration.TypeId = plugInType.GUID;
            plugInConfiguration.IsActive = !plugInType.IsAssignableTo(typeof(IDisabledByDefault));
            gameConfiguration.PlugInConfigurations.Add(plugInConfiguration);
            this.CreateDefaultPlugInConfiguration(plugInType, plugInConfiguration, gameConfiguration, referenceHandler);

            this._logger.Information("Created missing plugin configuration for plugin type {plugInType}", plugInType);
            yield return plugInConfiguration;
        }

        using var notificationSuspension = saveContext.SuspendChangeNotifications();
        _ = saveContext.SaveChangesAsync().AsTask().WaitAndUnwrapException();
    }

    private void CreateDefaultPlugInConfiguration(Type plugInType, PlugInConfiguration plugInConfiguration, GameConfiguration gameConfiguration, ReferenceHandler referenceHandler)
    {
        try
        {
            if (this._plugInConfigurationDefaults.CreateDefaultConfiguration(plugInType, gameConfiguration) is { } defaultConfig)
            {
                plugInConfiguration.SetConfiguration(defaultConfig, referenceHandler);
            }
        }
        catch (Exception ex)
        {
            this._logger.Warning(ex, "Could not create custom default configuration for plugin type {plugInType}", plugInType);
        }
    }

    private ushort DetermineUshort(string parameterName, string[] args, ushort defaultValue)
    {
        var parameter = args.FirstOrDefault(a => a.StartsWith($"-{parameterName}:", StringComparison.InvariantCultureIgnoreCase));
        if (parameter != null
            && int.TryParse(parameter.Substring(parameter.IndexOf(':') + 1), out int value)
            && value is >= 0 and <= ushort.MaxValue)
        {
            return (ushort)value;
        }

        return defaultValue;
    }

    private bool IsAdminPanelEnabled(string[] args) => this.IsFeatureEnabled("adminpanel", args);

    private bool IsFeatureEnabled(string featureName, string[] args)
    {
        var parameter = args.FirstOrDefault(a => a.StartsWith($"-{featureName}:", StringComparison.InvariantCultureIgnoreCase));
        if (parameter is null)
        {
            return true;
        }

        return parameter.Substring(parameter.IndexOf(':') + 1).StartsWith("enabled", StringComparison.InvariantCultureIgnoreCase);
    }

    private string GetVersionParameter(string[] args)
    {
        var parameter = args.FirstOrDefault(a => a.StartsWith("-version:", StringComparison.InvariantCultureIgnoreCase));
        if (parameter is null)
        {
            return "season6"; // default
        }

        return parameter.Substring(parameter.IndexOf(':') + 1);
    }

    private async Task<IMigratableDatabaseContextProvider> DeterminePersistenceContextProviderAsync(string[] args, ILoggerFactory loggerFactory, IConfigurationChangeListener changeListener, IConfigurationChangePublisher changePublisher)
    {
        var version = this.GetVersionParameter(args);

        IMigratableDatabaseContextProvider contextProvider;
        if (args.Contains("-demo"))
        {
            var inMemoryProvider = new InMemoryPersistenceContextProvider();
            contextProvider = inMemoryProvider;
            await this.InitializeDataAsync(version, loggerFactory, contextProvider).ConfigureAwait(false);
            await ApplyPortOffsetAsync(args, contextProvider).ConfigureAwait(false);
            inMemoryProvider.ChangePublisher = changePublisher;
        }
        else
        {
            contextProvider = await this.PrepareRepositoryProviderAsync(args.Contains("-reinit"), version, loggerFactory, changeListener).ConfigureAwait(false);
        }

        await this.ReadSystemConfigurationAsync(contextProvider).ConfigureAwait(false);

        return contextProvider;
    }

    private async Task<IMigratableDatabaseContextProvider> PrepareRepositoryProviderAsync(bool reinit, string version, ILoggerFactory loggerFactory, IConfigurationChangeListener changeListener)
    {
        var contextProvider = new PersistenceContextProvider(loggerFactory, changeListener);
        if (reinit || !await contextProvider.DatabaseExistsAsync().ConfigureAwait(false))
        {
            // The database can be provisioned externally (e.g. by a Kubernetes operator,
            // infrastructure-as-code, or a managed cloud database), where the connecting role is
            // typically not permitted to create or drop databases. Enabling
            // Database:AssumeExternallyProvisioned keeps the existing database and only builds its
            // schema via migrations, instead of dropping and recreating it. The default (false)
            // preserves the original drop-and-recreate behaviour; an explicit -reinit always recreates.
            var assumeExternallyProvisioned = !reinit
                && this._configuration.GetValue<bool>("Database:AssumeExternallyProvisioned");

            this._logger.Information(assumeExternallyProvisioned
                ? "Building the schema on the externally-provisioned database (no drop/create)..."
                : "The database is getting (re-)initialized...");
            using var update = await contextProvider.ReCreateDatabaseAsync(dropExistingDatabase: !assumeExternallyProvisioned).ConfigureAwait(false);
            await this.InitializeDataAsync(version, loggerFactory, contextProvider).ConfigureAwait(false);
            this._logger.Information("...initialization finished.");

            // The data initialization installs the configuration updates itself.
            return contextProvider;
        }

        if (!await contextProvider.IsDatabaseUpToDateAsync().ConfigureAwait(false))
        {
            if (await ShouldUpdateAutomaticallyAsync(contextProvider).ConfigureAwait(false))
            {
                Console.WriteLine("The database schema needs to be updated before the server can be started. Updating...");
                await contextProvider.ApplyAllPendingUpdatesAsync().ConfigureAwait(false);
                Console.WriteLine("The database schema has been successfully updated.");
            }
            else
            {
                Console.WriteLine("The database schema needs to be updated before the server can be started. Apply update? (y/n)");
                var key = Console.ReadLine()?.ToLowerInvariant();
                if (key == "y")
                {
                    await contextProvider.ApplyAllPendingUpdatesAsync().ConfigureAwait(false);
                    Console.WriteLine("The database schema has been successfully updated.");
                }
                else
                {
                    throw new StartupCancelledException("Cancelled the schema update process, can't start the server.");
                }
            }
        }

        await this.ApplyMandatoryConfigurationUpdatesAsync(contextProvider, loggerFactory).ConfigureAwait(false);
        await this.InstallActivePlugInDataAsync(contextProvider, loggerFactory).ConfigureAwait(false);
        return contextProvider;
    }

    /// <summary>
    /// Applies the pending mandatory configuration updates of an existing database, in the same way as the schema update:
    /// automatically under the same condition, otherwise after asking the user. The game servers may require their data,
    /// and the owner might not apply them on the admin panel before the servers are started.
    /// </summary>
    /// <param name="contextProvider">The context provider of the server.</param>
    /// <param name="loggerFactory">The logger factory.</param>
    /// <exception cref="StartupCancelledException">The user declined the updates.</exception>
    private async Task ApplyMandatoryConfigurationUpdatesAsync(PersistenceContextProvider contextProvider, ILoggerFactory loggerFactory)
    {
        if (!await contextProvider.ConfigurationExistsAsync().ConfigureAwait(false))
        {
            // Without data, there is nothing to update; the data initialization installs the updates itself.
            return;
        }

        // The changes are not published: nothing listens to them yet, and the change listener
        // would require the context provider which is created right now.
        var updateContextProvider = new PersistenceContextProvider(loggerFactory, null);
        var plugInManager = await CreateUpdatePlugInManagerAsync(updateContextProvider, loggerFactory).ConfigureAwait(false);
        var updateService = new DataUpdateService(updateContextProvider, plugInManager);
        var updates = await updateService.DetermineMandatoryUpdatesAsync().ConfigureAwait(false);
        if (updates.Count == 0)
        {
            return;
        }

        Console.WriteLine("The following mandatory configuration updates need to be applied before the server can be started:");
        foreach (var update in updates)
        {
            Console.WriteLine($"  - {update.Name}");
        }

        if (await ShouldUpdateAutomaticallyAsync(contextProvider).ConfigureAwait(false))
        {
            Console.WriteLine("Updating...");
        }
        else
        {
            Console.WriteLine("Apply updates? (y/n)");
            var key = Console.ReadLine()?.ToLowerInvariant();
            if (key != "y")
            {
                throw new StartupCancelledException("Cancelled the configuration update process, can't start the server.");
            }
        }

        await updateService.ApplyUpdatesAsync(updates, new Progress<(Guid CurrentUpdatingKey, bool IsCompleted)>()).ConfigureAwait(false);
        Console.WriteLine("The mandatory configuration updates have been successfully applied.");
    }

    private async Task InstallActivePlugInDataAsync(PersistenceContextProvider contextProvider, ILoggerFactory loggerFactory)
    {
        if (!await contextProvider.ConfigurationExistsAsync().ConfigureAwait(false))
        {
            return;
        }

        // The changes are not published: nothing listens to them yet, and the change listener
        // would require the context provider which is created right now.
        var dataContextProvider = new PersistenceContextProvider(loggerFactory, null);
        using var context = dataContextProvider.CreateNewContext();
        var configuration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).FirstOrDefault();
        var serviceLogger = loggerFactory.CreateLogger<PlugInDataService>();
        var discovery = PlugInDataSourceDiscovery.DiscoverWithReport(
            configuration?.PlugInConfigurations,
            (exception, assemblyName) => serviceLogger.LogWarning(exception, "Could not load external plug-in assembly {AssemblyName}.", assemblyName));
        var service = new PlugInDataService(
            dataContextProvider,
            discovery.DataSources,
            serviceLogger,
            this._plugInConfigurationDefaults,
            failedExternalAssemblies: discovery.FailedExternalAssemblies);
        var installed = await service.InstallActiveAsync().ConfigureAwait(false);
        foreach (var plugInId in installed)
        {
            loggerFactory.CreateLogger<Program>().LogInformation("Installed the data of plug-in {PlugInId}.", plugInId);
        }
    }

    private async Task ReadSystemConfigurationAsync(IPersistenceContextProvider persistenceContextProvider)
    {
        using var context = persistenceContextProvider.CreateNewTypedContext(typeof(SystemConfiguration), false);
        var config = (await context.GetAsync<SystemConfiguration>().ConfigureAwait(false)).FirstOrDefault();
        if (config != null)
        {
            _systemConfiguration = config;
        }

        ServerTimeZone = this.ResolveServerTimeZone(_systemConfiguration?.TimeZoneId);
    }

    private TimeZoneInfo ResolveServerTimeZone(string? timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId))
        {
            return TimeZoneInfo.Utc;
        }

        try
        {
            // FindSystemTimeZoneById accepts both IANA and Windows ids on all platforms since .NET 6 (ICU).
            return TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            this._logger.Warning(ex, "Could not resolve configured server time zone '{TimeZoneId}'. Falling back to UTC.", timeZoneId);
            return TimeZoneInfo.Utc;
        }
    }

    private async Task InitializeDataAsync(string version, ILoggerFactory loggerFactory, IPersistenceContextProvider contextProvider)
    {
        var serviceContainer = new ServiceContainer();
        serviceContainer.AddService(typeof(ILoggerFactory), loggerFactory);
        serviceContainer.AddService(typeof(IPersistenceContextProvider), contextProvider);

        var referenceHandler = new ByDataSourceReferenceHandler(
            new GameConfigurationDataSource(serviceContainer.GetService<ILogger<GameConfigurationDataSource>>()!, contextProvider));

        var plugInManager = new PlugInManager(null, loggerFactory, serviceContainer, referenceHandler);
        plugInManager.DiscoverAndRegisterPlugInsOf<IDataInitializationPlugIn>();
        var initialization = plugInManager.GetStrategy<IDataInitializationPlugIn>(version) ?? throw new Exception("Data initialization plugin not found");
        await initialization.CreateInitialDataAsync(3, true).ConfigureAwait(false);
    }
}
