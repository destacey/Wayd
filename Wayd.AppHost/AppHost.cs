using System.Diagnostics;
using JasperFx.Aspire;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

var builder = DistributedApplication.CreateBuilder(args);

// Option 1: an external SQL Server, reached with the API's own connection string (Wayd.Web.Api's
// Configurations/database.json, overridden by its user secrets).
var databaseConfigPath = Path.Combine(builder.AppHostDirectory, "..", "Wayd.Web", "src", "Wayd.Web.Api", "Configurations", "database.json");
var databaseConfig = new ConfigurationBuilder()
    .AddJsonFile(databaseConfigPath, optional: false)
    .AddUserSecrets("ccaebfb8-fc4c-4b73-9da4-9bab70a12a1c") // Wayd.Web.Api user secrets for local development
    .Build();

var connectionString = databaseConfig["DatabaseSettings:ConnectionString"]
    ?? throw new InvalidOperationException("Connection string not found in database.json");

builder.Configuration["ConnectionStrings:WaydDb"] = connectionString;
var waydDb = builder.AddConnectionString("WaydDb");

// Option 2: a containerized SQL Server. To use it, replace Option 1 with:
// var sqlServer = builder.AddSqlServer("sql")
//     .WithDataVolume("wayd-sqldata");
// var waydDb = sqlServer.AddDatabase("WaydDb");

var waydApi = builder.AddDotnetProject("wayd-api", "../Wayd.Web/src/Wayd.Web.Api/Wayd.Web.Api.csproj")
    .WithReference(waydDb)
    .WaitFor(waydDb)
    .WithHttpHealthCheck(global::Wayd.Infrastructure.ServiceEndpoints.HealthEndpointPath)
    // Dashboard buttons for the read-only JasperFx verbs (`check-env`, `describe`, `codegen` preview). Do not
    // add the mutating ones (IncludeMutatingCommands): `resources setup` already runs as the startup gate.
    .WithJasperFxCommands()
    // Startup gate: a run-to-completion `resources setup` of the API (RunJasperFxCommands in Program.cs) that
    // provisions the Wolverine outbox tables in the `wolverine` schema before the API boots, as
    // AddResourceSetupOnStartup() does for a plain `dotnet run`. Keep it after WithReference/WaitFor so it
    // inherits the database dependency and connection string.
    //
    // Do not add a `codegen write` gate: local runs compile handlers at runtime (Auto) and a local build leaves
    // any generated tree out, so nothing would load its output. CI generates and tests the Static tree.
    .WithJasperFxStartup(c => c.Run("resources", "setup", StripGateEndpoints));

// "Reset Database" dashboard command. It lives in the orchestrator so no HTTP request can reach it and it does
// not exist outside an AppHost launch (production); that is its only gate. It stops the API, drops and
// recreates the database, then starts the API, which re-applies migrations and reference seeding and opens
// first-run setup.
waydApi.WithCommand(
    name: "reset-database",
    displayName: "Reset Database",
    executeCommand: async context =>
    {
        try
        {
            var commandService = context.Services
                .GetRequiredService<Aspire.Hosting.ApplicationModel.ResourceCommandService>();
            var notifications = context.Services
                .GetRequiredService<Aspire.Hosting.ApplicationModel.ResourceNotificationService>();

            // Stop the API and wait for it to exit before dropping. Dropping under a running API lets its
            // restart (the `resources setup` gate) race the recreate: "Connection Timeout ... during the
            // post-login phase", or a database left stuck in SINGLE_USER.
            await commandService.ExecuteCommandAsync(
                waydApi.Resource,
                Aspire.Hosting.ApplicationModel.KnownResourceCommands.StopCommand,
                context.CancellationToken);
            await notifications.WaitForResourceAsync(
                waydApi.Resource.Name,
                Aspire.Hosting.ApplicationModel.KnownResourceStates.TerminalStates,
                context.CancellationToken);

            await DropAndRecreateDatabase(connectionString);

            // On boot the gate provisions the Wolverine tables and InitializeDatabases() migrates and seeds.
            await commandService.ExecuteCommandAsync(
                waydApi.Resource,
                Aspire.Hosting.ApplicationModel.KnownResourceCommands.StartCommand,
                context.CancellationToken);

            return CommandResults.Success();
        }
        catch (Exception ex)
        {
            return CommandResults.Failure(ex);
        }
    },
    commandOptions: new CommandOptions
    {
        Description = "Stops the API, drops and recreates the database, then starts the API so it "
            + "re-migrates and re-seeds reference data. All application data is destroyed.",
        IconName = "DatabaseWarning",
        ConfirmationMessage = "This permanently deletes ALL data in the database and restarts the API. Continue?",
    });

// Null when no browser should be opened.
var dashboardLoginUrl = ResolveDashboardLoginUrl(builder);

builder.AddNextJsApp("wayd-client", "../Wayd.Web/src/wayd.web.reactclient", runScriptName: "dev")
    .WithReference(waydApi)
    .WaitFor(waydApi)
    .WithEnvironment("NEXT_PUBLIC_API_BASE_URL", waydApi.GetEndpoint("http"))
    .WithEnvironment("NEXT_OTEL_VERBOSE", "1")
    //.WithEnvironment("NODE_TLS_REJECT_UNAUTHORIZED", "0") // Needed only if the API URL is self-signed HTTPS.
    .WithNpm(install: false)
    .WithHttpEndpoint(env: "PORT", port: 3000)
    .WithExternalHttpEndpoints();

var app = builder.Build();

OpenDashboardWhenStarted(app, dashboardLoginUrl);

