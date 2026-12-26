using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Wayd.AppIntegration.Domain.Models.AzureOpenAI;
using Wayd.AppIntegration.Domain.Models.Entra;
using Wayd.AppIntegration.Domain.Models.Workday;
using Wayd.AppIntegration.Domain.Models.Teams;
using Wayd.Common.Application.FeatureManagement;
using Wayd.Common.Domain.AppIntegrations;
using Wayd.Common.Domain.Attachments;
using Wayd.Common.Domain.Discussions;
using Wayd.Common.Domain.Employees;
using Wayd.Common.Domain.BusinessOrganizations;
using Wayd.Common.Domain.Kpis;
using Wayd.Common.Domain.Metrics;
using Wayd.Common.Domain.Enums.Work;
using Wayd.Common.Domain.FeatureManagement;
using Wayd.Common.Domain.ModuleManagement;
using Wayd.Common.Domain.Following;
using Wayd.Common.Domain.Notifications;
using Wayd.Common.Domain.Settings;
using Wayd.Infrastructure.Auth.Bootstrap;
using Wayd.Infrastructure.Common.Services;
using Wayd.Links;
using Wayd.Common.Domain.Links;
using Wayd.Planning.Application.Persistence;
using Wayd.Planning.Domain.Models;
using Wayd.Planning.Domain.Models.PlanningPoker;
using Wayd.Planning.Domain.Models.Roadmaps;
using Wayd.Planning.Domain.Models.StoryMaps;
using Wayd.Common.Domain.StatusWorkflows;
using Wayd.ProductManagement.Domain.Models;

// The delivery artifact record, not System.Version.
using Version = Wayd.ProductManagement.Domain.Models.Version;
using Wayd.ProjectPortfolioManagement.Application;
using Wayd.Common.Domain.Scoring;
using Wayd.ProjectPortfolioManagement.Domain.Models;
using Wayd.ProjectPortfolioManagement.Domain.Models.Scoring;
using Wayd.ProjectPortfolioManagement.Domain.Models.StrategicInitiatives;
using Wayd.ProductManagement.Application;
using Wayd.StrategicManagement.Application;
using Wayd.DemandManagement.Application;
using Wayd.DemandManagement.Domain;
using Wayd.DemandManagement.Domain.Models;
using Wayd.DemandManagement.Domain.Models.Estimation;
using Wayd.StrategicManagement.Domain.Models;
using Wayd.Work.Application.Persistence;
using Wayd.Work.Domain.Models;
using Wolverine.EntityFrameworkCore;
using PpmStrategicTheme = Wayd.ProjectPortfolioManagement.Domain.Models.StrategicTheme;
using StrategicTheme = Wayd.StrategicManagement.Domain.Models.StrategicTheme;

using Wayd.Common.Domain.Imports;

namespace Wayd.Infrastructure.Persistence.Context;

public class WaydDbContext : BaseDbContext, IAppIntegrationDbContext, IBusinessOrganizationsDbContext, IDemandManagementDbContext, IFeatureManagementDbContext, ILinksDbContext, IOrganizationDbContext, IPlanningDbContext, IProductManagementDbContext, IImportDbContext, IStatusWorkflowDbContext, INotificationsDbContext, IDiscussionsDbContext, IAttachmentsDbContext, IKpisDbContext, IActivityLogDbContext, IProjectPortfolioManagementDbContext, IStrategicManagementDbContext, IWorkDbContext
{
    private static readonly ConcurrentDictionary<string, bool> _ftsAvailabilityCache = new();

    public WaydDbContext(DbContextOptions options, ICurrentUser currentUser, IDateTimeProvider dateTimeProvider, IOptions<DatabaseSettings> dbSettings, IEventPublisher events, IDbContextOutbox outbox, IRequestCorrelationIdProvider requestCorrelationIdProvider)
        : base(options, currentUser, dateTimeProvider, dbSettings, events, outbox, requestCorrelationIdProvider)
    {
    }

