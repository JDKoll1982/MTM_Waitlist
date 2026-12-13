using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MTM_Waitlist.Mock.Contracts;
using MTM_Waitlist.Mock.Service.Api;
using MTM_Waitlist.Mock.Service.Contracts;
using MTM_Waitlist.Mock.Service.Models;
using MTM_Waitlist.Mock.Services;
namespace MTM_Waitlist.Mock.Service.Services;

/// <summary>
/// The service's composition root: builds the container every engine in the tray app resolves from.
/// </summary>
/// <remarks>
/// <para>
/// Two rules shape this wiring. First, <b>the cache connection is resolved, never configured</b>:
/// <see cref="MySqlConnectionStringResolver"/> reads the same environment variables the application uses,
/// so no credential is duplicated into the service's settings file (FR-026). Second,
/// <b><c>RestoreService</c> is registered independently of the API host</b>, so the network surface can
/// start with restore absent and there is no code path from an HTTP request to a database restore
/// (FR-023, <c>contracts/mock-service-http-api.md</c> §5).
/// </para>
/// <para>
/// Startup validation is deliberately not fatal: a shape whose artifacts are missing is excluded and
/// reported while the remaining shapes still refresh (FR-020).
/// </para>
/// </remarks>
public sealed class ServiceHostBuilder
{
    /// <summary>Directory name under the service's app-data root that holds backups and settings.</summary>
    public const string AppDataDirectoryName = ServicePaths.AppDataDirectoryName;

    private readonly IServiceCollection _services = new ServiceCollection();

    /// <summary>
    /// Whether the engines were told to skip the work this host cannot do. Set by <see cref="Build"/>.
    /// </summary>
    private bool _gateOnHostCapabilities;

    private ServiceConfigurationStore? _configurationStoreInstance;

    private Models.ServiceConfiguration _loadedConfiguration =
        Models.ServiceConfiguration.CreateDefault(AppDataDirectoryName);

    private ServiceHostBuilder(string appDataRoot, string contentRoot)
    {
        AppDataRoot = appDataRoot;
        ContentRoot = contentRoot;
    }

    /// <summary>The service's own app-data folder (settings, run records, backups).</summary>
    public string AppDataRoot { get; }

    /// <summary>Root the Visual queue scripts resolve against.</summary>
    public string ContentRoot { get; }

    /// <summary>
    /// The configuration store created by <see cref="LoadConfigurationAsync"/>, available so the host can
    /// reconcile auto-start against it before the container is built (FR-007).
    /// </summary>
    public ServiceConfigurationStore? ConfigurationStore => _configurationStoreInstance;

    /// <summary>
    /// Creates a builder over the given roots.
    /// </summary>
    /// <param name="appDataRoot">Service app-data root; defaults to <see cref="ServicePaths.DefaultAppDataRoot"/>.</param>
    /// <param name="contentRoot">Script content root; defaults to the running executable's folder.</param>
    public static ServiceHostBuilder Create(string? appDataRoot = null, string? contentRoot = null) =>
        new(
            string.IsNullOrWhiteSpace(appDataRoot) ? ServicePaths.DefaultAppDataRoot : appDataRoot,
            string.IsNullOrWhiteSpace(contentRoot) ? AppContext.BaseDirectory : contentRoot);

    /// <summary>
    /// Registers the configuration store and loads it, so later registrations can read the settings.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The loaded configuration.</returns>
    public async Task<Models.ServiceConfiguration> LoadConfigurationAsync(CancellationToken cancellationToken = default)
    {
        var store = new ServiceConfigurationStore(AppDataRoot);
        var configuration = await store.LoadAsync(cancellationToken).ConfigureAwait(false);

        _configurationStoreInstance = store;
        _services.AddSingleton(store);
        _services.AddSingleton(configuration);

        return configuration;
    }

