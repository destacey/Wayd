using System.Reflection;
using Mapster;
using Mapster.Utils;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Wayd.Common.Application.StatusWorkflows;
using Wayd.DemandManagement.Domain;
using Wayd.Infrastructure.Attachments;
using Wayd.Infrastructure.Discussions;
using Wayd.Infrastructure.Kpis;
using Wayd.Infrastructure.Metrics;
using Wayd.Infrastructure.Links;
using Wayd.Infrastructure.Following;
using Wayd.Infrastructure.Notifications;
using Wayd.Infrastructure.ConnectorModules;
using Wayd.Infrastructure.Networking;
using Wayd.Infrastructure.DataProtection;
using Wayd.Infrastructure.FeatureManagement;
using Wayd.Infrastructure.Hosting;
using Wayd.Infrastructure.Logging;
using Wayd.Infrastructure.OpenTelemetry;
using Wayd.Infrastructure.Persistence.Context;
using Wayd.Infrastructure.RateLimiting;
using Wayd.Infrastructure.SignalR;
using Wayd.Infrastructure.StatusWorkflows;
using Wayd.Infrastructure.SystemSettings;
using Wayd.Planning.Application.PokerSessions.Interfaces;
using Wayd.Planning.Application.StoryMaps.Interfaces;
using Wayd.ProductManagement.Domain;
using Wayd.ProjectPortfolioManagement.Domain;
using Wayd.Work.Domain;
using Wayd.Common.Application.Mapping;
namespace Wayd.Infrastructure;

