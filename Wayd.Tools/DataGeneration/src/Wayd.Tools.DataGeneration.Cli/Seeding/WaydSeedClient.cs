using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Kiota.Abstractions;
using Microsoft.Kiota.Abstractions.Authentication;
using Microsoft.Kiota.Http.HttpClientLibrary;
using Wayd.Common.Domain.Authorization;
using Wayd.Tools.DataGeneration.Cli.Client;
using Wayd.Tools.DataGeneration.Cli.Client.Models;
using Wayd.Tools.DataGeneration.Cli.Generation;

namespace Wayd.Tools.DataGeneration.Cli.Seeding;

/// <summary>
/// Talks to the Wayd API for seeding: the one place the tool does. CSV uploads are posted by hand as
/// multipart/form-data, one body for every import endpoint; everything else goes through the generated
/// <see cref="WaydApiClient"/>, which covers only the operations the tool calls. Authentication is a
/// Personal Access Token sent in the x-api-key header on every request.
/// <para>
/// Every import posts and then waits: a submission answers with the id of a queued run, and the ids it
/// created are what the next stage's file references. <see cref="ImportAwaiter"/> owns that wait.
/// </para>
/// <para>
/// One client is one seed: every file it posts is submitted under the same group, so the runs a seed
/// produces can be found together afterwards rather than picked out of everything else the environment has
/// imported.
/// </para>
/// </summary>
public sealed class WaydSeedClient : IDisposable
{
    private readonly HttpClient _httpClient;
    private readonly WaydApiClient _api;
    private readonly ImportAwaiter _awaiter;

    /// <summary>
    /// How long a stage waits for its run. Generous because the queue is shared: a seed's own earlier
    /// stages, or anything else the environment is doing, sit in front of it.
    /// </summary>
    private static readonly TimeSpan ImportTimeout = TimeSpan.FromMinutes(10);

    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(500);

    public WaydSeedClient(string baseUrl, string apiKey, Guid submissionGroupId)
    {
        if (submissionGroupId == Guid.Empty)
            throw new ArgumentException("A seed needs a group of its own to submit under.", nameof(submissionGroupId));

        SubmissionGroupId = submissionGroupId;

        var root = baseUrl.TrimEnd('/') + "/";
        _httpClient = new HttpClient(new RateLimitRetryHandler(new HttpClientHandler()))
        {
            BaseAddress = new Uri(root),
            Timeout = RateLimitRetryHandler.ClientTimeout,
        };
        _httpClient.DefaultRequestHeaders.Add("x-api-key", apiKey);

        // The key is already a default header, so the adapter needs no authentication of its own.
        _api = new WaydApiClient(new HttpClientRequestAdapter(new AnonymousAuthenticationProvider(), httpClient: _httpClient)
        {
            BaseUrl = root.TrimEnd('/'),
        });
        _awaiter = new ImportAwaiter(_api.Api.Imports, PollInterval, ImportTimeout);
    }

    /// <summary>The group every run this client submits is filed under; each run carries it.</summary>
    public Guid SubmissionGroupId { get; }

    /// <summary>
    /// Ensures each application role exists with exactly the permissions given, creating what is missing.
    /// </summary>
    /// <remarks>
    /// Create-or-update by name, so a re-seed onto an environment that already has these roles refreshes
    /// their permissions rather than failing. Admin is skipped if it appears: the API refuses to modify
    /// its permissions, and it already carries everything.
    /// </remarks>
    public async Task<IReadOnlyDictionary<string, string>> EnsureRoles(
        IEnumerable<SeedRole> roles, CancellationToken cancellationToken)
    {
        var existing = await _api.Api.UserManagement.Roles.GetAsync(cancellationToken: cancellationToken) ?? [];
        var idsByName = existing
            .Where(r => r.Name is not null && r.Id is not null)
            .ToDictionary(r => r.Name!, r => r.Id!, StringComparer.OrdinalIgnoreCase);

        foreach (var role in roles)
        {
            if (string.Equals(role.Name, ApplicationRoles.Admin, StringComparison.OrdinalIgnoreCase))
                continue;

            var id = Created(await _api.Api.UserManagement.Roles.PostAsync(
                new CreateOrUpdateRoleRequest
                {
                    Id = idsByName.TryGetValue(role.Name, out var existingId) ? existingId : null,
                    Name = role.Name,
                    Description = role.Description,
                },
                cancellationToken: cancellationToken), $"role '{role.Name}'");

            idsByName[role.Name] = id;

            await _api.Api.UserManagement.Roles[id].Permissions.PutAsync(
                new UpdateRolePermissionsRequest { RoleId = id, Permissions = [.. role.Permissions] },
                cancellationToken: cancellationToken);
        }

        return idsByName;
    }

