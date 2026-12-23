using JasperFx.CodeGeneration;
using JasperFx.CodeGeneration.Model;
using JasperFx.Resources;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NodaTime;
using NodaTime.Serialization.SystemTextJson;
using Wayd.Common.Application.Behaviors;
using Wayd.Common.Application.Imports.Commands;
using Wayd.Common.Application.Validation;
using Wolverine;
using Wolverine.EntityFrameworkCore;
using Wolverine.FluentValidation;
using Wolverine.SqlServer;

namespace Wayd.Infrastructure.Messaging;

/// <summary>
/// Central Wolverine host configuration: Wolverine is the command/query/event mediator for the whole
/// application. Lives in Infrastructure alongside the other plumbing concerns (persistence, auth, Hangfire,
/// OpenTelemetry) so the host stays a thin orchestrator. Handler discovery is restricted to an explicit
/// allow-list of Application assemblies (plus Infrastructure, which owns two OIDC command handlers);
/// nothing is scanned from the wider dependency tree.
/// </summary>
public static class WolverineConfiguration
{
    /// <summary>Local queue imports run on, kept separate so their parallelism can be pinned.</summary>
    internal const string ImportQueueName = "imports";

    /// <summary>How long a dead letter is kept for replay or discard before Wolverine deletes it.</summary>
    internal static readonly TimeSpan DeadLetterRetention = TimeSpan.FromDays(30);

    /// <summary>
    /// Marker types used only to reach each handler-bearing assembly for Wolverine discovery. Kept as
    /// <c>typeof(...)</c> references (not string names) so a moved/renamed assembly is a compile error
    /// rather than a silent discovery gap.
    /// </summary>
    private static readonly Type[] HandlerAssemblyMarkers =
    [
        typeof(Wayd.Common.Application.ConfigureServices),
        typeof(Wayd.AppIntegration.Application.ConfigureServices),
        typeof(Wayd.DemandManagement.Application.ConfigureServices),
        typeof(Wayd.Organization.Application.ConfigureServices),
        typeof(Wayd.Planning.Application.ConfigureServices),
        typeof(Wayd.ProductManagement.Application.ConfigureServices),
        typeof(Wayd.ProjectPortfolioManagement.Application.ConfigureServices),
        typeof(Wayd.StrategicManagement.Application.ConfigureServices),
        typeof(Wayd.Work.Application.ConfigureServices),
        typeof(Wayd.Links.ConfigureServices),
        // Infrastructure hosts DeleteOidcProviderCommandHandler / TestOidcProviderDiscoveryCommandHandler.
        typeof(Wayd.Infrastructure.ConfigureServices),
    ];

    /// <summary>
    /// Registers Wolverine as the command/query/event mediator on the host builder. This is a
    /// host-builder call (not an <see cref="IServiceCollection"/> one) because handler discovery and
    /// code generation are host-level concerns; <c>AddInfrastructure</c> cannot own it. <c>IDispatcher</c>
    /// (the only dispatch seam call sites use) is registered separately in <c>AddCommonApplication</c>.
    /// </summary>
    /// <param name="builder">The host application builder.</param>
    /// <param name="applicationAssembly">
    /// The assembly that owns the pre-generated Wolverine handler tree (the API entry assembly,
    /// <c>Wayd.Web.Api</c>). Must be passed explicitly rather than inferred: <see cref="TypeLoadMode.Static"/>
    /// loads the generated <c>HandlerRegistry</c> from this exact assembly, and neither of Wolverine's
    /// inference strategies yields it — the caller of <c>UseWolverine</c> is <c>Wayd.Infrastructure</c> (this
    /// assembly), and <c>Assembly.GetEntryAssembly()</c> is the test-runner assembly under an integration-test
    /// host. Both are wrong and both fail Static type loading. Callers pass <c>typeof(Program).Assembly</c>.
    /// </param>
    public static TBuilder AddWaydWolverine<TBuilder>(this TBuilder builder, System.Reflection.Assembly applicationAssembly)
        where TBuilder : IHostApplicationBuilder
    {
        // The outbox lives in the application database (the same key AddPersistence reads). This read is EAGER:
        // PersistMessagesWithSqlServer needs the connection string before the host is built, so any deferred
        // ConfigureAppConfiguration override is too late. Integration-test hosts must pass their container
        // connection string as an environment variable (see WaydSqlServerApiFactory).
        var connectionString = builder.Configuration["DatabaseSettings:ConnectionString"]
            ?? throw new InvalidOperationException(
                "DatabaseSettings:ConnectionString is required to configure the Wolverine durable outbox.");

        var typeLoadMode = ResolveTypeLoadMode(builder.Configuration, builder.Environment);

        // Set only by a boot with no reachable database (the WaydApiFactory config-validity host): it registers no
        // SQL message store and runs MediatorOnly, keeping handler discovery, codegen and dispatch. Production and
        // the Testcontainers factory leave it false.
        var disableDurableOutbox = string.Equals(
            builder.Configuration["Wolverine:DisableDurableOutbox"], "true", StringComparison.OrdinalIgnoreCase);

        builder.UseWolverine(opts => opts.ConfigureWayd(applicationAssembly, connectionString, typeLoadMode, disableDurableOutbox));
        return builder;
    }

