using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Wayd.Common.Application.BusinessOrganizations;
using Wayd.Common.Application.BusinessOrganizations.Ownership;
using Wayd.Common.Application.FeatureManagement;
using Wayd.Links;
using Wayd.Organization.Application.Teams;
using Wayd.Organization.Domain;
using Wayd.Planning.Application.Persistence;
using Wayd.ProductManagement.Application;
using Wayd.ProductManagement.Application.IncidentSeveritySets;
using Wayd.ProjectPortfolioManagement.Application;
using Wayd.StrategicManagement.Application;
using Wayd.DemandManagement.Application;
using Wayd.Work.Application.Persistence;
using Wolverine.EntityFrameworkCore;
using Serilog;

namespace Wayd.Infrastructure.Persistence;

internal static class ConfigureServices
{
    private static readonly ILogger _logger = Log.ForContext(typeof(ConfigureServices));

    /// <summary>
    /// Dedicated schema for Wolverine's durable inbox/outbox envelope tables. Deliberately NOT
    /// <c>dbo</c>: these tables are provisioned by Weasel at startup (parallel to our EF migrations),
    /// so isolating them keeps them out of the application schema and out of our migration history.
    /// Shared with <see cref="Messaging.WolverineConfiguration"/>, which points
    /// <c>PersistMessagesWithSqlServer</c> at the same schema.
    /// </summary>
    internal const string WolverineSchemaName = "wolverine";

    internal static IServiceCollection AddPersistence(this IServiceCollection services, IConfiguration config)
    {
        // TODO: there must be a cleaner way to do IOptions validation...
        var databaseSettings = config.GetSection(nameof(DatabaseSettings)).Get<DatabaseSettings>();
        if (databaseSettings is null)
            throw new InvalidOperationException("DatabaseSettings is not configured.");

        string? rootConnectionString = databaseSettings.ConnectionString;
        if (string.IsNullOrWhiteSpace(rootConnectionString))
            throw new InvalidOperationException("DB ConnectionString is not configured.");

        string? dbProvider = databaseSettings.DBProvider;
        if (string.IsNullOrWhiteSpace(dbProvider))
            throw new InvalidOperationException("DB Provider is not configured.");

        _logger.Information($"Current DB Provider : {dbProvider}");

        services.Configure<DatabaseSettings>(config.GetSection(nameof(DatabaseSettings)));

        // Registered WITH Wolverine's EF Core integration rather than a plain AddDbContext: the persistence half
        // of the durable transactional outbox (the messaging half is in WolverineConfiguration). It makes the
        // envelope tables known to the EF model and registers IDbContextOutbox, through which BaseDbContext
        // enlists durable events in the save's transaction. The context stays Scoped; only DbContextOptions
        // becomes Singleton, which is safe because UseDatabase closes over config strings only.
        services.AddDbContextWithWolverineIntegration<WaydDbContext>(
            m => m.UseDatabase(dbProvider, rootConnectionString),
            wolverineDatabaseSchema: WolverineSchemaName);

        return services
            .AddDomainDbContexts()

            .AddTransient<IDatabaseInitializer, DatabaseInitializer>()
            .AddTransient<ApplicationDbInitializer>()
            .AddTransient<ApplicationDbSeeder>()
            .AddTransient<ConnectionSecretBackfill>()
            .AddTransient<ExternalSystemBackfill>()
            .AddHostedService<ExternalSystemBackfillService>()
            .AddServices(typeof(ICustomSeeder), ServiceLifetime.Transient)
            .AddTransient<CustomSeederRunner>()

            .AddTransient<IConnectionStringSecurer, ConnectionStringSecurer>()
            .AddTransient<IConnectionStringValidator, ConnectionStringValidator>();
    }

    internal static DbContextOptionsBuilder UseDatabase(
        this DbContextOptionsBuilder builder, string dbProvider, string connectionString, int? commandTimeoutSeconds = null)
    {
        switch (dbProvider.ToLowerInvariant())
        {
            case DbProviderKeys.SqlServer:
                return builder.UseSqlServer(connectionString, options =>
                {
                    options.MigrationsAssembly("Wayd.Infrastructure.Migrators.MSSQL");
                    options.UseNodaTime();

                    if (commandTimeoutSeconds is { } seconds)
                        options.CommandTimeout(seconds);
                });

            default:
                throw new InvalidOperationException($"DB Provider {dbProvider} is not supported.");
        }
    }