    /// <summary>
    /// Creates one sign-in per generated user, linked to the employee it belongs to.
    /// </summary>
    /// <remarks>
    /// One call each: there is no user import endpoint, and unlike the CSV imports this is a handful of
    /// accounts rather than thousands of rows. A row that fails is reported and the rest continue, because
    /// an environment with most of its accounts is still worth having — the usual cause is an address the
    /// environment already knows, which is not a reason to abandon the run.
    /// </remarks>
    public async Task<int> CreateUsers(
        IEnumerable<GeneratedUser> users,
        IReadOnlyDictionary<string, Guid> employeeIdsByNumber,
        string password,
        Action<string> log,
        CancellationToken cancellationToken)
    {
        var created = 0;

        foreach (var user in users)
        {
            if (!employeeIdsByNumber.TryGetValue(user.EmployeeNumber, out var employeeId))
            {
                log($"  skipped {user.Email}: no employee was created for {user.EmployeeNumber}.");
                continue;
            }

            try
            {
                await _api.Api.UserManagement.Users.PostAsync(
                    new CreateUserRequest
                    {
                        FirstName = user.FirstName,
                        LastName = user.LastName,
                        Email = user.Email,
                        EmployeeId = employeeId,
                        LoginProvider = LocalLoginProvider,
                        Password = password,
                        RoleNames = [user.RoleName],
                    },
                    cancellationToken: cancellationToken);

                created++;
            }
            catch (ApiException ex)
            {
                log($"  skipped {user.Email}: {ApiErrors.Describe(ex)}");
            }
        }

        return created;
    }

    /// <summary>Reads the row cap of every import type this token can see.</summary>
    public async Task<ImportLimits> GetImportLimits(CancellationToken cancellationToken) =>
        new(await _api.Api.Imports.Definitions.GetAsync(cancellationToken: cancellationToken) ?? []);

    /// <summary>Whether the token's own account is linked to an employee.</summary>
    public async Task<bool> IsLinkedToEmployee(CancellationToken cancellationToken) =>
        (await _api.Api.UserManagement.Profiles.GetAsync(cancellationToken: cancellationToken))?.Employee is not null;

    /// <summary>The provider a password-backed account signs in through.</summary>
    private const string LocalLoginProvider = "Wayd";

    public Task<ImportRun> ImportEmployees(byte[] csv, CancellationToken cancellationToken) =>
        Import("api/organization/employees/import", csv, "employees.csv", "employees", cancellationToken);

    public Task<ImportRun> ImportTeams(byte[] csv, CancellationToken cancellationToken) =>
        Import("api/organization/teams/import", csv, "teams.csv", "teams", cancellationToken);

    public Task<ImportRun> ImportTeamMemberships(byte[] csv, CancellationToken cancellationToken) =>
        Import("api/organization/teams/team-memberships/import", csv, "team-memberships.csv", "team hierarchy", cancellationToken);

    public Task<ImportRun> ImportTeamMembers(byte[] csv, CancellationToken cancellationToken) =>
        Import("api/organization/teams/members/import", csv, "members.csv", "team staffing", cancellationToken);

    // ---- Business organizations ---------------------------------------------------------------

    public Task<ImportRun> ImportBusinessOrganizations(byte[] csv, CancellationToken cancellationToken) =>
        Import("api/business-organizations/import", csv, "business-organizations.csv", "business organizations", cancellationToken);

    /// <summary>Creates each business organization type the environment does not have, by name, after the ones it has.</summary>
    public async Task EnsureBusinessOrganizationTypes(
        IReadOnlyList<(string Name, string Description)> types, CancellationToken cancellationToken)
    {
        var organizationTypes = _api.Api.BusinessOrganizationTypes;
        var existing = await organizationTypes.GetAsync(q => q.QueryParameters.IncludeInactive = true, cancellationToken) ?? [];

        var missing = MissingBusinessOrganizationTypes(types.Select(l => l.Name), existing);
        foreach (var (name, description) in types.Where(l => missing.Contains(l.Name)))
        {
            await organizationTypes.PostAsync(
                new BusinessOrganizationTypeRequest { Name = name, Description = description }, cancellationToken: cancellationToken);
        }
    }

    /// <summary>
    /// The wanted organization types that do not exist, by name, ignoring case. One that exists but is inactive stops the
    /// seed: the import takes only active types, and a seed never reactivates what someone switched off.
    /// </summary>
    internal static IReadOnlyList<string> MissingBusinessOrganizationTypes(
        IEnumerable<string> wanted, IEnumerable<BusinessOrganizationTypeDto> existing)
    {
        var byName = existing.Where(l => l.Name is not null).ToDictionary(l => l.Name!, StringComparer.OrdinalIgnoreCase);
        List<string> missing = [];

        foreach (var name in wanted)
        {
            if (!byName.TryGetValue(name, out var found))
                missing.Add(name);
            else if (found.IsActive == false)
                throw new SeedException(
                    $"Business organization type '{found.Name}' exists but is inactive. Activate it in Settings → Organization → Business Organization Types, then seed again.");
        }

        return missing;
    }

    // ---- PPM CSV imports ----------------------------------------------------------------------

    public Task<ImportRun> ImportStrategicThemes(byte[] csv, CancellationToken cancellationToken) =>
        Import("api/strategic-management/strategic-themes/import", csv, "strategic-themes.csv", "strategic themes", cancellationToken);

    public Task<ImportRun> ImportPortfolios(byte[] csv, CancellationToken cancellationToken) =>
        Import("api/ppm/portfolios/import", csv, "portfolios.csv", "portfolios", cancellationToken);

    public Task<ImportRun> ImportPrograms(byte[] csv, CancellationToken cancellationToken) =>
        Import("api/ppm/programs/import", csv, "programs.csv", "programs", cancellationToken);

    public Task<ImportRun> ImportProjects(byte[] csv, CancellationToken cancellationToken) =>
        Import("api/ppm/projects/import", csv, "projects.csv", "projects", cancellationToken);