    #region Common
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<ExternalEmployeeBlacklistItem> ExternalEmployeeBlacklistItems => Set<ExternalEmployeeBlacklistItem>();
    public DbSet<ExternalIdentityMapping> ExternalIdentityMappings => Set<ExternalIdentityMapping>();
    public DbSet<OidcProvider> OidcProviders => Set<OidcProvider>();
    public DbSet<PersonalAccessToken> PersonalAccessTokens => Set<PersonalAccessToken>();
    public DbSet<User> WaydUsers => Set<User>();
    public DbSet<UserIdentity> UserIdentities => Set<UserIdentity>();
    public DbSet<UserRefreshToken> UserRefreshTokens => Set<UserRefreshToken>();
    public DbSet<AccessElevation> AccessElevations => Set<AccessElevation>();
    public DbSet<OAuthAuthorization> OAuthAuthorizations => Set<OAuthAuthorization>();
    public DbSet<BootstrapToken> BootstrapTokens => Set<BootstrapToken>();
    public DbSet<SystemSettingsSection> SystemSettingsSections => Set<SystemSettingsSection>();

    #endregion Common

    #region IFeatureManagement

    public DbSet<FeatureFlag> FeatureFlags => Set<FeatureFlag>();
    public DbSet<ModuleSwitch> ModuleSwitches => Set<ModuleSwitch>();

    #endregion IFeatureManagement

    #region IAppIntegration

    public DbSet<Connection> Connections => Set<Connection>();
    public DbSet<AzureDevOpsBoardsConnection> AzureDevOpsBoardsConnections => Set<AzureDevOpsBoardsConnection>();
    public DbSet<AzureOpenAIConnection> AzureOpenAIConnections => Set<AzureOpenAIConnection>();
    public DbSet<EntraConnection> EntraConnections => Set<EntraConnection>();
    public DbSet<WorkdayConnection> WorkdayConnections => Set<WorkdayConnection>();
    public DbSet<TeamsConnection> TeamsConnections => Set<TeamsConnection>();
    public DbSet<SyncRun> SyncRuns => Set<SyncRun>();
    public DbSet<ConnectionHistoryCursor> ConnectionHistoryCursors => Set<ConnectionHistoryCursor>();
    public DbSet<ExternalSystem> ExternalSystems => Set<ExternalSystem>();

    #endregion IAppIntegration

    #region ILinks

    public DbSet<Link> Links => Set<Link>();

    #endregion ILinks

    #region IOrganization

    public DbSet<BaseTeam> BaseTeams => Set<BaseTeam>();
    public DbSet<Team> Teams => Set<Team>();
    public DbSet<TeamOfTeams> TeamOfTeams => Set<TeamOfTeams>();
    public DbSet<TeamOperatingModel> TeamOperatingModels => Set<TeamOperatingModel>();
    public DbSet<TeamMemberRole> TeamMemberRoles => Set<TeamMemberRole>();
    public DbSet<TeamMember> TeamMembers => Set<TeamMember>();
    public DbSet<HolidayCalendar> HolidayCalendars => Set<HolidayCalendar>();
    public DbSet<EmployeeCapacity> EmployeeCapacities => Set<EmployeeCapacity>();
    public DbSet<EmployeeTeamAllocation> EmployeeTeamAllocations => Set<EmployeeTeamAllocation>();
    public DbSet<EmployeeTimeAway> EmployeeTimeAway => Set<EmployeeTimeAway>();

    #endregion IOrganization

    #region IPlanning