    /// <summary>
    /// Points every module's interface at the one <see cref="WaydDbContext"/> in the scope.
    /// </summary>
    /// <remarks>
    /// A factory rather than <c>AddScoped&lt;IModuleDbContext, WaydDbContext&gt;()</c>, which reads as an
    /// alias but is not one: each of those is its own service descriptor, so every interface would hand out a
    /// separate context with a separate change tracker, and a save through one would drop what was added
    /// through another (an import runner saving through <c>IImportDbContext</c> would persist none of the
    /// records its definition added).
    /// <para>
    /// Each of these is also allow-listed for service location in <c>WolverineConfiguration</c>. Both halves
    /// are required: without the allow-list, codegen inline-constructs a private context per interface and
    /// never consults the container.
    /// </para>
    /// </remarks>
    private static IServiceCollection AddDomainDbContexts(this IServiceCollection services)
    {
        services.AddScoped<IWaydDbContext>(sp => sp.GetRequiredService<WaydDbContext>());
        services.AddScoped<IAppIntegrationDbContext>(sp => sp.GetRequiredService<WaydDbContext>());
        services.AddScoped<IBusinessOrganizationsDbContext>(sp => sp.GetRequiredService<WaydDbContext>());
        services.AddScoped<IDemandManagementDbContext>(sp => sp.GetRequiredService<WaydDbContext>());
        services.AddScoped<IFeatureManagementDbContext>(sp => sp.GetRequiredService<WaydDbContext>());
        services.AddScoped<IImportDbContext>(sp => sp.GetRequiredService<WaydDbContext>());
        services.AddScoped<ILinksDbContext>(sp => sp.GetRequiredService<WaydDbContext>());
        services.AddScoped<IOrganizationDbContext>(sp => sp.GetRequiredService<WaydDbContext>());
        services.AddScoped<IPlanningDbContext>(sp => sp.GetRequiredService<WaydDbContext>());
        services.AddScoped<IProductManagementDbContext>(sp => sp.GetRequiredService<WaydDbContext>());
        services.AddScoped<IStatusWorkflowDbContext>(sp => sp.GetRequiredService<WaydDbContext>());
        services.AddScoped<INotificationsDbContext>(sp => sp.GetRequiredService<WaydDbContext>());
        services.AddScoped<IDiscussionsDbContext>(sp => sp.GetRequiredService<WaydDbContext>());
        services.AddScoped<IAttachmentsDbContext>(sp => sp.GetRequiredService<WaydDbContext>());
        services.AddScoped<IKpisDbContext>(sp => sp.GetRequiredService<WaydDbContext>());
        services.AddScoped<IActivityLogDbContext>(sp => sp.GetRequiredService<WaydDbContext>());
        services.AddScoped<IProjectPortfolioManagementDbContext>(sp => sp.GetRequiredService<WaydDbContext>());
        services.AddScoped<IStrategicManagementDbContext>(sp => sp.GetRequiredService<WaydDbContext>());
        services.AddScoped<IWorkDbContext>(sp => sp.GetRequiredService<WaydDbContext>());
        services.AddScoped<BusinessOrganizationCommandScope>();
        services.AddScoped<OwnershipSubjectResolver>();
        services.AddScoped<RecordOwnershipCommandScope>();
        services.AddScoped<IRecordOwnershipWriter, RecordOwnershipWriter>();
        services.AddRecordOwnershipSubjects();
        services.AddScoped<IIncidentSeverityLevelUsageQuery, IncidentSeverityLevelUsageQuery>();

        return services;
    }

    /// <summary>
    /// Registers every kind of record a business organization can own: its descriptor and the implementation that answers
    /// who may set its owner and what its parents were.
    /// </summary>
    /// <remarks>
    /// By hand rather than by the marker scan, which binds each class to its first interface only. A subject type not
    /// registered here is refused by every ownership endpoint.
    /// </remarks>
    private static IServiceCollection AddRecordOwnershipSubjects(this IServiceCollection services)
    {
        OrganizationOwnershipSubjects.Register();

        services.AddScoped<IOwnershipSubjectType, TeamOwnershipSubjectType>();
        services.AddScoped<TeamOwnerReader>();

        return services;
    }
}