    /// <summary>
    /// Builds the container.
    /// </summary>
    /// <param name="configuration">The loaded configuration.</param>
    /// <param name="loggerFactory">
    /// Optional logger factory. Supplying one keeps the service's log destination under the host's
    /// control; when omitted a minimal console/debug factory is used.
    /// </param>
    /// <param name="autoStartState">
    /// The startup auto-start reconciliation result, when the host has already reconciled it. Registered
    /// only when present so the status payload can report a mismatch (FR-007).
    /// </param>
    /// <param name="gateOnHostCapabilities">
    /// Whether the refresh loop, the backup schedule, restore and the API should consult
    /// <see cref="Contracts.IServiceCapabilityGate"/> and skip work this machine cannot do — refresh when Infor
    /// Visual is unreachable, and one store's backup and restore when that store's database is. The service's
    /// own startup passes <see langword="true"/>; the default is <see langword="false"/> so a test of an
    /// engine, a loop or an endpoint does not depend on what the machine running it can reach.
    /// </param>
    public ServiceProvider Build(
        Models.ServiceConfiguration configuration,
        ILoggerFactory? loggerFactory = null,
        AutoStartReconciliation? autoStartState = null,
        bool gateOnHostCapabilities = false)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        _loadedConfiguration = configuration;
        _gateOnHostCapabilities = gateOnHostCapabilities;

        // The durable sink: without it the container's log messages reach nothing an operator can read on
        // the host, which is what made a service that never refreshed undiscoverable (T148(c)).
        _services.AddLogging(builder =>
        {
            builder.SetMinimumLevel(LogLevel.Information);
            builder.AddProvider(new ServiceFileLoggerProvider());
        });
        _services.AddSingleton<TimeProvider>(TimeProvider.System);

        if (loggerFactory is not null)
        {
            _services.AddSingleton(loggerFactory);
        }

        if (autoStartState is not null)
        {
            _services.AddSingleton(autoStartState);
        }

        RegisterVisualReadPlumbing(configuration);
        RegisterRefreshPipeline(configuration);
        RegisterBackupPipeline(configuration);
        RegisterServiceApi();