public static class ConfigureServices
{
    public static TBuilder AddServiceDefaults<TBuilder>(this TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        builder.AddLoggingDefaults();

        builder.ConfigureOpenTelemetry();

        builder.AddDefaultHealthChecks();

        builder.Services.AddServiceDiscovery();

        builder.Services.ConfigureHttpClientDefaults(http =>
        {
            // The standard handler's 30s per-attempt timeout is too tight for integration calls that pull
            // large datasets (Workday Get_Workers, ADO work-item batches). Validation requires
            // TotalRequestTimeout >= the attempt timeout and CircuitBreaker.SamplingDuration >= twice it,
            // so those rise with it.
            http.AddStandardResilienceHandler(options =>
            {
                options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(90);
                options.TotalRequestTimeout.Timeout = TimeSpan.FromMinutes(5);
                options.CircuitBreaker.SamplingDuration = TimeSpan.FromMinutes(3);
            });

            http.AddServiceDiscovery();
        });

        return builder;
    }

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config, IHostEnvironment environment)
    {
        var assembly = Assembly.GetExecutingAssembly();
        MappingRegistration.Once(assembly, mapping =>
        {
            mapping.Scan(assembly);
            mapping.ScanInheritedTypes(assembly);
        });

        services.AddSingleton(TimeProvider.System);

        services.AddMemoryCache();

        // STATUS WORKFLOW OWNER TYPES — registered before persistence, because resolving a workflow
        // read from the database needs its owner type already known. Each module contributes its own;
        // the engine holds no module's vocabulary. Idempotent, so a second call is harmless.
        ProductWorkflowOwners.Register();
        DemandManagementWorkflowOwners.Register();
        PpmWorkflowOwners.Register();
        WorkWorkflowOwners.Register();

        // Registered by hand rather than by the marker scan: that scan binds each class to its first
        // interface only, so a migrator would be registered as IStatusRecordMigrator or IStatusRecordCounter,
        // never both, and a reassignment or count would silently skip an owner type. Resolved as a
        // collection and selected by OwnerType. StatusRecordMigratorRegistrationTests pins this.
        services.AddScoped<IStatusRecordMigrator, ProductStatusRecordMigrator>();
        services.AddScoped<IStatusRecordMigrator, VersionStatusRecordMigrator>();
        services.AddScoped<IStatusRecordMigrator, ReleaseStatusRecordMigrator>();
        services.AddScoped<IStatusRecordMigrator, ReleasePackageStatusRecordMigrator>();
        services.AddScoped<IStatusRecordMigrator, DeploymentStatusRecordMigrator>();
        services.AddScoped<IStatusRecordMigrator, IncidentStatusRecordMigrator>();
        services.AddScoped<IStatusRecordMigrator, IntakeRequestStatusRecordMigrator>();
        services.AddScoped<IStatusRecordMigrator, ProjectDeliverableStatusRecordMigrator>();

        services.AddScoped<IStatusRecordCounter, ProductStatusRecordMigrator>();
        services.AddScoped<IStatusRecordCounter, VersionStatusRecordMigrator>();
        services.AddScoped<IStatusRecordCounter, ReleaseStatusRecordMigrator>();
        services.AddScoped<IStatusRecordCounter, ReleasePackageStatusRecordMigrator>();
        services.AddScoped<IStatusRecordCounter, DeploymentStatusRecordMigrator>();
        services.AddScoped<IStatusRecordCounter, IncidentStatusRecordMigrator>();
        services.AddScoped<IStatusRecordCounter, IntakeRequestStatusRecordMigrator>();
        services.AddScoped<IStatusRecordCounter, ProjectDeliverableStatusRecordMigrator>();

        // Owner types with record types move records by type and scope, for scheme changes.
        services.AddScoped<IRecordTypeStatusMigrator, WorkItemStatusRecordMigrator>();

        services.AddFollowing();
        services.AddDiscussions();
        services.AddAttachments();
        services.AddMetricCatalogue();
        services.AddKpis();
        services.AddLinks();
        services.AddNotifications();

        // Data protection (at-rest secret encryption) must initialize before
        // persistence so the EF model can pick up the protector via SecretProtectorAccessor.
        services.AddDataProtectionForSecrets(config, environment);

        // Read by the identity provider, OAuth client and Workday HTTP clients.
        services.AddOptions<OutboundProxyOptions>()
            .BindConfiguration(OutboundProxyOptions.SectionName)
            .Validate(o => o.IsValid(), $"{OutboundProxyOptions.SectionName}:{nameof(OutboundProxyOptions.Address)} must be an absolute http or https URL without credentials.")
            .ValidateOnStart();

        // CONNECTOR MODULES — one self-contained registration per connector (keyed sources,
        // descriptor builders, init probes, HTTP clients), discovered from this assembly. Adding
        // a connector means adding a module class in ConnectorModules/, not editing this method.
        // (IWorkItemSourceFactory / IEmployeeSourceFactory are auto-registered via the
        // IScopedService marker scan.)
        services.AddConnectorModules();

        // SIGNALR
        var signalRBuilder = services.AddSignalR();
        var signalRConnectionString = config.GetValue<string>("Azure:SignalR:ConnectionString");
        if (!string.IsNullOrWhiteSpace(signalRConnectionString))
        {
            signalRBuilder.AddAzureSignalR(options =>
            {
                // Azure SignalR Service caps its access token at 4 KB; negotiate fails with
                // HTTP 413 "AccessToken must not be longer than 4K" beyond that. The SDK
                // copies every claim from the negotiating user into that token by default,
                // and the Wayd JWT carries one claim per permission — enough to blow the cap
                // on a real permission set. Hub authorization resolves permissions from the
                // database (PermissionAuthorizationHandler → IUserService), not from claims,
                // so the permission claims can be dropped from the service token. Everything
                // else (NameIdentifier, name/surname, email, EmployeeId, loginProvider) stays.
                // The SDK applies this to the token a connection's authentication refresh issues too.
                options.ClaimsProvider = context => context.User.Claims
                    .Where(c => c.Type != ApplicationClaims.Permission);
            });
        }
        services.AddScoped<IPokerSessionNotifier, PlanningPokerNotifier>();
        services.AddScoped<IStoryMapNotifier, StoryMapNotifier>();
        services.AddScoped<IRealtimeAccessRevoker, RealtimeAccessRevoker>();
        services.TryAddSingleton(TimeProvider.System);
        services.AddHostedService<ElevationExpiryWatcher>();

        // Read on first resolution rather than here, so a test host's configuration overrides reach it.
        services.AddSingleton(sp => PublicUrl.From(sp.GetRequiredService<IConfiguration>()));
        services.AddSingleton(sp => WebClientUrl.From(sp.GetRequiredService<IConfiguration>()));

        return services
            .AddAuth(config, environment)
            .AddBackgroundJobs(config)
            .AddCorsPolicy(config)
            .AddRateLimiting(config)
            .AddUserActivityTracking()
            .AddExceptionMiddleware()
            .AddWaydFeatureManagement()
            .AddSystemSettings()
            .AddOpenApiDocumentation()
            .AddPersistence(config)
            .AddRequestLogging(config)
            .AddRouting(options => options.LowercaseUrls = true)
            .AddServices();
    }

    private static TBuilder AddDefaultHealthChecks<TBuilder>(this TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        builder.Services.AddHealthChecks()
            // Liveness: answers whenever the process is responsive.
            .AddCheck("self", () => HealthCheckResult.Healthy(), ["live"])
            // Readiness only, so deliberately not tagged "live": a database outage should take the API out
            // of rotation, not have it restarted into the same outage.
            .AddDbContextCheck<WaydDbContext>("database");

        return builder;
    }

    public static async Task InitializeDatabases(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();

        await scope.ServiceProvider.GetRequiredService<IDatabaseInitializer>()
            .InitializeDatabase(cancellationToken);
    }

    /// <summary>
    /// Must be called after <see cref="InitializeDatabases"/>. When no users exist and no setup token is configured,
    /// issues and logs one unless a valid one is already stored; once a user exists, removes any stored token.
    /// </summary>
    public static async Task RunBootstrapCheck(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<Wayd.Infrastructure.Auth.Bootstrap.BootstrapTokenService>()
            .PrepareFirstRunSetup(cancellationToken);
    }

    public static IApplicationBuilder UseInfrastructure(this IApplicationBuilder builder, IConfiguration config) =>
        builder
            .UseStaticFiles()
            .UseSecurityHeaders(config)
            .UseExceptionMiddleware()
            // TODO: add a config setting that enables UseHttpsRedirection for hosts not behind a TLS-terminating proxy.
            .UseRouting()
            .UseCorsPolicy()
            .UseAuthentication()
            .UseAuthorization()
            .UseRateLimiting()
            .UseUserActivityTracking()
            .UseRequestLogging(config); // TODO: log 403s, which authorization ends before this runs; above UseRouting it would lose the user.



    public static WebApplication MapDefaultEndpoints(this WebApplication app)
    {
        app.MapControllers().RequireAuthorization().LimitImportSubmissions();
        app.MapHub<PlanningPokerHub>($"{ServiceEndpoints.HubsPathPrefix}/planning-poker", PresenceHub.ConfigureConnections);
        app.MapHub<StoryMapHub>($"{ServiceEndpoints.HubsPathPrefix}/story-maps", PresenceHub.ConfigureConnections);

        if (app.Environment.IsDevelopment())
        {
            // All health checks must pass for app to be considered ready to accept traffic after starting
            app.MapHealthChecks(ServiceEndpoints.HealthEndpointPath);
        }
        else
        {
            app.MapHealthChecks(ServiceEndpoints.HealthEndpointPath).RequireAuthorization();
        }

        // Only health checks tagged with the "live" tag must pass for app to be considered alive
        app.MapHealthChecks(ServiceEndpoints.AlivenessEndpointPath, new HealthCheckOptions
        {
            Predicate = r => r.Tags.Contains("live")
        });

        app.MapGet(ServiceEndpoints.StartupEndpointPath, () => Results.Ok());

        app.MapOpenApiDocument();

        return app;
    }
}
