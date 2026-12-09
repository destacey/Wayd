using Hangfire;
using Hangfire.InMemory;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Wayd.Infrastructure.Persistence.Context;
using Wolverine;

namespace Wayd.Web.Api.IntegrationTests.Infrastructure;

/// <summary>
/// Boots the real <c>Program</c> host (so Wolverine initializes and generates handler code) with the SQL Server
/// <see cref="WaydDbContext"/> swapped for the EF in-memory provider, for tests that need the host to boot but never
/// query the database (<see cref="InMemoryApiTestCollection"/>). Needs no SQL Server or Docker.
/// </summary>
public sealed class WaydApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // WAYD_SKIP_DB_INIT stops InitializeDatabases()/bootstrap from touching a database. Set it as a host
        // setting, not a process-wide env var, so it cannot leak into other factories in the same test process.
        builder.UseEnvironment("Development");
        builder.UseSetting("WAYD_SKIP_DB_INIT", "true");

        HandlerCodegenMode.Apply(builder);

        // Registers no SQL message store (MediatorOnly). With one registered, Wolverine migrates it at host start;
        // with no reachable database that connect times out and tears the host down (every test then fails with
        // ObjectDisposedException at CreateClient).
        builder.UseSetting("Wolverine:DisableDurableOutbox", "true");

        // Placeholder settings, as host settings rather than ConfigureAppConfiguration: AddWaydWolverine parses
        // DatabaseSettings:ConnectionString while the host is still being built, before a deferred
        // ConfigureAppConfiguration override applies. A host setting reaches Program as a command-line argument,
        // which out-ranks the json files and user secrets; without it the read finds database.json's `(localdb)`
        // in CI, which throws PlatformNotSupportedException on Linux. The value only has to parse: nothing
        // connects to it.
        const string placeholderConnectionString =
            "Server=127.0.0.1,1433;Database=WaydTest;User Id=sa;Password=Placeholder_not_used_1;TrustServerCertificate=true;Connect Timeout=1";
        builder.UseSetting("DatabaseSettings:DBProvider", "mssql");
        builder.UseSetting("DatabaseSettings:ConnectionString", placeholderConnectionString);
        builder.UseSetting("HangfireSettings:Storage:ConnectionString", placeholderConnectionString);
        builder.UseSetting("SecuritySettings:LocalJwt:Secret", "integration-test-secret-key-please-ignore-0123456789");

        builder.ConfigureTestServices(services =>
        {
            // Wolverine's documented convention for a host with no real database: solo mode skips the durable
            // inbox/outbox agents and leader election (their background recovery loops would otherwise run
            // against the swapped-out storage). See https://wolverinefx.io/guide/http/integration-testing.html
            services.RunWolverineInSoloMode();

            // The in-memory context gets its own internal service provider: both AddDbContext calls register
            // their provider into the app's, which fails with "multiple database providers registered".
            //
            // An internal service provider is frozen from EF's perspective, so ASP.NET Identity's ReplaceService
            // throws as soon as anything resolves the Identity stack — a 500 before the endpoint's own auth or
            // handler runs. Exercise Identity-backed endpoints (all of /api/auth) through WaydSqlServerApiFactory.
            // Do not drop UseInternalServiceProvider to fix it: AddDbContextWithWolverineIntegration re-registers
            // the SQL Server provider past RemoveAll, and the provider conflict returns.
            services.RemoveAll(typeof(DbContextOptions<WaydDbContext>));
            services.RemoveAll(typeof(DbContextOptions));
            services.RemoveAll<WaydDbContext>();

            var inMemoryProvider = new ServiceCollection()
                .AddEntityFrameworkInMemoryDatabase()
                .BuildServiceProvider();

            services.AddDbContext<WaydDbContext>(options => options
                .UseInMemoryDatabase("wolverine-config-check")
                .UseInternalServiceProvider(inMemoryProvider));

            // Hangfire's SQL Server storage migrates its schema when the JobStorage singleton is built; against the
            // unreachable placeholder that blocks for ~20s and tears the host down. In-memory storage keeps the
            // Hangfire server and client resolvable.
            services.RemoveAll<JobStorage>();
            services.AddSingleton<JobStorage>(new InMemoryStorage());
        });
    }
}