        return _services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true
        });
    }

    /// <summary>
    /// Registers the shared live-read plumbing owned by <c>MTM_Waitlist.Mock</c>, so the service and the
    /// in-app fallback read Infor Visual through exactly one implementation.
    /// </summary>
    /// <param name="configuration">The service configuration.</param>
    private void RegisterVisualReadPlumbing(Models.ServiceConfiguration configuration)
    {
        var visualConfiguration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["InforVisualDatabaseOptions:Server"] = configuration.VisualSource.Server,
                ["InforVisualDatabaseOptions:Database"] = configuration.VisualSource.Database,
                ["InforVisualDatabaseOptions:User"] = configuration.VisualSource.UserId,
                ["InforVisualDatabaseOptions:ConnectionTimeoutSeconds"] =
                    configuration.VisualSource.ConnectionTimeoutSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture)
            })
            .Build();

        _services.AddSingleton<IConfiguration>(visualConfiguration);
        _services.AddSingleton<IInforVisualScriptStore>(_ => new InforVisualScriptStore(ContentRoot));
        _services.AddSingleton<IVisualConnectionStringProvider>(_ => new VisualConnectionStringProvider(visualConfiguration));
        _services.AddSingleton<IVisualConnectivityProbe, VisualConnectivityProbe>();
        _services.AddSingleton<IVisualQueryExecutor, VisualQueryExecutor>();
    }

    /// <summary>
    /// Registers the catalog, payload source, mirror writer, refresh engine, and run-record store.
    /// </summary>
    /// <param name="configuration">The service configuration.</param>
    private void RegisterRefreshPipeline(Models.ServiceConfiguration configuration)
    {
        var resolver = new MySqlConnectionStringResolver(configuration.MySqlConnection);
        _services.AddSingleton(resolver);

        _services.AddSingleton<IVisualShapeMetadataReader>(_ =>
            new VisualShapeMetadataReader(ResolveCacheConnection(resolver)));

        _services.AddSingleton<RefreshShapeCatalogProvider>(_ =>
            new RefreshShapeCatalogProvider(
                new VisualShapeMetadataReader(ResolveCacheConnection(resolver)),
                catalog: null,
                contentRoot: ContentRoot));

        _services.AddSingleton<IVisualShapePayloadSource, VisualShapePayloadSource>();

        // What this host can reach: the probe resolves each store the same way every other path does, and the
        // gate combines it with Infor Visual into one cached verdict the engines and the API share.
        _services.AddSingleton<IMySqlStoreConnectivityProbe, MySqlStoreConnectivityProbe>();
        _services.AddSingleton<IServiceCapabilityGate, ServiceCapabilityProbe>();

        _services.AddSingleton<IMockMirrorRefreshWriter>(_ =>
            new MockMirrorRefreshWriter(ResolveCacheConnection(resolver)));

        _services.AddSingleton(_ => new RefreshRunRecordStore(AppDataRoot));

        // The append-only history the reliability criteria are measured against. It sits beside the run-record
        // store for the same reason that store sits on disk: a restore replaces a whole MySQL store, so history
        // kept inside one would be rewound by the operation it has to describe (T230).
        _services.AddSingleton(provider => new RunHistoryStore(
            AppDataRoot,
            provider.GetRequiredService<ILogger<RunHistoryStore>>()));

        _services.AddSingleton(provider => new RefreshEngine(
            provider.GetRequiredService<RefreshShapeCatalogProvider>(),
            provider.GetRequiredService<IVisualShapePayloadSource>(),
            provider.GetRequiredService<IMockMirrorRefreshWriter>(),
            provider.GetRequiredService<ILogger<RefreshEngine>>(),
            refreshInterval: configuration.RefreshInterval,
            capabilityGate: ResolveCapabilityGate(provider)));

        // Resolving this is what subscribes the store to the engine's completed runs, so per-item last-run
        // status is actually recorded (FR-013). It is a singleton for the service's lifetime.
        _services.AddSingleton(provider => new RefreshRunRecordRecorder(
            provider.GetRequiredService<RefreshEngine>(),
            provider.GetRequiredService<RefreshRunRecordStore>(),
            provider.GetRequiredService<RunHistoryStore>(),
            provider.GetRequiredService<ILogger<RefreshRunRecordRecorder>>()));
    }

    /// <summary>
    /// Resolves the capability gate when this host asked to gate on its capabilities, otherwise nothing.
    /// </summary>
    private IServiceCapabilityGate? ResolveCapabilityGate(IServiceProvider provider) =>
        _gateOnHostCapabilities ? provider.GetRequiredService<IServiceCapabilityGate>() : null;

    /// <summary>
    /// Reads the configuration currently in force, so a settings save applies without a restart.
    /// </summary>
    /// <returns>The live configuration, or the loaded one when no store instance is attached yet.</returns>
    private Models.ServiceConfiguration GetLiveConfiguration() =>
        _configurationStoreInstance?.Current ?? _loadedConfiguration;

    /// <summary>
    /// Resolves the cache connection, or an empty string when none is configured.
    /// </summary>
    /// <remarks>
    /// An unconfigured cache is <b>not</b> a startup failure. The service must come up with its tray and
    /// settings surface so an operator can point it at MySQL; the condition is then reported by whichever
    /// operation needs the cache (startup validation marks every shape invalid with the reason, a refresh
    /// records a failure, and the status payload reports freshness as unknown). Throwing here instead would
    /// take the process down before any UI existed and leave no in-product way to configure it (FR-012).
    /// </remarks>
    private static string ResolveCacheConnection(MySqlConnectionStringResolver resolver) =>
        resolver.ResolveMockCache() ?? string.Empty;

    /// <summary>
    /// Registers the artifact store, backup engine, scheduler, and the host-only restore service.
    /// </summary>
    /// <param name="configuration">The service configuration.</param>
    /// <remarks>
    /// <see cref="RestoreService"/> is registered here but never resolved by the API host: restore is a
    /// local UI action on the database host, and the two registrations are independent by design so the
    /// network surface can run without it (FR-023).
    /// </remarks>
    private void RegisterBackupPipeline(Models.ServiceConfiguration configuration)
    {
        Func<Models.ServiceConfiguration> configurationAccessor = GetLiveConfiguration;

        _services.AddSingleton<BackupArtifactStore>(_ => new BackupArtifactStore(AppDataRoot));

        _services.AddSingleton(provider => new BackupEngine(
            provider.GetRequiredService<BackupArtifactStore>(),
            provider.GetRequiredService<RunHistoryStore>(),
            provider.GetRequiredService<MySqlConnectionStringResolver>(),
            configurationAccessor,
            provider.GetRequiredService<ILogger<BackupEngine>>()));

        _services.AddSingleton(provider => new BackupScheduler(
            provider.GetRequiredService<BackupEngine>(),
            configurationAccessor,
            provider.GetRequiredService<ILogger<BackupScheduler>>(),
            capabilityGate: ResolveCapabilityGate(provider)));

        _services.AddSingleton(provider => new RestoreService(
            provider.GetRequiredService<BackupEngine>(),
            provider.GetRequiredService<BackupArtifactStore>(),
            provider.GetRequiredService<MySqlConnectionStringResolver>(),
            configurationAccessor,
            provider.GetRequiredService<ILogger<RestoreService>>(),
            capabilityGate: ResolveCapabilityGate(provider)));
    }

    /// <summary>
    /// Registers the freshness reader, the operations facade, and the API host.
    /// </summary>
    /// <remarks>
    /// The API authorizes a caller by resolving the asserted user's application role, so the resolver is
    /// built here over the same resolved <c>mtm_waitlist</c> connection the cache and backups use: the
    /// service stores no second copy of the store's host or login, and no credential exists to rotate or
    /// distribute (T147).
    /// </remarks>
    private void RegisterServiceApi()
    {
        _services.AddSingleton<IVisualShapeFreshnessReader>(provider =>
            new VisualShapeFreshnessReader(ResolveCacheConnection(provider.GetRequiredService<MySqlConnectionStringResolver>())));
        // Resolved lazily so a settings save that points the service at another MySQL host takes effect
        // without a redeploy: the resolver reads the live configuration when the API first authorizes.
        _services.AddSingleton<IServiceOperatorRoleResolver>(_ => new ServiceOperatorRoleResolver(
            new MySqlConnectionStringResolver(GetLiveConfiguration().MySqlConnection)
                .Resolve(ServiceOperatorRoleResolver.ApplicationStoreDatabaseName)));
        _services.AddSingleton(provider => new ServiceApiOperations(
            provider.GetRequiredService<RefreshEngine>(),
            provider.GetRequiredService<RefreshShapeCatalogProvider>(),
            provider.GetRequiredService<RefreshRunRecordStore>(),
            provider.GetRequiredService<BackupEngine>(),
            provider.GetRequiredService<BackupArtifactStore>(),
            provider.GetRequiredService<IVisualShapeFreshnessReader>(),
            provider.GetRequiredService<IVisualConnectivityProbe>(),
            provider.GetRequiredService<ServiceConfigurationStore>(),
            provider.GetService<AutoStartReconciliation>(),
            capabilityGate: ResolveCapabilityGate(provider)));

        _services.AddSingleton(provider => new ServiceApiHost(
            provider.GetRequiredService<ServiceApiOperations>(),
            provider.GetRequiredService<ServiceConfigurationStore>(),
            provider.GetRequiredService<IServiceOperatorRoleResolver>(),
            provider.GetRequiredService<ILogger<ServiceApiHost>>(),
            VisualQueryEndpoints.IsEnabled(Environment.GetEnvironmentVariable(VisualQueryEndpoints.EnabledEnvironmentVariable))));

        // The settings and status surfaces resolve their view models from this container, so the pages
        // and the API report the same state.
        _services.AddSingleton(provider => new ViewModels.ServiceSettingsViewModel(
            provider.GetRequiredService<ServiceConfigurationStore>(),
            provider.GetRequiredService<BackupEngine>(),
            provider.GetRequiredService<BackupArtifactStore>(),
            provider.GetRequiredService<RestoreService>(),
            capabilityGate: ResolveCapabilityGate(provider)));

        _services.AddSingleton(provider => new ViewModels.ServiceStatusViewModel(
            provider.GetRequiredService<ServiceApiOperations>(),
            provider.GetRequiredService<ServiceConfigurationStore>(),
            provider.GetRequiredService<BackupScheduler>(),
            provider.GetRequiredService<TimeProvider>()));

        // The WIP query surface reads only its own fixtures, so it resolves without the operations facade:
        // opening the page reports what the surface answers and cannot touch the waitlist's cache.
        _services.AddSingleton(provider => new ViewModels.ServiceWipSurfaceViewModel(
            VisualQueryEndpoints.IsEnabled(Environment.GetEnvironmentVariable(VisualQueryEndpoints.EnabledEnvironmentVariable))));
    }
}