    public DbSet<PlanningIntervalObjective> PlanningIntervalObjectives => Set<PlanningIntervalObjective>();
    public DbSet<PlanningInterval> PlanningIntervals => Set<PlanningInterval>();
    public DbSet<PlanningIntervalIterationSprint> PlanningIntervalIterationSprints => Set<PlanningIntervalIterationSprint>();
    public DbSet<PlanningSprint> PlanningSprints => Set<PlanningSprint>();
    public DbSet<Risk> Risks => Set<Risk>();
    public DbSet<PlanningTeam> PlanningTeams => Set<PlanningTeam>();
    public DbSet<PlanningIntervalObjectiveHealthCheck> PlanningIntervalObjectiveHealthChecks => Set<PlanningIntervalObjectiveHealthCheck>();
    public DbSet<Roadmap> Roadmaps => Set<Roadmap>();
    public DbSet<EstimationScale> EstimationScales => Set<EstimationScale>();
    public DbSet<EstimationScaleVersion> EstimationScaleVersions => Set<EstimationScaleVersion>();
    public DbSet<PokerSession> PokerSessions => Set<PokerSession>();
    public DbSet<StoryMap> StoryMaps => Set<StoryMap>();

    // Every lock on poker rounds is taken in one order — the round's entry in IX_PokerRounds_PokerSessionId, then the
    // round's own row — because deleting a round writes both: a delete holding the row and wanting the index entry,
    // against a lock holding the entry and wanting the row, deadlock. (A delete writes the round's SubjectId index
    // entry too, but nothing here locks that index.) Status, which the index does not cover, makes each read go on
    // from the entry to the row and lock it too.
    //
    // The order holds only because the loads that follow these locks take none, which READ_COMMITTED_SNAPSHOT gives.
    // Without it a vote's load, seeking the index entry an exclusive change has locked, waits while holding the round
    // row that change waits for, and the two deadlock.