    /// <summary>
    /// Resolves the Wolverine codegen <see cref="TypeLoadMode"/> from configuration. The handler tree is NOT
    /// committed to the repo; it is generated by <c>codegen write</c> at pipeline time and compiled into the
    /// shipped artifact, so the mode is environment-driven rather than hardcoded:
    /// <list type="bullet">
    ///   <item><b>Static (default)</b> — loads the pre-generated <c>Internal/Generated/WolverineHandlers</c>
    ///   tree with no runtime Roslyn compiler. This is what CI-tested builds and every published artifact run,
    ///   giving fast cold start and no runtime compilation. It is the default so any context that forgets to
    ///   configure a mode fails safe onto the prod-faithful path.</item>
    ///   <item><b>Auto</b> — Wolverine compiles handlers at runtime via <c>WolverineFx.RuntimeCompilation</c>
    ///   (loading a pre-generated type if present, else compiling). Used ONLY for the local developer inner
    ///   loop (<c>appsettings.Development.json</c> sets <c>Wolverine:CodegenMode = Auto</c>) so a plain
    ///   <c>dotnet run</c> needs no committed tree and no codegen step.</item>
    /// </list>
    /// <para>
    /// Guard: Production MUST run Static. Roslyn runtime compilation in production would silently regress cold
    /// start (the reason the tree is generated ahead of time at all), so a Production host resolving to anything
    /// other than Static throws at boot rather than degrading quietly. <c>WolverineFx.RuntimeCompilation</c> is
    /// referenced unconditionally (so Auto works in dev/tests) but is never invoked on the Static path.
    /// </para>
    /// </summary>
    private static TypeLoadMode ResolveTypeLoadMode(IConfiguration configuration, IHostEnvironment environment)
    {
        var configured = configuration["Wolverine:CodegenMode"];

        var mode = string.Equals(configured, "Auto", StringComparison.OrdinalIgnoreCase)
            ? TypeLoadMode.Auto
            : TypeLoadMode.Static;

        if (environment.IsProduction() && mode != TypeLoadMode.Static)
        {
            throw new InvalidOperationException(
                $"Wolverine:CodegenMode resolved to '{mode}' in the Production environment, but Production must run "
                + $"{nameof(TypeLoadMode.Static)} (pre-generated handlers, no runtime Roslyn) to preserve cold-start "
                + "performance. Remove the Auto override from this environment's configuration.");
        }

        return mode;
    }