    public Task<ImportRun> ImportProjectTasks(byte[] csv, CancellationToken cancellationToken) =>
        Import("api/ppm/projects/tasks/import", csv, "project-tasks.csv", "project tasks", cancellationToken);

    public Task<ImportRun> ImportProjectStages(byte[] csv, CancellationToken cancellationToken) =>
        Import("api/ppm/projects/stages/import", csv, "project-stages.csv", "project stage statuses", cancellationToken);

    public Task<ImportRun> ImportProjectDeliverables(byte[] csv, CancellationToken cancellationToken) =>
        Import("api/ppm/projects/deliverables/import", csv, "project-deliverables.csv", "project deliverables", cancellationToken);

    public Task<ImportRun> ImportStrategicInitiatives(byte[] csv, CancellationToken cancellationToken) =>
        Import("api/ppm/strategic-initiatives/import", csv, "strategic-initiatives.csv", "strategic initiatives", cancellationToken);

    public Task<ImportRun> ImportPpmFinalizations(byte[] csv, CancellationToken cancellationToken) =>
        Import("api/ppm/portfolios/finalize/import", csv, "ppm-finalizations.csv", "finalize", cancellationToken);

    // ---- Product Management CSV imports -------------------------------------------------------

    public Task<ImportRun> ImportDeploymentEnvironments(byte[] csv, CancellationToken cancellationToken) =>
        Import("api/product-management/deployment-environments/import", csv, "deployment-environments.csv", "deployment environments", cancellationToken);

    public Task<ImportRun> ImportProducts(byte[] csv, CancellationToken cancellationToken) =>
        Import("api/product-management/products/import", csv, "products.csv", "products", cancellationToken);

    public Task<ImportRun> ImportProductDependencies(byte[] csv, CancellationToken cancellationToken) =>
        Import("api/product-management/products/dependencies/import", csv, "product-dependencies.csv", "product dependencies", cancellationToken);

    public Task<ImportRun> ImportVersions(byte[] csv, CancellationToken cancellationToken) =>
        Import("api/product-management/versions/import", csv, "versions.csv", "versions", cancellationToken);

    public Task<ImportRun> ImportReleasePackages(byte[] packagesCsv, byte[] manifestCsv, CancellationToken cancellationToken) =>
        Import("api/product-management/release-packages/import", packagesCsv, "release-packages.csv", "release packages", cancellationToken,
            secondFieldName: "manifestFile", secondCsv: manifestCsv, secondFileName: "release-package-components.csv");

    public Task<ImportRun> ImportReleases(byte[] releasesCsv, byte[]? contentsCsv, CancellationToken cancellationToken) =>
        Import("api/product-management/releases/import", releasesCsv, "releases.csv", "releases", cancellationToken,
            secondFieldName: "contentsFile", secondCsv: contentsCsv, secondFileName: "release-contents.csv");

    public Task<ImportRun> ImportDeployments(byte[] csv, CancellationToken cancellationToken) =>
        Import("api/product-management/deployments/import", csv, "deployments.csv", "deployments", cancellationToken);

    public Task<ImportRun> ImportIncidents(byte[] csv, CancellationToken cancellationToken) =>
        Import("api/product-management/incidents/import", csv, "incidents.csv", "incidents", cancellationToken);

    // ---- Planning CSV imports -----------------------------------------------------------------

    public Task<ImportRun> ImportPlanningIntervals(byte[] csv, CancellationToken cancellationToken) =>
        Import("api/planning/planning-intervals/import", csv, "planning-intervals.csv", "planning intervals", cancellationToken);

    public Task<ImportRun> ImportPlanningIntervalObjectives(byte[] csv, CancellationToken cancellationToken) =>
        Import("api/planning/planning-intervals/objectives/import", csv, "planning-interval-objectives.csv", "planning interval objectives", cancellationToken);

    public Task<ImportRun> ImportRisks(byte[] csv, CancellationToken cancellationToken) =>
        Import("api/planning/risks/import", csv, "risks.csv", "risks", cancellationToken);

    // ---- KPIs ---------------------------------------------------------------------------------

    public Task<ImportRun> ImportKpis(byte[] kpisCsv, byte[] measurementsCsv, byte[] checkpointsCsv, CancellationToken cancellationToken) =>
        Import("api/kpis/import", kpisCsv, "kpis.csv", "KPIs", cancellationToken,
            secondFieldName: "measurementsFile", secondCsv: measurementsCsv, secondFileName: "kpi-measurements.csv",
            thirdFieldName: "checkpointsFile", thirdCsv: checkpointsCsv, thirdFileName: "kpi-checkpoints.csv");

    /// <summary>Saves a record's metric set, replacing the one it had, in the order given.</summary>
    public Task SaveMetricSet(
        string subjectType, Guid subjectId, IReadOnlyList<TeamMetricChoiceModel> metrics, CancellationToken cancellationToken) =>
        _api.Api.Metrics[subjectType][subjectId].PutAsync(ToSaveMetricSetRequest(metrics), cancellationToken: cancellationToken);