    async Task<IUnitOfWork> IPlanningDbContext.BeginPokerRoundVoting(Guid sessionId, Guid? roundId, CancellationToken cancellationToken)
    {
        var unitOfWork = await BeginUnitOfWork(cancellationToken);

        // One round is locked by its row alone, which every exclusive change also locks; it takes no index entry, so
        // it cannot hold one that a delete waits for.
        var rounds = roundId is { } id
            ? Database.SqlQuery<string>($@"
                SELECT [Status] AS [Value]
                FROM [Planning].[PokerRounds] WITH (REPEATABLEREAD, ROWLOCK)
                WHERE [Id] = {id} AND [PokerSessionId] = {sessionId}")
            : Database.SqlQuery<string>($@"
                SELECT [Status] AS [Value]
                FROM [Planning].[PokerRounds] WITH (REPEATABLEREAD, ROWLOCK, FORCESEEK, INDEX([IX_PokerRounds_PokerSessionId]))
                WHERE [PokerSessionId] = {sessionId}");
        await rounds.ToListAsync(cancellationToken);

        return unitOfWork;
    }

    async Task<IUnitOfWork> IPlanningDbContext.BeginExclusivePokerRoundChange(Guid sessionId, Guid? roundId, CancellationToken cancellationToken)
    {
        var unitOfWork = await BeginUnitOfWork(cancellationToken);

        // Exclusive rather than an update lock: an update lock admits a vote's shared lock, and the vote could then
        // commit after this load and be left out of what a reveal shows. The index hint holds one round to the same
        // order as the whole session.
        var rounds = roundId is { } id
            ? Database.SqlQuery<string>($@"
                SELECT [Status] AS [Value]
                FROM [Planning].[PokerRounds] WITH (XLOCK, ROWLOCK, FORCESEEK, INDEX([IX_PokerRounds_PokerSessionId]))
                WHERE [PokerSessionId] = {sessionId} AND [Id] = {id}")
            : Database.SqlQuery<string>($@"
                SELECT [Status] AS [Value]
                FROM [Planning].[PokerRounds] WITH (XLOCK, ROWLOCK, FORCESEEK, INDEX([IX_PokerRounds_PokerSessionId]))
                WHERE [PokerSessionId] = {sessionId}");
        await rounds.ToListAsync(cancellationToken);

        return unitOfWork;
    }

    #endregion IPlanning

    #region Imports

    public DbSet<ImportProcess> ImportProcesses => Set<ImportProcess>();
    public DbSet<ImportProcessRow> ImportProcessRows => Set<ImportProcessRow>();

    #endregion Imports

    #region StatusWorkflows

    public DbSet<StatusWorkflow> StatusWorkflows => Set<StatusWorkflow>();
    public DbSet<WorkflowStatus> WorkflowStatuses => Set<WorkflowStatus>();
    public DbSet<WorkflowAliasName> WorkflowAliasNames => Set<WorkflowAliasName>();
    public DbSet<StatusTransition> StatusTransitions => Set<StatusTransition>();
    public DbSet<WorkflowAssignment> WorkflowAssignments => Set<WorkflowAssignment>();
    public DbSet<StatusWorkflowScheme> StatusWorkflowSchemes => Set<StatusWorkflowScheme>();
    public DbSet<StatusWorkflowSchemeEntry> StatusWorkflowSchemeEntries => Set<StatusWorkflowSchemeEntry>();
    public DbSet<RecordType> RecordTypes => Set<RecordType>();

    #endregion StatusWorkflows

    #region Notifications

    public DbSet<Follow> Follows => Set<Follow>();

    public DbSet<Notification> Notifications => Set<Notification>();

    public DbSet<RecordMute> RecordMutes => Set<RecordMute>();

    public DbSet<ReasonMute> ReasonMutes => Set<ReasonMute>();

    #endregion Notifications

    #region Discussions

    public DbSet<DiscussionChannel> DiscussionChannels => Set<DiscussionChannel>();

    public DbSet<DiscussionMessage> DiscussionMessages => Set<DiscussionMessage>();

    public DbSet<DiscussionSettings> DiscussionSettings => Set<DiscussionSettings>();

    #endregion Discussions

    #region Attachments

    public DbSet<Attachment> Attachments => Set<Attachment>();

    /// <summary>The bytes of every attachment; reached only through <c>DatabaseAttachmentStore</c>.</summary>
    public DbSet<AttachmentContent> AttachmentContents => Set<AttachmentContent>();

    #endregion Attachments

    #region Business organizations

    public DbSet<BusinessOrganization> BusinessOrganizations => Set<BusinessOrganization>();

    public DbSet<BusinessOrganizationType> BusinessOrganizationTypes => Set<BusinessOrganizationType>();

    public DbSet<RecordOwnership> RecordOwnerships => Set<RecordOwnership>();

    async Task<IUnitOfWork> IBusinessOrganizationsDbContext.BeginBusinessOrganizationTreeChange(CancellationToken cancellationToken)
    {
        var unitOfWork = await BeginUnitOfWork(cancellationToken);

        // Held as a range, so an organization another request is adding is waited for too. INDEX(1), the clustered index:
        // on another, an edit to a code or type holding the row and wanting that index could deadlock with a change
        // holding that index and wanting the row.
        try
        {
            if (Database.IsRelational())
            {
                await Database
                    .SqlQuery<Guid>($@"
                        SELECT [Id] AS [Value]
                        FROM [BusinessOrganizations].[Organizations] WITH (UPDLOCK, HOLDLOCK, INDEX(1))")
                    .ToListAsync(cancellationToken);
            }
        }
        catch
        {
            // The caller never receives the unit of work to dispose. Left open, its transaction would take in, and
            // then roll back, whatever this context saves next.
            await unitOfWork.DisposeAsync();
            throw;
        }

        return unitOfWork;
    }

    #endregion Business organizations

    #region Kpis

    public DbSet<Kpi> Kpis => Set<Kpi>();

    public DbSet<KpiMeasurement> KpiMeasurements => Set<KpiMeasurement>();

    public DbSet<KpiCategory> KpiCategories => Set<KpiCategory>();

    // Order is rewritten with its own value: any column would do, it only has to put the row in the UPDATE.
    public void TouchKpi(Kpi kpi) => Entry(kpi).Property(k => k.Order).IsModified = true;

    public void DiscardUnsavedChanges() => ChangeTracker.Clear();

    #endregion Kpis

    #region Metrics

    public DbSet<MetricSet> MetricSets => Set<MetricSet>();

    #endregion Metrics

    #region ProductManagement

    public DbSet<ProductType> ProductTypes => Set<ProductType>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductTagCategory> ProductTagCategories => Set<ProductTagCategory>();
    public DbSet<ProductTag> ProductTags => Set<ProductTag>();
    public DbSet<ProductTagAssignment> ProductTagAssignments => Set<ProductTagAssignment>();
    public DbSet<ProductDependency> ProductDependencies => Set<ProductDependency>();
    public DbSet<ProductTeam> ProductTeams => Set<ProductTeam>();
    public DbSet<ProductTeamLink> ProductTeamLinks => Set<ProductTeamLink>();
    public DbSet<Version> Versions => Set<Version>();
    public DbSet<Release> Releases => Set<Release>();
    public DbSet<ReleaseVersion> ReleaseVersions => Set<ReleaseVersion>();
    public DbSet<ReleasePackageInclusion> ReleasePackageInclusions => Set<ReleasePackageInclusion>();
    public DbSet<ReleasePackage> ReleasePackages => Set<ReleasePackage>();
    public DbSet<ReleasePackageComponent> ReleasePackageComponents => Set<ReleasePackageComponent>();
    public DbSet<DeploymentEnvironment> DeploymentEnvironments => Set<DeploymentEnvironment>();
    public DbSet<Deployment> Deployments => Set<Deployment>();
    public DbSet<IncidentSeveritySet> IncidentSeveritySets => Set<IncidentSeveritySet>();
    public DbSet<IncidentSeverityLevel> IncidentSeverityLevels => Set<IncidentSeverityLevel>();
    public DbSet<IncidentSeveritySetAssignment> IncidentSeveritySetAssignments => Set<IncidentSeveritySetAssignment>();
    public DbSet<Incident> Incidents => Set<Incident>();
    public DbSet<IncidentTimelineNote> IncidentTimelineNotes => Set<IncidentTimelineNote>();
    public DbSet<IncidentTimelineLinkEntry> IncidentTimelineLinkEntries => Set<IncidentTimelineLinkEntry>();

    #endregion ProductManagement

    #region IProjectPortfolioManagementDbContext

    public DbSet<ExpenditureCategory> ExpenditureCategories => Set<ExpenditureCategory>();
    public DbSet<ProjectPortfolio> Portfolios => Set<ProjectPortfolio>();
    public DbSet<Program> Programs => Set<Program>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<ProjectDeliverable> ProjectDeliverables => Set<ProjectDeliverable>();
    public DbSet<ProjectDeliverableTask> ProjectDeliverableTasks => Set<ProjectDeliverableTask>();
    public DbSet<ProjectHealthCheck> ProjectHealthChecks => Set<ProjectHealthCheck>();
    public DbSet<ProjectScore> ProjectScores => Set<ProjectScore>();
    public DbSet<ProjectStatusHistory> ProjectStatusHistory => Set<ProjectStatusHistory>();
    public DbSet<ProjectTask> ProjectTasks => Set<ProjectTask>();
    public DbSet<ProjectTaskDependency> ProjectTaskDependencies => Set<ProjectTaskDependency>();
    public DbSet<PpmTeam> PpmTeams => Set<PpmTeam>();
    public DbSet<PpmStrategicTheme> PpmStrategicThemes => Set<PpmStrategicTheme>();
    public DbSet<StrategicInitiative> StrategicInitiatives => Set<StrategicInitiative>();
    public DbSet<ProjectLifecycle> ProjectLifecycles => Set<ProjectLifecycle>();
    public DbSet<ProjectStage> ProjectStages => Set<ProjectStage>();
    public DbSet<ScoringModelFamily> ScoringModelFamilies => Set<ScoringModelFamily>();
    public DbSet<ScoringModel> ScoringModels => Set<ScoringModel>();

    #endregion IProjectPortfolioManagementDbContext

    #region IDemandManagementDbContext

    public DbSet<IntakeChannel> IntakeChannels => Set<IntakeChannel>();
    public DbSet<IntakeDesk> IntakeDesks => Set<IntakeDesk>();
    public DbSet<IntakeRequest> IntakeRequests => Set<IntakeRequest>();
    public DbSet<IntakeRequestTagCategory> IntakeRequestTagCategories => Set<IntakeRequestTagCategory>();
    public DbSet<IntakeRequestTag> IntakeRequestTags => Set<IntakeRequestTag>();
    public DbSet<DemandProject> DemandProjects => Set<DemandProject>();
    public DbSet<DemandProjectDeliverable> DemandProjectDeliverables => Set<DemandProjectDeliverable>();
    public DbSet<DemandEstimationScale> DemandEstimationScales => Set<DemandEstimationScale>();

    IQueryable<Employee> IDemandManagementDbContext.Employees => Employees.AsNoTracking();

    IQueryable<StatusTransition> IDemandManagementDbContext.IntakeRequestStatusTransitions =>
        StatusTransitions.AsNoTracking().Where(t => t.OwnerType == DemandManagementWorkflowOwners.IntakeRequest.Key);

    IQueryable<ScoringModelFamily> IDemandManagementDbContext.ScoringModelFamilies => ScoringModelFamilies.AsNoTracking();

    IQueryable<ScoringModel> IDemandManagementDbContext.ScoringModels => ScoringModels.AsNoTracking();

    #endregion IDemandManagementDbContext

    #region IStrategicManagement

    public DbSet<Strategy> Strategies => Set<Strategy>();
    public DbSet<StrategicTheme> StrategicThemes => Set<StrategicTheme>();
    public DbSet<Vision> Visions => Set<Vision>();

    #endregion IStrategicManagement

    #region IWork

    public DbSet<WorkTypeHierarchy> WorkTypeHierarchies => Set<WorkTypeHierarchy>();
    public DbSet<WorkItemReference> WorkItemReferences => Set<WorkItemReference>();
    public DbSet<WorkItem> WorkItems => Set<WorkItem>();
    public DbSet<WorkItemDependency> WorkItemDependencies => Set<WorkItemDependency>();
    public DbSet<WorkItemHierarchy> WorkItemHierarchies => Set<WorkItemHierarchy>();
    public DbSet<WorkItemStateHistory> WorkItemStateHistory => Set<WorkItemStateHistory>();
    public DbSet<WorkItemSourceRevision> WorkItemSourceRevisions => Set<WorkItemSourceRevision>();
    public DbSet<WorkItemRevisionFill> WorkItemRevisionFills => Set<WorkItemRevisionFill>();
    public DbSet<Iteration> Iterations => Set<Iteration>();
    public DbSet<LegacyWorkStatusDescription> LegacyWorkStatusDescriptions => Set<LegacyWorkStatusDescription>();
    public DbSet<WorkExternalSystem> WorkExternalSystems => Set<WorkExternalSystem>();
    public DbSet<WorkProcess> WorkProcesses => Set<WorkProcess>();
    public DbSet<WorkProject> WorkProjects => Set<WorkProject>();
    public DbSet<Workspace> Workspaces => Set<Workspace>();
    public DbSet<WorkTeam> WorkTeams => Set<WorkTeam>();
    public DbSet<WorkType> WorkTypes => Set<WorkType>();

    async Task<IUnitOfWork> IFeatureManagementDbContext.BeginModuleSwitchChange(CancellationToken cancellationToken)
    {
        var unitOfWork = await BeginUnitOfWork(cancellationToken);

        // Held as a range, so a switch another request is adding is waited for too.
        if (Database.IsRelational())
        {
            await Database
                .SqlQuery<Guid>($@"
                    SELECT [Id] AS [Value]
                    FROM [FeatureManagement].[ModuleSwitches] WITH (UPDLOCK, HOLDLOCK)")
                .ToListAsync(cancellationToken);
        }

        return unitOfWork;
    }

    async Task<IUnitOfWork> IWorkDbContext.BeginUnitOfWork(CancellationToken cancellationToken) =>
        await BeginUnitOfWork(cancellationToken);

    async Task<IUnitOfWork> IProjectPortfolioManagementDbContext.BeginUnitOfWork(CancellationToken cancellationToken) =>
        await BeginUnitOfWork(cancellationToken);

    /// <summary>Takes an update lock on the project's row, held until the open transaction ends.</summary>
    async Task IProjectPortfolioManagementDbContext.LockProjectPlan(Guid projectId, CancellationToken cancellationToken) =>
        await Database
            .SqlQuery<Guid>($@"
                SELECT [Id] AS [Value]
                FROM [Ppm].[Projects] WITH (UPDLOCK, ROWLOCK)
                WHERE [Id] = {projectId}")
            .ToListAsync(cancellationToken);

    public IQueryable<WorkItem> SearchWorkItems(string searchTerm, WorkTypeTier? tier, int top)
    {
        var query = HasFullTextWord(searchTerm) && IsFtsAvailable()
            ? SearchWorkItemsFts(searchTerm)
            : SearchWorkItemsLike(searchTerm);

        if (tier.HasValue)
            query = query.Where(e => e.Type.Level!.Tier == tier.Value);

        return query
            .OrderBy(e => EF.Property<string>(e, "KeyPrefix"))
            .ThenBy(e => EF.Property<int>(e, "KeyNumber"))
            .Take(top);
    }

    private IQueryable<WorkItem> SearchWorkItemsFts(string searchTerm)
    {
        var ftsTerm = ToFullTextPrefixTerm(searchTerm);
        // Full-text search applies to Title only. Key is a value-converted value object,
        // which the FTS translator cannot reference; search it (and the parent's key) with
        // LIKE against the indexed varchar column instead.
        return WorkItems
            .Where(e => EF.Functions.Contains(e.Title, ftsTerm)
                || ((string)e.Key).Contains(searchTerm)
                || (e.ParentId.HasValue && ((string)e.Parent!.Key).Contains(searchTerm)));
    }

    private IQueryable<WorkItem> SearchWorkItemsLike(string searchTerm)
    {
        return WorkItems
            .Where(e => e.Title.Contains(searchTerm)
                || ((string)e.Key).Contains(searchTerm)
                || (e.ParentId.HasValue && ((string)e.Parent!.Key).Contains(searchTerm)));
    }

    /// <summary>
    /// The full-text <c>CONTAINS</c> condition matching <paramref name="searchTerm"/> as a phrase prefix. A quote in
    /// the term is doubled, as the full-text grammar escapes one inside a quoted phrase; left alone it ends the phrase
    /// early and the rest fails to parse, failing the whole search.
    /// </summary>
    internal static string ToFullTextPrefixTerm(string searchTerm) =>
        $"\"{searchTerm.Replace("\"", "\"\"")}*\"";

    /// <summary>
    /// Whether <paramref name="searchTerm"/> holds a letter or digit, which the full-text word breaker keeps. A term of
    /// punctuation alone leaves <c>CONTAINS</c> an empty phrase, which SQL Server refuses with an error rather than
    /// matching nothing, so such a term is searched with LIKE instead.
    /// </summary>
    internal static bool HasFullTextWord(string searchTerm) =>
        searchTerm.Any(char.IsLetterOrDigit);

    #endregion IWork

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.HasDefaultSchema(SchemaNames.Work);
    }

    private bool IsFtsAvailable()
    {
        if (!Database.IsSqlServer()) return false;
        var connectionString = Database.GetConnectionString() ?? string.Empty;
        // The engine being installed is not enough: the conditional migration may have skipped
        // index creation (e.g. migrated on a non-FTS instance, later moved to an FTS-enabled one).
        // Require the physical full-text index to exist, otherwise fall back to LIKE.
        return _ftsAvailabilityCache.GetOrAdd(connectionString, _ =>
            Database.SqlQuery<int>($@"SELECT CASE WHEN FULLTEXTSERVICEPROPERTY('IsFullTextInstalled') = 1
                AND EXISTS (SELECT 1 FROM sys.fulltext_indexes WHERE object_id = OBJECT_ID('Work.WorkItems'))
                THEN 1 ELSE 0 END AS Value").FirstOrDefault() == 1);
    }
}