app.Run();

// Removes a JasperFx startup gate's HTTP/HTTPS endpoint annotations. A gate is a second AddProject on the API's
// csproj, so it inherits the launch-profile endpoints, but it never listens: left in place, Aspire logs
// "service-producer annotation is invalid" and the phantom service tangles the API's own endpoint allocation,
// leaving wayd-api stuck Running-Unhealthy.
static void StripGateEndpoints(JasperFx.Aspire.JasperFxStartupGate gate) =>
    gate.ConfigureGate = g =>
    {
        foreach (var endpoint in g.Resource.Annotations
                     .OfType<Aspire.Hosting.ApplicationModel.EndpointAnnotation>()
                     .ToArray())
        {
            g.Resource.Annotations.Remove(endpoint);
        }
    };

// Drops the target database through `master` and recreates it empty. Keep SINGLE_USER WITH ROLLBACK IMMEDIATE
// even though the API is stopped first: it evicts any stray session (a health probe) so the DROP cannot hang.
static async Task DropAndRecreateDatabase(string appConnectionString)
{
    var appBuilder = new SqlConnectionStringBuilder(appConnectionString);
    var databaseName = appBuilder.InitialCatalog;
    if (string.IsNullOrWhiteSpace(databaseName))
        throw new InvalidOperationException("Connection string has no Initial Catalog / Database to reset.");

    var masterBuilder = new SqlConnectionStringBuilder(appConnectionString) { InitialCatalog = "master" };

    await using var connection = new SqlConnection(masterBuilder.ConnectionString);
    await connection.OpenAsync();

    // Bracket-quote the identifier to guard against unusual names; escape any embedded brackets.
    var quoted = "[" + databaseName.Replace("]", "]]") + "]";

    await using var command = connection.CreateCommand();
    command.CommandText = $"""
        IF DB_ID(@dbName) IS NOT NULL
        BEGIN
            ALTER DATABASE {quoted} SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
            DROP DATABASE {quoted};
        END;
        CREATE DATABASE {quoted};
        """;
    command.Parameters.AddWithValue("@dbName", databaseName);
    await command.ExecuteNonQueryAsync();
}

/// <summary>
/// The dashboard URL to open on startup, token and all, or null to open nothing.
/// </summary>
/// <remarks>
/// Aspire logs the dashboard link but never opens it; Visual Studio opens it from launchSettings'
/// <c>launchBrowser</c>, but <c>dotnet run</c> and <c>aspire run</c> only print it.
/// <para>
/// The dashboard is token-protected and Aspire generates a fresh token per run, so this sets the token
/// itself before the host is built; that is what lands the link on the dashboard rather than its login
/// page. It is a per-run random value that never leaves this machine, so it is no weaker than Aspire's.
/// </para>
/// </remarks>
static string? ResolveDashboardLoginUrl(IDistributedApplicationBuilder builder)
{
    // Development only: a deployed AppHost has no desktop to open a browser on.
    if (!builder.Environment.IsDevelopment())
    {
        return null;
    }

    // Visual Studio already opens the dashboard from the launch profile. Opening it again here would
    // give a Windows developer two tabs on every F5.
    if (Environment.GetEnvironmentVariable("VSAPPIDNAME") is not null)
    {
        return null;
    }

    // The escape hatch for anyone who would rather keep their browser out of it.
    if (Environment.GetEnvironmentVariable("WAYD_NO_LAUNCH_BROWSER") is "true" or "1")
    {
        return null;
    }

    // The launch profile's applicationUrl reaches the host as ASPNETCORE_URLS. Several can be listed
    // (the https profile carries both); the first is what Aspire reports as the dashboard.
    var dashboardUrl = builder.Configuration["ASPNETCORE_URLS"]?.Split(';', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
    if (string.IsNullOrWhiteSpace(dashboardUrl))
    {
        return null;
    }

    var browserToken = Guid.NewGuid().ToString("N");
    builder.Configuration["AppHost:BrowserToken"] = browserToken;

    return $"{dashboardUrl.TrimEnd('/')}/login?t={browserToken}";
}

/// <summary>
/// Opens <paramref name="loginUrl"/> once the host is up, if there is one to open.
/// </summary>
/// <remarks>
/// On ApplicationStarted rather than before <c>Run()</c>, so the browser does not race the dashboard
/// to the port and land on a connection error. A failure to open is logged and swallowed: not getting
/// a browser window is a poor reason to fail a developer's run.
/// </remarks>
static void OpenDashboardWhenStarted(DistributedApplication app, string? loginUrl)
{
    if (loginUrl is null)
    {
        return;
    }

    app.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStarted.Register(() =>
    {
        try
        {
            // $BROWSER first on Linux: a desktop that sets it (Omarchy, and most tiling setups) means
            // it, and xdg-open would ignore it in favour of the desktop-wide default.
            var browser = Environment.GetEnvironmentVariable("BROWSER");

            var startInfo = OperatingSystem.IsWindows()
                ? new ProcessStartInfo(loginUrl) { UseShellExecute = true }
                : OperatingSystem.IsMacOS()
                    ? new ProcessStartInfo("open", loginUrl)
                    : new ProcessStartInfo(
                        string.IsNullOrWhiteSpace(browser) ? "xdg-open" : browser, loginUrl);

            using var process = Process.Start(startInfo);
        }
        catch (Exception ex)
        {
            app.Services.GetRequiredService<ILoggerFactory>()
                .CreateLogger("Wayd.AppHost")
                .LogWarning(ex, "Could not open the dashboard in a browser. Open it from the link above.");
        }
    });
}