    /// <summary>
    /// The request that saves <paramref name="metrics"/> in the order given, a window or sampling left out where the
    /// model leaves it to the metric's default.
    /// </summary>
    internal static SaveMetricSetRequest ToSaveMetricSetRequest(IEnumerable<TeamMetricChoiceModel> metrics) => new()
    {
        Metrics = [.. metrics.Select(m => new MetricChoiceRequest
        {
            Code = m.MetricCode,
            ShowOnHome = m.ShowOnHome,
            Window = m.WindowDays is { } days
                ? new MetricWindowRequest { Length = days, Unit = MetricWindowUnit.Days }
                : null,
            Sampling = m.SamplingStatistic is { } statistic
                ? new KpiSamplingRequest
                {
                    Statistic = Enum.Parse<KpiSampleStatistic>(statistic),
                    Percentile = m.SamplingPercentile,
                }
                : null,
        })],
    };

    /// <summary>
    /// Ensures each KPI category exists, creating the missing ones at the end of the list, and answers with every
    /// category's id by name.
    /// </summary>
    public async Task<IReadOnlyDictionary<string, Guid>> EnsureKpiCategories(
        IEnumerable<(string Name, string Description)> categories, CancellationToken cancellationToken)
    {
        var kpiCategories = _api.Api.KpiCategories;
        var existing = await kpiCategories.GetAsync(
            q => q.QueryParameters.IncludeInactive = true, cancellationToken) ?? [];

        var wanted = categories.ToList();
        var ids = MatchKpiCategories(wanted.Select(c => c.Name), existing);

        foreach (var (name, description) in wanted.Where(c => !ids.ContainsKey(c.Name)))
        {
            ids[name] = Created(await kpiCategories.PostAsync(
                new KpiCategoryRequest { Name = name, Description = description },
                cancellationToken: cancellationToken), $"KPI category '{name}'");
        }

        return ids;
    }

    /// <summary>
    /// The ids of the wanted KPI categories that already exist, by name, ignoring case. A wanted category that exists
    /// but is inactive stops the seed: the import takes only active categories, so every KPI in it would fail, and a
    /// seed never reactivates what someone switched off.
    /// </summary>
    internal static Dictionary<string, Guid> MatchKpiCategories(IEnumerable<string> wanted, IEnumerable<KpiCategoryDto> existing)
    {
        var byName = existing
            .Where(c => c.Name is not null && c.Id is not null)
            .ToDictionary(c => c.Name!, StringComparer.OrdinalIgnoreCase);
        var ids = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);

        foreach (var name in wanted)
        {
            if (!byName.TryGetValue(name, out var found))
                continue;

            if (found.IsActive == false)
                throw new SeedException(
                    $"KPI category '{found.Name}' exists but is inactive. Activate it in Settings → KPI Categories, then seed again.");

            ids[name] = found.Id!.Value;
        }