    private static WolverineOptions ConfigureWayd(this WolverineOptions opts, System.Reflection.Assembly applicationAssembly, string connectionString, TypeLoadMode typeLoadMode, bool disableDurableOutbox)
    {
        // The assembly holding the pre-generated handler tree (Internal/Generated/WolverineHandlers), which
        // TypeLoadMode.Static loads the HandlerRegistry and per-handler types from. Must be Wayd.Web.Api; see
        // the AddWaydWolverine param docs for why it cannot be inferred. A wrong value is never a build
        // error: under Static the host fails to start (MissingPreBuiltTypesException), and under Auto every
        // handler is compiled at runtime instead.
        opts.ApplicationAssembly = applicationAssembly;

        // Discovery: only the assemblies we own that actually contain handlers. Wolverine already scans
        // the entry assembly (Wayd.Web.Api); include the rest explicitly.
        foreach (var marker in HandlerAssemblyMarkers)
        {
            opts.Discovery.IncludeAssembly(marker.Assembly);
        }

        // Each module's handler of an event is its own chain on its own local queue, so one module's failure
        // retries and dead-letters only that module's handler. A message type with several handlers must be
        // delivered durably: InvokeAsync runs its chains one after another, each in its own transaction, and
        // stops at the first failure without undoing those that ran. Such an event must be in DurableEventRoutes
        // (WolverineConfigurationValidityTests checks this).

        // DURABLE TRANSACTIONAL OUTBOX. BaseDbContext enlists the events DurableEventRoutes names in its
        // SaveChanges transaction (staged after the entity save, because post-persistence events carry
        // DB-generated keys); the durability agent delivers them after commit. Everything else dispatches
        // inline via EventPublisher.InvokeAsync — the outbox is post-commit only, with no "durable + inline"
        // mode — which keeps read-your-writes for the cross-domain replication projections
        // (CrossDomainReplicationTests). The DbContext half, AddDbContextWithWolverineIntegration<WaydDbContext>,
        // is wired in AddPersistence.
        if (disableDurableOutbox)
        {
            // No reachable database (the WaydApiFactory config-validity host). Do not register the SQL message
            // store: once registered, WolverineRuntime.StartAsync migrates it at startup whatever the durability
            // mode, which times out against the absent database and tears the host down. MediatorOnly also turns
            // off the durability agent; discovery, codegen and in-process dispatch need no persistence.
            opts.Durability.Mode = DurabilityMode.MediatorOnly;
        }
        else
        {
            // Envelopes live in their own "wolverine" schema (never dbo), provisioned by Weasel at startup
            // alongside the EF migrations. UseEntityFrameworkCoreTransactions enlists them in the SaveChanges
            // transaction.
            opts.PersistMessagesWithSqlServer(connectionString, Persistence.ConfigureServices.WolverineSchemaName);
            opts.UseEntityFrameworkCoreTransactions();

            // REQUIRED for the outbox to be durable: Wolverine persists envelopes only for durable endpoints, and
            // local queues (where the durable events route, one per message type or per handler) default to
            // BufferedInMemory, which writes no envelope row, so a crash between commit and dispatch loses the
            // event. Durable local queues write to wolverine_incoming_envelopes in the entity change's transaction
            // and recover after a crash; Wolverine's internal agent queues are unaffected. Delivery is therefore
            // at-least-once: durable-event handlers must stay idempotent (see DurableEventRoutes). Handled
            // envelopes stay visible for DurabilitySettings.KeepAfterMessageHandling (default 5 minutes).
            opts.Policies.UseDurableLocalQueues();

            // A dead letter is a change some module never applied, and nothing alerts on one: an administrator
            // has to open the Messaging page to see it. Wolverine's default deletes each one ten days after it
            // was stored, which can be before anyone has looked. The user guide and the page's tooltip state
            // this window.
            opts.Durability.DeadLetterQueueExpirationEnabled = true;
            opts.Durability.DeadLetterQueueExpiration = DeadLetterRetention;

            // Provision the envelope tables on startup. BOTH settings are required, and each is silently a no-op
            // without the other:
            //   - AutoBuildMessageStorageOnStartup must be set explicitly. JasperFx overrides Wolverine's own
            //     CreateOrUpdate default from the active runtime profile (Development's default is AutoCreate.None),
            //     so without this the migrate path does nothing in dev/tests.
            //   - AddResourceSetupOnStartup registers the hosted service that actually runs resource setup at boot.
            //     Without it the tables are never created even with AutoBuild on.
            // CreateOrUpdate adds missing resources without wiping existing data (never ResetState, which would
            // clear the store every boot). This keeps a plain `dotnet run` / Testcontainers boot self-sufficient;
            // under the Aspire AppHost the equivalent path is its `resources setup` startup gate.
            opts.AutoBuildMessageStorageOnStartup = JasperFx.AutoCreate.CreateOrUpdate;
            opts.Services.AddResourceSetupOnStartup();
        }

        // Domain events carry NodaTime types (Instant, LocalDate, LocalDateRange); register the converters the
        // API's controllers use (Program.cs) so payloads round-trip through the outbox store.
        opts.UseSystemTextJsonForSerialization(json => json.ConfigureForNodaTime(DateTimeZoneProviders.Tzdb));

        // ExplicitRegistration: validators come from each module's AddValidatorsFromAssembly; Wolverine's own
        // scan would register them twice and duplicate every failure. The failure action throws Wayd's
        // ValidationException so ExceptionMiddleware returns 422 with problem details.
        opts.UseFluentValidation(RegistrationBehavior.ExplicitRegistration);
        opts.Services.AddSingleton(typeof(IFailureAction<>), typeof(WaydValidationFailureAction<>));

        // Restore the acting user id into each handler's fresh DI scope (Wolverine runs every message in a
        // new scope). Required so Hangfire-originated sends keep audit attribution — see the middleware's
        // remarks.
        opts.Policies.AddMiddleware(typeof(UserIdentityMiddleware));

        // Rejects IRequireLinkedEmployee messages from callers with no employee link. Registered AFTER
        // UserIdentityMiddleware because it resolves the link for the acting user, and on a non-HTTP
        // dispatch that user id only exists once the identity middleware has seeded it from the envelope.
        opts.Policies.AddMiddleware(typeof(LinkedEmployeeMiddleware));

        // Warns on long-running requests.
        opts.Policies.AddMiddleware(typeof(PerformanceBehavior));

        // Failure policy for the durable event chains: retry-with-cooldown → dead-letter, scoped to the
        // durable event types only (see DurableEventFailurePolicy for why it must not be global). Durable
        // handlers run outside the request, so their failures are governed here rather than by
        // ExceptionMiddleware.
        opts.Policies.Add<DurableEventFailurePolicy>();

        // Imports get their own local queue with a pinned ceiling. A single import handler occupies a worker
        // for as long as the file takes, and the durable local queues also carry domain-event replication —
        // so left on the default (processor-count) parallelism, a few large imports could crowd out the
        // projections that keep cross-domain records consistent. Two at a time bounds both the worker
        // pressure and the database load a tenant can create by pressing Import, and anything beyond that
        // waits its turn and shows as Queued rather than looking stuck.
        opts.PublishMessage<RunImportProcessCommand>().ToLocalQueue(ImportQueueName);
        opts.LocalQueue(ImportQueueName).MaximumParallelMessages(2);

        // The durable event policy above is scoped to its own message types, so the import message needs its
        // own rule or it would get no retry and no dead-lettering at all. It also lifts the 60-second
        // execution timeout, which a file of any size outlives.
        opts.Policies.Add<ImportRunPolicy>();

        // Codegen constructor-injects handler dependencies and, under NotAllowed, throws when one has a DI
        // registration it cannot see through. The entries below are the opaque ones: public interfaces whose
        // implementations are internal to their assembly. A new internal-implementation dependency fails
        // `codegen write` (the Debug build's regen target and CI) with an InvalidServiceLocationException
        // naming the type — add it here, or make the implementation public. Never inject IServiceProvider into
        // a handler dependency: it makes every handler's graph opaque.
        opts.ServiceLocationPolicy = ServiceLocationPolicy.NotAllowed;
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Wayd.Common.Application.Interfaces.IDispatcher>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Wayd.Common.Application.Interfaces.ICurrentPrincipal>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Wayd.Common.Application.Interfaces.IAzureDevOpsService>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Wayd.Common.Application.Interfaces.ExternalPeople.IWorkdayConnectionInitializer>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Wayd.Planning.Application.PokerSessions.Interfaces.IPokerSessionNotifier>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Wayd.Planning.Application.StoryMaps.Interfaces.IStoryMapNotifier>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<SignalR.IRealtimeAccessRevoker>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Identity.IUserIdentityStore>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Wayd.Common.Application.Identity.Users.IUserService>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Wayd.Common.Application.Identity.Roles.IRoleService>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Wayd.Common.Application.SystemSettings.ISystemSettingsStore>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Wayd.Common.Application.Following.IFollowStore>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Wayd.Common.Application.Notifications.INotificationStore>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Wayd.Common.Application.Notifications.IMuteStore>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Wayd.Common.Application.FeatureManagement.IFeatureFlags>();

        // The DbContext facades are allow-listed for CORRECTNESS, like AmbientUserId below, not opaqueness.
        // Inline-constructed, codegen builds one context PER INTERFACE, so a handler taking two of them gets two
        // change trackers and saving one persists nothing written to the other. Resolving them from the scope,
        // against the factory registrations in AddDomainDbContexts, gives the whole message one context. The
        // factories are opaque to codegen, so removing an entry here fails `codegen write`.

        opts.CodeGeneration.AlwaysUseServiceLocationFor<Wayd.Common.Application.Persistence.IWaydDbContext>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Wayd.AppIntegration.Application.Persistence.IAppIntegrationDbContext>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Wayd.Common.Application.Persistence.IBusinessOrganizationsDbContext>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Wayd.DemandManagement.Application.IDemandManagementDbContext>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Wayd.Common.Application.FeatureManagement.IFeatureManagementDbContext>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Wayd.Common.Application.Persistence.IImportDbContext>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Wayd.Links.ILinksDbContext>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Wayd.Organization.Application.Persistence.IOrganizationDbContext>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Wayd.Planning.Application.Persistence.IPlanningDbContext>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Wayd.ProductManagement.Application.IProductManagementDbContext>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Wayd.Common.Application.Persistence.IStatusWorkflowDbContext>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Wayd.Common.Application.Persistence.INotificationsDbContext>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Wayd.Common.Application.Persistence.IDiscussionsDbContext>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Wayd.Common.Application.Persistence.IAttachmentsDbContext>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Wayd.Common.Application.Persistence.IKpisDbContext>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Wayd.Common.Application.Persistence.IActivityLogDbContext>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Wayd.ProjectPortfolioManagement.Application.IProjectPortfolioManagementDbContext>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Wayd.StrategicManagement.Application.IStrategicManagementDbContext>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Wayd.Work.Application.Persistence.IWorkDbContext>();

        opts.CodeGeneration.AlwaysUseServiceLocationFor<Persistence.Context.WaydDbContext>();

        // AmbientUserId is allow-listed for CORRECTNESS, not opaqueness (it is a plain public scoped class):
        // UserIdentityMiddleware.Before writes the acting user id to it, and every consumer in the same message
        // scope must read that same instance — the inline-constructed CurrentUser/WaydDbContext AND any
        // scope-resolved service above (WolverineDispatcher stamps outgoing envelopes from ICurrentUser;
        // UserService audits through it). Without this, codegen `new`s a private AmbientUserId for the inline
        // graph while scope-resolved services get the scope's untouched instance, silently dropping audit
        // attribution on non-HTTP (Hangfire-originated) dispatch. Resolving it from the scope makes the
        // middleware's write visible to both graphs.
        opts.CodeGeneration.AlwaysUseServiceLocationFor<Auth.AmbientUserId>();

        // Static or Auto, per ResolveTypeLoadMode. Codegen output depends on DI registration order and is not
        // reproducible across environments, so CI generates the tree once and shares it with both the Static
        // integration tests and the Docker image build: tested == shipped. Neither `dotnet build` nor unit tests
        // boot the host; WolverineConfigurationValidityTests is the host-boot guard.
        opts.CodeGeneration.TypeLoadMode = typeLoadMode;

        return opts;
    }
}