        return ids;
    }

    // ---- Request Desk -------------------------------------------------------------------------

    public Task<ImportRun> ImportIntakeRequests(byte[] csv, CancellationToken cancellationToken) =>
        Import("api/demand-management/intake-requests/import", csv, "intake-requests.csv", "intake requests", cancellationToken);

    public Task<ImportRun> ImportIntakeRequestOutcomes(byte[] csv, CancellationToken cancellationToken) =>
        Import("api/demand-management/intake-requests/outcomes/import", csv, "intake-request-outcomes.csv", "intake request outcomes", cancellationToken);

    /// <summary>
    /// Waits until Demand Management's copy of each project holds the deliverables named, asking through a request
    /// that points at it. The copies follow PPM's events in the background, so a seed can reach the outcome import
    /// before they land.
    /// </summary>
    /// <param name="expected">For each project, a request on a desk the seed administers and the deliverables it must hold.</param>
    /// <param name="stallTimeout">How long to wait with no copy landing before giving up.</param>
    public async Task WaitForDemandProjectCopies(
        IReadOnlyCollection<(Guid RequestId, Guid ProjectId, IReadOnlyCollection<Guid> DeliverableIds)> expected,
        TimeSpan stallTimeout,
        CancellationToken cancellationToken)
    {
        var missing = await WaitUntilAll([.. expected], IsCopied, stallTimeout, Task.Delay, cancellationToken);
        if (missing > 0)
            throw new SeedException($"Demand Management had not copied {missing} project(s) and their deliverables, and none had landed in the last {stallTimeout.TotalSeconds:0}s.");

        async Task<bool> IsCopied((Guid RequestId, Guid ProjectId, IReadOnlyCollection<Guid> DeliverableIds) item, CancellationToken ct)
        {
            try
            {
                var copies = await _api.Api.DemandManagement.IntakeRequests[item.RequestId].Projects[item.ProjectId].Deliverables
                    .GetAsync(cancellationToken: ct) ?? [];
                var held = copies.Where(d => d.Id is not null).Select(d => d.Id!.Value).ToHashSet();
                return item.DeliverableIds.All(held.Contains);
            }
            // A server error counts as not copied yet, so one failed check during a minutes-long wait under heavy
            // import load does not end the seed; an error that persists ends in the stall message instead.
            catch (ApiException ex) when (ex.ResponseStatusCode == 404 || ex.ResponseStatusCode >= 500)
            {
                return false;
            }
        }
    }

    /// <summary>The first wait between checks, and the one a check that finds progress goes back to.</summary>
    private static readonly TimeSpan CopyCheckInitialWait = TimeSpan.FromSeconds(1);

    /// <summary>The longest wait between checks.</summary>
    private static readonly TimeSpan CopyCheckMaxWait = TimeSpan.FromSeconds(8);

    /// <summary>
    /// Waits until <paramref name="isDone"/> holds for every item, and answers how many it still did not hold for
    /// once <paramref name="stallTimeout"/> has passed with none of them becoming done.
    /// </summary>
    /// <remarks>
    /// Each round checks items in order and stops at the first that is not done, rather than asking after every
    /// one: copies land in roughly the order their records were imported, so the rest of a round would mostly
    /// confirm what the next round finds anyway, and every request counts against the API's per-user rate limit.
    /// The wait doubles while nothing lands and drops back once something does.
    /// <para>
    /// A stall, not a total, ends it: a large import queues thousands of events, and how long they take depends on
    /// what else the database is doing, while a copy that is never coming shows as nothing landing at all. Since a
    /// round sees only the first item, a stall is confirmed by checking every remaining item; if any landed out of
    /// order, the wait carries on. The timeout counts the waits, not the requests.
    /// </para>
    /// </remarks>
    public static async Task<int> WaitUntilAll<T>(
        IReadOnlyList<T> items,
        Func<T, CancellationToken, Task<bool>> isDone,
        TimeSpan stallTimeout,
        Func<TimeSpan, CancellationToken, Task> delay,
        CancellationToken cancellationToken)
    {
        var pending = new Queue<T>(items);
        var sinceProgress = TimeSpan.Zero;
        var wait = CopyCheckInitialWait;

        while (true)
        {
            var progressed = false;
            while (pending.Count > 0 && await isDone(pending.Peek(), cancellationToken))
            {
                pending.Dequeue();
                progressed = true;
            }

            if (pending.Count == 0)
                return 0;

            if (!progressed && sinceProgress >= stallTimeout)
            {
                var before = pending.Count;
                var stillPending = new Queue<T>();
                foreach (var item in pending)
                {
                    if (!await isDone(item, cancellationToken))
                        stillPending.Enqueue(item);
                }

                pending = stillPending;
                if (pending.Count == 0 || pending.Count == before)
                    return pending.Count;

                progressed = true;
            }

            if (progressed)
            {
                sinceProgress = TimeSpan.Zero;
                wait = CopyCheckInitialWait;
            }

            await delay(wait, cancellationToken);
            sinceProgress += wait;
            wait = TimeSpan.FromTicks(Math.Min(wait.Ticks * 2, CopyCheckMaxWait.Ticks));
        }
    }

    /// <summary>The company's active channels, by name.</summary>
    /// <remarks>
    /// Read rather than created: Wayd seeds the channels on a new environment, and a company that renamed them
    /// has made its own list, which a seed should not add to.
    /// </remarks>
    public async Task<IReadOnlyDictionary<string, Guid>> GetIntakeChannelIds(CancellationToken cancellationToken)
    {
        var channels = await _api.Api.DemandManagement.IntakeChannels.GetAsync(
            q => q.QueryParameters.IncludeArchived = false, cancellationToken) ?? [];
        return channels
            .Where(c => c.Name is not null && c.Id is not null)
            .ToDictionary(c => c.Name!, c => c.Id!.Value, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Ensures each tag category exists with its tags, creating what is missing, and answers with every tag's id
    /// keyed <c>category|tag</c>.
    /// </summary>
    /// <remarks>
    /// Create-or-get by name, so a re-seed onto an environment that already has the categories reuses them. A category
    /// that exists keeps whether it allows many tags, which cannot change after it is created. One that was
    /// retired is switched back on, category and tag alike: the import refuses an inactive tag, so every tagged row
    /// would otherwise be rejected.
    /// </remarks>
    public async Task<IReadOnlyDictionary<string, Guid>> EnsureIntakeTagCategories(
        IEnumerable<IntakeTagCategoryModel> categories, CancellationToken cancellationToken)
    {
        var tagCategories = _api.Api.DemandManagement.IntakeRequestTagCategories;
        var existing = await tagCategories.GetAsync(q => q.QueryParameters.IncludeInactive = true, cancellationToken) ?? [];
        Dictionary<string, Guid> tagIds = new(StringComparer.OrdinalIgnoreCase);

        foreach (var category in categories)
        {
            var match = existing.FirstOrDefault(c => c.Id is not null && string.Equals(c.Name, category.Name, StringComparison.OrdinalIgnoreCase));
            var categoryId = match?.Id ?? Created(await tagCategories.PostAsync(new CreateIntakeRequestTagCategoryRequest
            {
                Name = category.Name,
                Description = category.Description,
                AllowsMany = category.AllowsMany,
            }, cancellationToken: cancellationToken), $"tag category '{category.Name}'");

            if (match is { IsActive: false })
                await tagCategories[categoryId].Active.PutAsync(new SetIntakeRequestTagCategoryActiveRequest { IsActive = true }, cancellationToken: cancellationToken);

            var tags = (match?.Tags ?? [])
                .Where(t => t.Name is not null && t.Id is not null)
                .ToDictionary(t => t.Name!, StringComparer.OrdinalIgnoreCase);
            foreach (var tag in category.Tags)
            {
                if (!tags.TryGetValue(tag, out var existingTag))
                {
                    tagIds[$"{category.Name}|{tag}"] = Created(await tagCategories[categoryId].Tags.PostAsync(
                        new AddIntakeRequestTagRequest { Name = tag }, cancellationToken: cancellationToken), $"tag '{category.Name}|{tag}'");
                    continue;
                }

                var existingTagId = existingTag.Id!.Value;
                if (existingTag.IsActive == false)
                    await tagCategories[categoryId].Tags[existingTagId].Active.PutAsync(
                        new SetIntakeRequestTagActiveRequest { IsActive = true }, cancellationToken: cancellationToken);

                tagIds[$"{category.Name}|{tag}"] = existingTagId;
            }
        }

        return tagIds;
    }

    /// <summary>
    /// Ensures each desk exists, creating any that are missing with their members, and answers with every desk's
    /// id keyed by name.
    /// </summary>
    /// <remarks>
    /// One call each: there is no desk import, and a company has a handful of desks rather than thousands. A desk
    /// that already exists is left as it is, members included, since someone may have staffed it since.
    /// </remarks>
    public async Task<IReadOnlyDictionary<string, Guid>> EnsureIntakeDesks(
        IEnumerable<IntakeDeskModel> desks,
        IReadOnlyDictionary<string, Guid> employeeIdsByNumber,
        CancellationToken cancellationToken)
    {
        var byName = (await GetIntakeDesks(cancellationToken))
            .ToDictionary(d => d.Name!, d => d.Id!.Value, StringComparer.OrdinalIgnoreCase);
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);

        foreach (var desk in desks)
        {
            // Two generated desks of one name would be merged into one here, and the second's requests refused.
            if (!seen.Add(desk.Name))
                throw new SeedException($"The dataset names the intake desk '{desk.Name}' twice.");

            if (byName.ContainsKey(desk.Name))
                continue;

            var created = await _api.Api.DemandManagement.IntakeDesks.PostAsync(new CreateIntakeDeskRequest
            {
                Name = desk.Name,
                Description = desk.Description,
                Visibility = Enum.Parse<IntakeDeskVisibility>(desk.Visibility),
                IsRequesterSelectable = true,
                IsOpen = true,
                RequesterMayAddParticipants = true,
                Members = [.. desk.Members.Select(m => new IntakeDeskMemberRequest
                {
                    EmployeeId = employeeIdsByNumber[m.EmployeeNumber],
                    Role = Enum.Parse<IntakeDeskRole>(m.Role),
                })],
            }, cancellationToken: cancellationToken);

            byName[desk.Name] = Created(created?.Id, $"intake desk '{desk.Name}'");
        }

        return byName;
    }

    /// <summary>
    /// Gives each desk the scale it was generated with when it estimates on none, and answers with the
    /// estimate values each desk's requests can be given, smallest first, keyed by desk name.
    /// </summary>
    /// <remarks>
    /// Which desks get values is decided by <see cref="PlanIntakeDeskEstimationScales"/>. A desk the API refuses
    /// to give a scale — one with a reopened request still carrying an estimate from before — is left without
    /// values rather than stop the seed, so its requests go unestimated.
    /// </remarks>
    public async Task<IReadOnlyDictionary<string, IReadOnlyList<string>>> EnsureIntakeDeskEstimationScales(
        IEnumerable<IntakeDeskModel> desks,
        IReadOnlyDictionary<string, Guid> deskIdsByName,
        CancellationToken cancellationToken)
    {
        var choices = await _api.Api.DemandManagement.IntakeDesks.EstimationScaleChoices.GetAsync(cancellationToken: cancellationToken) ?? [];
        var pinnedByDeskId = (await GetIntakeDesks(cancellationToken))
            .ToDictionary(d => d.Id!.Value, d => d.EstimationScale);
        Dictionary<string, IReadOnlyList<string>> valuesByDesk = new(StringComparer.OrdinalIgnoreCase);

        foreach (var plan in PlanIntakeDeskEstimationScales(desks, deskIdsByName, choices, pinnedByDeskId))
        {
            if (plan.PinScaleId is { } scaleId)
            {
                try
                {
                    await _api.Api.DemandManagement.IntakeDesks[plan.DeskId].EstimationScale.PutAsync(
                        new ChangeIntakeDeskEstimationScaleRequest { EstimationScaleId = scaleId, OpenEstimates = ScaleChangeEstimateHandling.Keep },
                        cancellationToken: cancellationToken);
                }
                catch (ApiException e) when (e.ResponseStatusCode is 400 or 409)
                {
                    continue;
                }
            }

            valuesByDesk[plan.DeskName] = plan.Values;
        }

        return valuesByDesk;
    }

    /// <summary>
    /// The desks whose requests the seed can estimate, with the values of each one's scale and whether the desk
    /// has to be given the scale first.
    /// </summary>
    /// <remarks>
    /// A desk already on a scale keeps it: someone chose it, and a desk with estimated open requests could not
    /// move anyway. It is planned only when it is on the generated scale's current version, which is the one the
    /// choices list; any other desk, like one whose scale the environment no longer offers by name, is left out,
    /// so its requests go unestimated rather than be refused by the import.
    /// </remarks>
    public static IReadOnlyList<IntakeDeskEstimationPlan> PlanIntakeDeskEstimationScales(
        IEnumerable<IntakeDeskModel> desks,
        IReadOnlyDictionary<string, Guid> deskIdsByName,
        IEnumerable<IntakeEstimationScaleChoiceDto> choices,
        IReadOnlyDictionary<Guid, EstimationScaleVersionNavigationDto?> pinnedByDeskId)
    {
        var offered = choices.ToList();
        List<IntakeDeskEstimationPlan> plans = [];

        foreach (var desk in desks)
        {
            if (desk.EstimationScaleName is null || !deskIdsByName.TryGetValue(desk.Name, out var deskId))
                continue;

            var scale = offered.FirstOrDefault(c => c.Id is not null && string.Equals(c.Name, desk.EstimationScaleName, StringComparison.OrdinalIgnoreCase));
            if (scale is null)
                continue;

            var pinned = pinnedByDeskId.GetValueOrDefault(deskId);
            if (pinned is not null && (pinned.Id != scale.Id || pinned.IsCurrentVersion != true))
                continue;

            plans.Add(new IntakeDeskEstimationPlan(desk.Name, deskId, pinned is null ? scale.Id : null, [.. scale.EstimateValues ?? []]));
        }

        return plans;
    }

    /// <summary>
    /// Switches a module on, answering whether it had to be.
    /// </summary>
    /// <remarks>
    /// Every endpoint of a module that is off, the imports included, answers 404. A seed asked for a module's data is
    /// asking for the module.
    /// </remarks>
    public async Task<bool> EnsureModuleEnabled(string name, CancellationToken cancellationToken)
    {
        var modules = await _api.Api.Admin.Modules.GetAsync(cancellationToken: cancellationToken) ?? [];
        var module = modules.FirstOrDefault(m => string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase))
            ?? throw new SeedException($"The environment has no '{name}' module. Is the API older than this tool?");

        if (module.IsEnabled == true)
            return false;

        await _api.Api.Admin.Modules[name].PutAsync(new SetModuleStateRequest { IsEnabled = true }, cancellationToken: cancellationToken);
        return true;
    }

    /// <summary>
    /// Switches a feature flag on, answering whether it had to be. A flag whose module is off still reads as off.
    /// </summary>
    public async Task<bool> EnsureFeatureFlagEnabled(string name, CancellationToken cancellationToken)
    {
        var flags = await _api.Api.Admin.FeatureFlags.GetAsync(cancellationToken: cancellationToken) ?? [];
        var flag = flags.FirstOrDefault(f => f.Id is not null && string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase))
            ?? throw new SeedException($"The environment has no '{name}' feature flag. Is the API older than this tool?");

        if (flag.IsEnabled == true)
            return false;

        var flagId = flag.Id!.Value;
        await _api.Api.Admin.FeatureFlags[flagId].Toggle.PutAsync(
            new ToggleFeatureFlagRequest { Id = flagId, IsEnabled = true }, cancellationToken: cancellationToken);
        return true;
    }

    // ---- Settings bootstrap (create-or-get by name) -------------------------------------------

    /// <summary>
    /// Ensures each expenditure category exists, creating any that are missing, and answers with their ids
    /// keyed by name.
    /// </summary>
    /// <remarks>
    /// Categories are settings-level rather than an import, and projects reference them by id — so the ids
    /// have to come back here, since nothing downstream can look them up from a name.
    /// </remarks>
    public async Task<IReadOnlyDictionary<string, int>> EnsureExpenditureCategories(
        IEnumerable<PpmVocabulary.ExpenditureCategoryDefinition> categories, CancellationToken cancellationToken)
    {
        var expenditureCategories = _api.Api.Ppm.ExpenditureCategories;
        var existing = await expenditureCategories.GetAsync(cancellationToken: cancellationToken) ?? [];
        var byName = existing
            .Where(c => c.Name is not null && c.Id is not null)
            .ToDictionary(c => c.Name!, c => c.Id!.Value, StringComparer.OrdinalIgnoreCase);

        foreach (var category in categories)
        {
            if (byName.ContainsKey(category.Name))
                continue;

            byName[category.Name] = Created(await expenditureCategories.PostAsync(new CreateExpenditureCategoryRequest
            {
                Name = category.Name,
                Description = category.Description,
                IsCapitalizable = category.IsCapitalizable,
                RequiresDepreciation = category.RequiresDepreciation,
                AccountingCode = category.AccountingCode,
            }, cancellationToken: cancellationToken), $"expenditure category '{category.Name}'");
        }

        return byName;
    }

    /// <summary>
    /// Ensures the project lifecycle exists (creating it with its stages if missing), returns it active
    /// since a lifecycle must be active before a project can be assigned it, and answers with its id.
    /// </summary>
    public async Task<Guid> EnsureProjectLifecycle(PpmVocabulary.ProjectLifecycleDefinition lifecycle, CancellationToken cancellationToken)
    {
        var lifecycles = _api.Api.Ppm.ProjectLifecycles;
        var existing = await lifecycles.GetAsync(cancellationToken: cancellationToken) ?? [];
        var match = existing.FirstOrDefault(l => l.Id is not null && string.Equals(l.Name, lifecycle.Name, StringComparison.OrdinalIgnoreCase));

        if (match is not null && string.Equals(match.State?.Name, "Active", StringComparison.OrdinalIgnoreCase))
            return match.Id!.Value;

        Guid lifecycleId;
        if (match is not null)
        {
            lifecycleId = match.Id!.Value;
        }
        else
        {
            lifecycleId = Created(await lifecycles.PostAsync(new CreateProjectLifecycleRequest
            {
                Name = lifecycle.Name,
                Description = lifecycle.Description,
                Stages = [.. lifecycle.Stages.Select(p => new StageInput { Name = p.Name, Description = p.Description })],
            }, cancellationToken: cancellationToken), $"project lifecycle '{lifecycle.Name}'");
        }

        // Let a failure here throw: a lifecycle that cannot be activated would otherwise let the seed proceed
        // and fail confusingly at project import.
        await lifecycles[lifecycleId].Activate.PostAsync(cancellationToken: cancellationToken);

        return lifecycleId;
    }

    /// <summary>
    /// Ensures every named role exists, creating any that are missing. Roles are not reference-seeded, so
    /// this must run before staffing. Returns after all named roles are present.
    /// </summary>
    public async Task EnsureRoles(IReadOnlyList<string> roleNames, CancellationToken cancellationToken)
    {
        var teamMemberRoles = _api.Api.Organization.TeamMemberRoles;
        var existing = await teamMemberRoles.GetAsync(q => q.QueryParameters.IncludeInactive = true, cancellationToken) ?? [];
        var existingNames = existing
            .Where(r => r.Name is not null)
            .Select(r => r.Name!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var roleName in roleNames.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (existingNames.Contains(roleName))
                continue;

            await teamMemberRoles.PostAsync(new CreateTeamMemberRoleRequest { Name = roleName }, cancellationToken: cancellationToken);
        }
    }

    /// <summary>Every intake desk, submittable or not, that names itself and has an id.</summary>
    private async Task<IEnumerable<IntakeDeskDto>> GetIntakeDesks(CancellationToken cancellationToken) =>
        (await _api.Api.DemandManagement.IntakeDesks.GetAsync(q => q.QueryParameters.SubmittableOnly = false, cancellationToken) ?? [])
            .Where(d => d.Name is not null && d.Id is not null);

    /// <summary>
    /// The id a create answered with. The generated client reads every value as optional, so an empty answer
    /// to a create the API documents as returning its id is a contract break, said as such.
    /// </summary>
    private static T Created<T>(T? id, string what) where T : struct =>
        id ?? throw new SeedException($"Creating {what} answered without an id.");

    /// <summary>The id a create answered with, for a resource whose id is a string; see the overload above.</summary>
    private static string Created(string? id, string what) =>
        string.IsNullOrEmpty(id) ? throw new SeedException($"Creating {what} answered without an id.") : id;

    /// <summary>Posts a file, waits for the run it queued, and answers with what that run created.</summary>
    private async Task<ImportRun> Import(
        string path, byte[] csv, string fileName, string label, CancellationToken cancellationToken,
        string? secondFieldName = null, byte[]? secondCsv = null, string? secondFileName = null,
        string? thirdFieldName = null, byte[]? thirdCsv = null, string? thirdFileName = null)
    {
        var processId = await PostCsv(path, csv, fileName, cancellationToken, secondFieldName, secondCsv, secondFileName,
            thirdFieldName, thirdCsv, thirdFileName);

        return await _awaiter.Await(processId, label, cancellationToken);
    }

    /// <summary>Posts the multipart file(s) and reads the run id out of the run the endpoint answers with.</summary>
    private async Task<Guid> PostCsv(string path, byte[] csv, string fileName, CancellationToken cancellationToken,
        string? secondFieldName = null, byte[]? secondCsv = null, string? secondFileName = null,
        string? thirdFieldName = null, byte[]? thirdCsv = null, string? thirdFileName = null)
    {
        using var content = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(csv);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
        // The field name must be "file" to bind to the endpoints' [FromForm] IFormFile file parameter.
        content.Add(fileContent, "file", fileName);

        // Some imports take a second file in the same call: release packages their manifest, releases their
        // contents, KPIs their measurements.
        if (secondCsv is { Length: > 0 } && secondFieldName is not null)
        {
            var secondContent = new ByteArrayContent(secondCsv);
            secondContent.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
            content.Add(secondContent, secondFieldName, secondFileName ?? "second.csv");
        }

        // The KPI import also takes a third file, the checkpoint plans.
        if (thirdCsv is { Length: > 0 } && thirdFieldName is not null)
        {
            var thirdContent = new ByteArrayContent(thirdCsv);
            thirdContent.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
            content.Add(thirdContent, thirdFieldName, thirdFileName ?? "third.csv");
        }

        // The group rides on the query string: the endpoints take it there so the multipart body stays
        // the one "file" field their generated clients describe.
        using var response = await _httpClient.PostAsync(
            $"{path}?submissionGroupId={SubmissionGroupId}", content, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
            throw new SeedException($"POST {path} failed ({(int)response.StatusCode} {response.ReasonPhrase}): {body}");

        // The body is the run — finished (200) or still in flight (202). Only its id is read here: the awaiter
        // reads the run back either way, so a run that already finished simply ends on the first poll. A body
        // without one means the endpoint is not the kind this tool expects, which is worth saying rather than
        // parsing past.
        var processId = TryReadRunId(body);
        if (processId is null || processId == Guid.Empty)
            throw new SeedException($"POST {path} did not answer with an import run. Body: {body}");

        return processId.Value;
    }

    private static Guid? TryReadRunId(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("id", out var id)
                && id.TryGetGuid(out var runId)
                    ? runId
                    : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public void Dispose() => _httpClient.Dispose();
}

public sealed class SeedException(string message) : Exception(message);
