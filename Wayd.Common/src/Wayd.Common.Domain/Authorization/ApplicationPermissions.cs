using System.Collections.ObjectModel;

namespace Wayd.Common.Domain.Authorization;

public static class ApplicationAction
{
    // Common
    public const string View = nameof(View);
    public const string Search = nameof(Search);
    public const string Create = nameof(Create);
    public const string Update = nameof(Update);
    public const string Delete = nameof(Delete);
    public const string Manage = nameof(Manage);

    /// <summary>
    /// Domain-wide administrative standing. Distinct from <see cref="Manage"/>, which is CRUD shorthand
    /// on a single resource: Administer waives per-record membership requirements across a whole domain.
    /// Where a domain gates a change on a resource permission plus membership, as PPM does, it never
    /// substitutes for that permission — a holder still needs e.g. Permissions.Projects.Update to reach a
    /// project endpoint. Where membership alone is the grant, as on Demand Management's desks, it is the top
    /// role on every container.
    /// </summary>
    public const string Administer = nameof(Administer);

    public const string Import = nameof(Import);
    public const string Export = nameof(Export);
    public const string Generate = nameof(Generate);
    public const string Clean = nameof(Clean);
    public const string Run = nameof(Run);

    // Specific
    public const string ManageTeamMemberships = nameof(ManageTeamMemberships);
    public const string ManageProjectWorkItems = nameof(ManageProjectWorkItems);

    /// <summary>
    /// Holds the user to the elevated per-user rate limit instead of the standard one. Meant for automation and
    /// service accounts whose steady traffic outgrows what a person needs, without making them admins.
    /// </summary>
    public const string Elevated = nameof(Elevated);
}

public static class ApplicationResource
{
    public const string BackgroundJobs = nameof(BackgroundJobs);

    public const string Messaging = nameof(Messaging);

    public const string Imports = nameof(Imports);

    public const string Users = nameof(Users);
    public const string UserRoles = nameof(UserRoles);
    public const string Roles = nameof(Roles);
    public const string PrivilegedUsers = nameof(PrivilegedUsers);
    public const string AccessElevations = nameof(AccessElevations);
    public const string Permissions = nameof(Permissions);
    public const string OidcProviders = nameof(OidcProviders);
    public const string RateLimits = nameof(RateLimits);

    public const string ScoringModels = nameof(ScoringModels);

    public const string StatusWorkflows = nameof(StatusWorkflows);

    public const string Connections = nameof(Connections);
    public const string Connectors = nameof(Connectors);

    public const string Employees = nameof(Employees);
    public const string BusinessOrganizations = nameof(BusinessOrganizations);
    public const string Teams = nameof(Teams);
    public const string TeamMemberRoles = nameof(TeamMemberRoles);
    public const string EmployeeTimeAway = nameof(EmployeeTimeAway);
    public const string HolidayCalendars = nameof(HolidayCalendars);

    public const string PlanningIntervals = nameof(PlanningIntervals);
    public const string PlanningIntervalObjectives = nameof(PlanningIntervalObjectives);
    public const string Risks = nameof(Risks);
    public const string Roadmaps = nameof(Roadmaps);
    public const string Iterations = nameof(Iterations);
    public const string PokerSessions = nameof(PokerSessions);
    public const string EstimationScales = nameof(EstimationScales);
    public const string StoryMaps = nameof(StoryMaps);

    public const string ProjectPortfolioManagement = nameof(ProjectPortfolioManagement);
    public const string ExpenditureCategories = nameof(ExpenditureCategories);
    public const string ProjectPortfolios = nameof(ProjectPortfolios);
    public const string Projects = nameof(Projects);
    public const string Programs = nameof(Programs);
    public const string PpmStrategicThemes = nameof(PpmStrategicThemes);
    public const string StrategicInitiatives = nameof(StrategicInitiatives);
    public const string ProjectLifecycles = nameof(ProjectLifecycles);

    public const string DemandManagement = nameof(DemandManagement);
    public const string IntakeRequests = nameof(IntakeRequests);

    public const string Kpis = nameof(Kpis);

    public const string Products = nameof(Products);
    public const string ProductTypes = nameof(ProductTypes);
    public const string ProductTagCategories = nameof(ProductTagCategories);
    public const string IncidentSeveritySets = nameof(IncidentSeveritySets);
    public const string Incidents = nameof(Incidents);

    // One resource for the whole engineering chain — versions, packages, deployments. They are not
    // three features but one causal story: a version is cut, it goes into a package, the package
    // deploys. Someone who could see deployments but not packages would see that something reached
    // production with no way to learn what was in it, which is a broken page rather than a narrower
    // permission.
    public const string Delivery = nameof(Delivery);

    // The product announcement, kept apart because the audience is: a product manager drafting
    // "Wayd 2026.07" is a different person from whoever records that the pipeline ran.
    public const string Releases = nameof(Releases);

    public const string DeploymentEnvironments = nameof(DeploymentEnvironments);
    public const string DeliveryMetrics = nameof(DeliveryMetrics);

    public const string StrategicThemes = nameof(StrategicThemes);
    public const string Strategies = nameof(Strategies);
    public const string Visions = nameof(Visions);

    public const string WorkTypeTiers = nameof(WorkTypeTiers);
    public const string WorkTypeLevels = nameof(WorkTypeLevels);
    public const string Workspaces = nameof(Workspaces);
    public const string WorkItems = nameof(WorkItems);
    public const string WorkProcesses = nameof(WorkProcesses);
    public const string WorkStatusCategories = nameof(WorkStatusCategories);
    public const string WorkTypes = nameof(WorkTypes);

    public const string HealthChecks = nameof(HealthChecks);

    public const string FeatureFlags = nameof(FeatureFlags);

    public const string SystemSettings = nameof(SystemSettings);
}

public static class ApplicationPermissions
{
    private static readonly ApplicationPermission[] _common = [];

    private const string ApplicationCategory = "Application";
    private static readonly ApplicationPermission[] _application =
    [
        new ("View Scoring Models", ApplicationAction.View, ApplicationResource.ScoringModels, ApplicationCategory),
        new ("Create Scoring Models", ApplicationAction.Create, ApplicationResource.ScoringModels, ApplicationCategory),
        new ("Update Scoring Models", ApplicationAction.Update, ApplicationResource.ScoringModels, ApplicationCategory),
        new ("Delete Scoring Models", ApplicationAction.Delete, ApplicationResource.ScoringModels, ApplicationCategory),

        new ("View Status Workflows", ApplicationAction.View, ApplicationResource.StatusWorkflows, ApplicationCategory),
        new ("Create Status Workflows", ApplicationAction.Create, ApplicationResource.StatusWorkflows, ApplicationCategory),
        new ("Update Status Workflows", ApplicationAction.Update, ApplicationResource.StatusWorkflows, ApplicationCategory),
        new ("Delete Status Workflows", ApplicationAction.Delete, ApplicationResource.StatusWorkflows, ApplicationCategory),

        new("View Feature Flags", ApplicationAction.View, ApplicationResource.FeatureFlags, ApplicationCategory),
        new("Update Feature Flags", ApplicationAction.Update, ApplicationResource.FeatureFlags, ApplicationCategory),

        new("View System Settings", ApplicationAction.View, ApplicationResource.SystemSettings, ApplicationCategory),
        new("Update System Settings", ApplicationAction.Update, ApplicationResource.SystemSettings, ApplicationCategory),
    ];

    private const string BackgroundJobsCategory = "Background Jobs";
    private static readonly ApplicationPermission[] _backgroundJobs =
    [
        new("View Background Jobs", ApplicationAction.View, ApplicationResource.BackgroundJobs, BackgroundJobsCategory),
        new("Create Background Jobs", ApplicationAction.Create, ApplicationResource.BackgroundJobs, BackgroundJobsCategory),
        new("Run Background Jobs", ApplicationAction.Run, ApplicationResource.BackgroundJobs, BackgroundJobsCategory),
        new("Delete Background Jobs. This includes deleting jobs and removing recurring registrations.", ApplicationAction.Delete, ApplicationResource.BackgroundJobs, BackgroundJobsCategory)
    ];

    private const string MessagingCategory = "Messaging";
    private static readonly ApplicationPermission[] _messaging =
    [
        new("View Messaging. This includes the outbox, incoming envelopes, and dead letter queue.", ApplicationAction.View, ApplicationResource.Messaging, MessagingCategory),
        new("Replay Dead Letter Messages", ApplicationAction.Run, ApplicationResource.Messaging, MessagingCategory),
        new("Discard Dead Letter Messages", ApplicationAction.Delete, ApplicationResource.Messaging, MessagingCategory),
    ];

    private const string ImportsCategory = "Imports";
    private static readonly ApplicationPermission[] _imports =
    [
        // Oversight for someone who watches the import queue without submitting files themselves. It is
        // not needed to see your own imports — being allowed to submit a kind of file already entitles
        // you to see how it went — and it is read-only: acting on a run still needs whatever permission
        // gates submitting that kind of file.
        new("View every import, including types you cannot submit yourself. Read-only.", ApplicationAction.View, ApplicationResource.Imports, ImportsCategory),
    ];

    private const string IdentityCategory = "Identity";
    private static readonly ApplicationPermission[] _identity =
    [
        new("View Users", ApplicationAction.View, ApplicationResource.Users, IdentityCategory),
        new("Create Users", ApplicationAction.Create, ApplicationResource.Users, IdentityCategory),
        new("Update Users", ApplicationAction.Update, ApplicationResource.Users, IdentityCategory),

        new("View UserRoles", ApplicationAction.View, ApplicationResource.UserRoles, IdentityCategory),
        new("Update UserRoles", ApplicationAction.Update, ApplicationResource.UserRoles, IdentityCategory),

        new("View Roles", ApplicationAction.View, ApplicationResource.Roles, IdentityCategory),
        new("Manage Roles", ApplicationAction.Manage, ApplicationResource.Roles, IdentityCategory, IsPrivileged: true),

        // Lets user administration reach the accounts holding a privileged permission, and grant the roles that
        // carry one; without it, both are refused whatever else the caller holds.
        new("Manage Privileged Users", ApplicationAction.Manage, ApplicationResource.PrivilegedUsers, IdentityCategory, IsPrivileged: true),

        new("View Admin Access. This shows who turned on admin access, when, for which areas and why.", ApplicationAction.View, ApplicationResource.AccessElevations, IdentityCategory),

        new("View Permissions", ApplicationAction.View, ApplicationResource.Permissions, IdentityCategory),

        new("View OIDC Providers", ApplicationAction.View, ApplicationResource.OidcProviders, IdentityCategory),
        new("Create OIDC Providers", ApplicationAction.Create, ApplicationResource.OidcProviders, IdentityCategory, IsPrivileged: true),
        new("Update OIDC Providers", ApplicationAction.Update, ApplicationResource.OidcProviders, IdentityCategory, IsPrivileged: true),
        new("Delete OIDC Providers", ApplicationAction.Delete, ApplicationResource.OidcProviders, IdentityCategory, IsPrivileged: true),

        new("Elevated Rate Limits", ApplicationAction.Elevated, ApplicationResource.RateLimits, IdentityCategory),
    ];

    private const string IntegrationsCategory = "Integrations";
    private static readonly ApplicationPermission[] _appIntegration =
    [
        new("View Connections", ApplicationAction.View, ApplicationResource.Connections, IntegrationsCategory),
        new("Create Connections", ApplicationAction.Create, ApplicationResource.Connections, IntegrationsCategory),
        new("Update Connections", ApplicationAction.Update, ApplicationResource.Connections, IntegrationsCategory),
        new("Delete Connections", ApplicationAction.Delete, ApplicationResource.Connections, IntegrationsCategory),

        new("View Connectors", ApplicationAction.View, ApplicationResource.Connectors, IntegrationsCategory),
    ];

    private const string HealthCategory = "Health";
    private static readonly ApplicationPermission[] _healthChecks =
    [
        new("View Health Checks", ApplicationAction.View, ApplicationResource.HealthChecks, HealthCategory),
        new("Create Health Checks", ApplicationAction.Create, ApplicationResource.HealthChecks, HealthCategory),
        new("Update Health Checks", ApplicationAction.Update, ApplicationResource.HealthChecks, HealthCategory),
    ];

    private const string DemandManagementCategory = "Demand Management";
    private static readonly ApplicationPermission[] _demandManagement =
    [
        // Submitting, and reading and replying to a request one is the requester, submitter or a participant
        // of, need no claim; acting on a desk's requests is granted by membership of the desk. View browses
        // requests on desks the holder is not on, narrowed by each desk's visibility.
        new("View Intake Requests", ApplicationAction.View, ApplicationResource.IntakeRequests, DemandManagementCategory),
        // Sets Demand Management up: creates desks, manages channels and tags, and imports requests. It shows no
        // request, so it needs no elevation.
        new("Manage Demand Management Setup", ApplicationAction.Manage, ApplicationResource.DemandManagement, DemandManagementCategory),
        // The Demand Management Admin: deletes desks, sets their visibility, names Desk Admins, and acts as Desk
        // Admin on every desk.
        new("Administer Demand Management", ApplicationAction.Administer, ApplicationResource.IntakeRequests, DemandManagementCategory, ElevationArea: Authorization.ElevationArea.DemandManagement),
    ];

    private const string KpisCategory = "KPIs";
    private static readonly ApplicationPermission[] _kpis =
    [
        // Reading a record's KPIs needs only what reading the record needs, and changing them is granted by the
        // record's own rule, such as membership of a team. Administer changes any record's KPIs and manages the
        // organization's KPI categories.
        new("Administer KPIs", ApplicationAction.Administer, ApplicationResource.Kpis, KpisCategory),
    ];

    // Employees are part of the platform, not of Organization: every module refers to them.
    private const string EmployeesCategory = "Employees";
    private static readonly ApplicationPermission[] _employees =
    [
        new("View Employees", ApplicationAction.View, ApplicationResource.Employees, EmployeesCategory),
        new("Create Employees", ApplicationAction.Create, ApplicationResource.Employees, EmployeesCategory),
        new("Update Employees", ApplicationAction.Update, ApplicationResource.Employees, EmployeesCategory),
        new("Delete Employees", ApplicationAction.Delete, ApplicationResource.Employees, EmployeesCategory),
        new("Import Employees", ApplicationAction.Import, ApplicationResource.Employees, EmployeesCategory),
    ];

    // Part of the platform, as employees are, and apart from any module's permissions. Holding one says nothing about
    // which records a person may see: a business organization restricts nothing.
    private const string BusinessOrganizationsCategory = "Business Organizations";
    private static readonly ApplicationPermission[] _businessOrganizations =
    [
        new("View Business Organizations", ApplicationAction.View, ApplicationResource.BusinessOrganizations, BusinessOrganizationsCategory),
        new("Create, update, move, end, delete and import Business Organizations and their organization types", ApplicationAction.Manage, ApplicationResource.BusinessOrganizations, BusinessOrganizationsCategory),
    ];

    private const string OrganizationCategory = "Organization";
    private static readonly ApplicationPermission[] _organization =
    [
        // Time away is availability, which feeds team capacity, so it stays here rather than with Employees.
        // An employee records their own time away, and so does anyone they report up to, with no permission.
        // This one is for everyone else: people with no manager here, and time away recorded on someone's behalf.
        new("Manage Employee Time Away", ApplicationAction.Manage, ApplicationResource.EmployeeTimeAway, OrganizationCategory, IsRoot: true),

        new("View Teams and Teams of Teams", ApplicationAction.View, ApplicationResource.Teams, OrganizationCategory),
        new("Create Teams", ApplicationAction.Create, ApplicationResource.Teams, OrganizationCategory),
        // Changing how much of a person's time a team has also needs membership of that team or of the team
        // of teams above it; Administer waives that membership, never this permission.
        new("Update Teams", ApplicationAction.Update, ApplicationResource.Teams, OrganizationCategory),
        new("Administer Teams", ApplicationAction.Administer, ApplicationResource.Teams, OrganizationCategory),
        new("Manage Team Memberships.  This includes adding, updating, and removing team memberships.", ApplicationAction.ManageTeamMemberships, ApplicationResource.Teams, OrganizationCategory),
        new("Delete Teams", ApplicationAction.Delete, ApplicationResource.Teams, OrganizationCategory),
        new("Import Teams and Teams of Teams", ApplicationAction.Import, ApplicationResource.Teams, OrganizationCategory),

        new("View Team Member Roles", ApplicationAction.View, ApplicationResource.TeamMemberRoles, OrganizationCategory),
        new("Create Team Member Roles", ApplicationAction.Create, ApplicationResource.TeamMemberRoles, OrganizationCategory),
        new("Update Team Member Roles", ApplicationAction.Update, ApplicationResource.TeamMemberRoles, OrganizationCategory),
        new("Delete Team Member Roles", ApplicationAction.Delete, ApplicationResource.TeamMemberRoles, OrganizationCategory),

        new("View Holiday Calendars", ApplicationAction.View, ApplicationResource.HolidayCalendars, OrganizationCategory),
        new("Create Holiday Calendars", ApplicationAction.Create, ApplicationResource.HolidayCalendars, OrganizationCategory),
        new("Update Holiday Calendars and their holidays", ApplicationAction.Update, ApplicationResource.HolidayCalendars, OrganizationCategory),
        new("Delete Holiday Calendars", ApplicationAction.Delete, ApplicationResource.HolidayCalendars, OrganizationCategory),
    ];

    private const string PlanningCategory = "Planning";
    private static readonly ApplicationPermission[] _planning =
    [
        new("View Planning Intervals", ApplicationAction.View, ApplicationResource.PlanningIntervals, PlanningCategory),
        new("Create Planning Intervals", ApplicationAction.Create, ApplicationResource.PlanningIntervals, PlanningCategory),
        new("Update Planning Intervals", ApplicationAction.Update, ApplicationResource.PlanningIntervals, PlanningCategory),
        new("Delete Planning Intervals", ApplicationAction.Delete, ApplicationResource.PlanningIntervals, PlanningCategory),
        new("Import Planning Intervals", ApplicationAction.Import, ApplicationResource.PlanningIntervals, PlanningCategory),

        new("View Planning Interval Objectives", ApplicationAction.View, ApplicationResource.PlanningIntervalObjectives, PlanningCategory),
        new("Create, update, and delete Planning Interval Objectives", ApplicationAction.Manage, ApplicationResource.PlanningIntervalObjectives, PlanningCategory),
        new("Import Planning Interval Objectives", ApplicationAction.Import, ApplicationResource.PlanningIntervalObjectives, PlanningCategory),

        new("View Risks", ApplicationAction.View, ApplicationResource.Risks, PlanningCategory),
        new("Create Risks", ApplicationAction.Create, ApplicationResource.Risks, PlanningCategory),
        new("Update Risks", ApplicationAction.Update, ApplicationResource.Risks, PlanningCategory),
        new("Delete Risks", ApplicationAction.Delete, ApplicationResource.Risks, PlanningCategory),
        new("Import Risks", ApplicationAction.Import, ApplicationResource.Risks, PlanningCategory),

        // No Update or Delete: a roadmap's owners manage it and its items. Administer lets someone see and manage any
        // roadmap, private ones included.
        new("View Roadmaps", ApplicationAction.View, ApplicationResource.Roadmaps, PlanningCategory),
        new("Create Roadmaps", ApplicationAction.Create, ApplicationResource.Roadmaps, PlanningCategory),
        new("Administer Roadmaps", ApplicationAction.Administer, ApplicationResource.Roadmaps, PlanningCategory, ElevationArea: Authorization.ElevationArea.Roadmaps),

        // No Update or Delete: a session's facilitators run it. Administer lets someone see and run any session,
        // private ones included.
        new("View Poker Sessions", ApplicationAction.View, ApplicationResource.PokerSessions, PlanningCategory),
        new("Create Poker Sessions", ApplicationAction.Create, ApplicationResource.PokerSessions, PlanningCategory),
        new("Administer Poker Sessions", ApplicationAction.Administer, ApplicationResource.PokerSessions, PlanningCategory, ElevationArea: Authorization.ElevationArea.PlanningPoker),

        // No Update or Delete: a map's owners manage it, and its visibility and edit access decide who changes its
        // content. Administer lets someone see, edit and manage any map, private ones included.
        new("View Story Maps", ApplicationAction.View, ApplicationResource.StoryMaps, PlanningCategory),
        new("Create Story Maps", ApplicationAction.Create, ApplicationResource.StoryMaps, PlanningCategory),
        new("Administer Story Maps", ApplicationAction.Administer, ApplicationResource.StoryMaps, PlanningCategory, ElevationArea: Authorization.ElevationArea.StoryMaps),

        new("View Estimation Scales", ApplicationAction.View, ApplicationResource.EstimationScales, PlanningCategory),
        new("Create Estimation Scales", ApplicationAction.Create, ApplicationResource.EstimationScales, PlanningCategory),
        new("Update Estimation Scales", ApplicationAction.Update, ApplicationResource.EstimationScales, PlanningCategory),
        new("Delete Estimation Scales", ApplicationAction.Delete, ApplicationResource.EstimationScales, PlanningCategory),
    ];

    private const string PpmCategory = "Project Portfolio Management";
    private static readonly ApplicationPermission[] _projectPortfolioManagement =
    [
        // Domain-wide delivery-leadership authority. Substitutes for role membership (project, program, or
        // portfolio Owner/Manager) anywhere in PPM — it does NOT substitute for the resource permission
        // itself, so a holder still needs e.g. Permissions.Projects.Update to reach a project endpoint.
        new ("Administer Project Portfolio Management", ApplicationAction.Administer, ApplicationResource.ProjectPortfolioManagement, PpmCategory),

        new ("View Expenditure Categories", ApplicationAction.View, ApplicationResource.ExpenditureCategories, PpmCategory),
        new ("Create Expenditure Categories", ApplicationAction.Create, ApplicationResource.ExpenditureCategories, PpmCategory),
        new ("Update Expenditure Categories", ApplicationAction.Update, ApplicationResource.ExpenditureCategories, PpmCategory),
        new ("Delete Expenditure Categories", ApplicationAction.Delete, ApplicationResource.ExpenditureCategories, PpmCategory),

        new ("View PPM Strategic Themes", ApplicationAction.View, ApplicationResource.PpmStrategicThemes, PpmCategory),

        new ("View Portfolios", ApplicationAction.View, ApplicationResource.ProjectPortfolios, PpmCategory),
        new ("Create Portfolios", ApplicationAction.Create, ApplicationResource.ProjectPortfolios, PpmCategory),
        new ("Update Portfolios", ApplicationAction.Update, ApplicationResource.ProjectPortfolios, PpmCategory),
        new ("Delete Portfolios", ApplicationAction.Delete, ApplicationResource.ProjectPortfolios, PpmCategory),
        new ("Import Portfolios", ApplicationAction.Import, ApplicationResource.ProjectPortfolios, PpmCategory),

        new ("View Programs", ApplicationAction.View, ApplicationResource.Programs, PpmCategory),
        new ("Create Programs", ApplicationAction.Create, ApplicationResource.Programs, PpmCategory),
        new ("Update Programs", ApplicationAction.Update, ApplicationResource.Programs, PpmCategory),
        new ("Delete Programs", ApplicationAction.Delete, ApplicationResource.Programs, PpmCategory),
        new ("Import Programs", ApplicationAction.Import, ApplicationResource.Programs, PpmCategory),

        new ("View Projects", ApplicationAction.View, ApplicationResource.Projects, PpmCategory),
        new ("Create Projects", ApplicationAction.Create, ApplicationResource.Projects, PpmCategory),
        new ("Update Projects", ApplicationAction.Update, ApplicationResource.Projects, PpmCategory),
        new ("Delete Projects", ApplicationAction.Delete, ApplicationResource.Projects, PpmCategory),
        new ("Import Projects", ApplicationAction.Import, ApplicationResource.Projects, PpmCategory),
        new ("Manage Project Work Items", ApplicationAction.ManageProjectWorkItems, ApplicationResource.Projects, PpmCategory),

        new ("View Strategic Initiatives", ApplicationAction.View, ApplicationResource.StrategicInitiatives, PpmCategory),
        new ("Create Strategic Initiatives", ApplicationAction.Create, ApplicationResource.StrategicInitiatives, PpmCategory),
        new ("Update Strategic Initiatives", ApplicationAction.Update, ApplicationResource.StrategicInitiatives, PpmCategory),
        new ("Delete Strategic Initiatives", ApplicationAction.Delete, ApplicationResource.StrategicInitiatives, PpmCategory),
        new ("Import Strategic Initiatives", ApplicationAction.Import, ApplicationResource.StrategicInitiatives, PpmCategory),

        new ("View Project Lifecycles", ApplicationAction.View, ApplicationResource.ProjectLifecycles, PpmCategory),
        new ("Create Project Lifecycles", ApplicationAction.Create, ApplicationResource.ProjectLifecycles, PpmCategory),
        new ("Update Project Lifecycles", ApplicationAction.Update, ApplicationResource.ProjectLifecycles, PpmCategory),
        new ("Delete Project Lifecycles", ApplicationAction.Delete, ApplicationResource.ProjectLifecycles, PpmCategory),
    ];

    private const string StrategicManagementCategory = "Strategic Management";
    private static readonly ApplicationPermission[] _strategicManagement =
    [
        new ("View Strategic Themes", ApplicationAction.View, ApplicationResource.StrategicThemes, StrategicManagementCategory),
        new ("Create Strategic Themes", ApplicationAction.Create, ApplicationResource.StrategicThemes, StrategicManagementCategory),
        new ("Update Strategic Themes", ApplicationAction.Update, ApplicationResource.StrategicThemes, StrategicManagementCategory),
        new ("Delete Strategic Themes", ApplicationAction.Delete, ApplicationResource.StrategicThemes, StrategicManagementCategory),
        new ("Import Strategic Themes", ApplicationAction.Import, ApplicationResource.StrategicThemes, StrategicManagementCategory),

        new ("View Strategies", ApplicationAction.View, ApplicationResource.Strategies, StrategicManagementCategory),
        new ("Create Strategies", ApplicationAction.Create, ApplicationResource.Strategies, StrategicManagementCategory),
        new ("Update Strategies", ApplicationAction.Update, ApplicationResource.Strategies, StrategicManagementCategory),
        new ("Delete Strategies", ApplicationAction.Delete, ApplicationResource.Strategies, StrategicManagementCategory),

        new ("View Visions", ApplicationAction.View, ApplicationResource.Visions, StrategicManagementCategory),
        new ("Create Visions", ApplicationAction.Create, ApplicationResource.Visions, StrategicManagementCategory),
        new ("Update Visions", ApplicationAction.Update, ApplicationResource.Visions, StrategicManagementCategory),
        new ("Delete Visions", ApplicationAction.Delete, ApplicationResource.Visions, StrategicManagementCategory),
    ];

    private const string WorkManagementCategory = "Work Management";
    private static readonly ApplicationPermission[] _work =
    [
        new("View work type tiers", ApplicationAction.View, ApplicationResource.WorkTypeTiers, WorkManagementCategory),

        new("View work type levels", ApplicationAction.View, ApplicationResource.WorkTypeLevels, WorkManagementCategory),
        new("Create work type levels", ApplicationAction.Create, ApplicationResource.WorkTypeLevels, WorkManagementCategory),
        new("Update work type levels", ApplicationAction.Update, ApplicationResource.WorkTypeLevels, WorkManagementCategory),
        new("Delete work type levels", ApplicationAction.Delete, ApplicationResource.WorkTypeLevels, WorkManagementCategory),

        new("View Workspaces", ApplicationAction.View, ApplicationResource.Workspaces, WorkManagementCategory),
        new("Create Workspaces", ApplicationAction.Create, ApplicationResource.Workspaces, WorkManagementCategory),
        new("Update Workspaces", ApplicationAction.Update, ApplicationResource.Workspaces, WorkManagementCategory),
        new("Delete Workspaces", ApplicationAction.Delete, ApplicationResource.Workspaces, WorkManagementCategory),

        new("View Iterations", ApplicationAction.View, ApplicationResource.Iterations, WorkManagementCategory),
        // Starting, completing and reopening a sprint also needs membership of its team or of the team of
        // teams above it; Administer waives that membership, never this permission.
        new("Update Iterations", ApplicationAction.Update, ApplicationResource.Iterations, WorkManagementCategory),
        new("Administer Iterations", ApplicationAction.Administer, ApplicationResource.Iterations, WorkManagementCategory),

        new("View WorkItems", ApplicationAction.View, ApplicationResource.WorkItems, WorkManagementCategory),
        new("Create WorkItems", ApplicationAction.Create, ApplicationResource.WorkItems, WorkManagementCategory),
        new("Update WorkItems", ApplicationAction.Update, ApplicationResource.WorkItems, WorkManagementCategory),
        new("Delete WorkItems", ApplicationAction.Delete, ApplicationResource.WorkItems, WorkManagementCategory),

        new("View WorkTypes", ApplicationAction.View, ApplicationResource.WorkProcesses, WorkManagementCategory),
        new("Create WorkTypes", ApplicationAction.Create, ApplicationResource.WorkProcesses, WorkManagementCategory),
        new("Update WorkTypes", ApplicationAction.Update, ApplicationResource.WorkProcesses, WorkManagementCategory),
        new("Delete WorkTypes", ApplicationAction.Delete, ApplicationResource.WorkProcesses, WorkManagementCategory),

        new("View WorkStatusCategories", ApplicationAction.View, ApplicationResource.WorkStatusCategories, WorkManagementCategory),

        new("View WorkTypes", ApplicationAction.View, ApplicationResource.WorkTypes, WorkManagementCategory),
        new("Create WorkTypes", ApplicationAction.Create, ApplicationResource.WorkTypes, WorkManagementCategory),
        new("Update WorkTypes", ApplicationAction.Update, ApplicationResource.WorkTypes, WorkManagementCategory),
        new("Delete WorkTypes", ApplicationAction.Delete, ApplicationResource.WorkTypes, WorkManagementCategory),
    ];

    private const string ProductManagementCategory = "Product Management";

    // Its own category, matching the Delivery schema these tables already live in: if delivery ever
    // becomes its own module, the permissions move with it rather than being regrouped.
    private const string DeliveryCategory = "Delivery";
    private static readonly ApplicationPermission[] _productManagement =
    [
        // No Administer counterpart: unlike PPM, changing a product needs the permission claim alone.
        // Nothing here is gated on membership of the record, so there is no membership to waive.
        new ("View Products", ApplicationAction.View, ApplicationResource.Products, ProductManagementCategory),
        new ("Create Products", ApplicationAction.Create, ApplicationResource.Products, ProductManagementCategory),
        new ("Update Products", ApplicationAction.Update, ApplicationResource.Products, ProductManagementCategory),
        new ("Delete Products", ApplicationAction.Delete, ApplicationResource.Products, ProductManagementCategory),
        new ("Import Products", ApplicationAction.Import, ApplicationResource.Products, ProductManagementCategory),

        new ("View Product Types", ApplicationAction.View, ApplicationResource.ProductTypes, ProductManagementCategory),
        new ("Create Product Types", ApplicationAction.Create, ApplicationResource.ProductTypes, ProductManagementCategory),
        new ("Update Product Types", ApplicationAction.Update, ApplicationResource.ProductTypes, ProductManagementCategory),
        new ("Delete Product Types", ApplicationAction.Delete, ApplicationResource.ProductTypes, ProductManagementCategory),

        new ("View Delivery", ApplicationAction.View, ApplicationResource.Delivery, DeliveryCategory),
        new ("Create Delivery", ApplicationAction.Create, ApplicationResource.Delivery, DeliveryCategory),
        new ("Update Delivery", ApplicationAction.Update, ApplicationResource.Delivery, DeliveryCategory),
        new ("Delete Delivery", ApplicationAction.Delete, ApplicationResource.Delivery, DeliveryCategory),
        new ("Import Delivery", ApplicationAction.Import, ApplicationResource.Delivery, DeliveryCategory),

        new ("View Releases", ApplicationAction.View, ApplicationResource.Releases, DeliveryCategory),
        new ("Create Releases", ApplicationAction.Create, ApplicationResource.Releases, DeliveryCategory),
        new ("Update Releases", ApplicationAction.Update, ApplicationResource.Releases, DeliveryCategory),
        new ("Delete Releases", ApplicationAction.Delete, ApplicationResource.Releases, DeliveryCategory),
        new ("Import Releases", ApplicationAction.Import, ApplicationResource.Releases, DeliveryCategory),

        new ("View Deployment Environments", ApplicationAction.View, ApplicationResource.DeploymentEnvironments, DeliveryCategory),
        new ("Create Deployment Environments", ApplicationAction.Create, ApplicationResource.DeploymentEnvironments, DeliveryCategory),
        new ("Update Deployment Environments", ApplicationAction.Update, ApplicationResource.DeploymentEnvironments, DeliveryCategory),
        new ("Delete Deployment Environments", ApplicationAction.Delete, ApplicationResource.DeploymentEnvironments, DeliveryCategory),
        new ("Import Deployment Environments", ApplicationAction.Import, ApplicationResource.DeploymentEnvironments, DeliveryCategory),

        new ("View Delivery Metrics", ApplicationAction.View, ApplicationResource.DeliveryMetrics, DeliveryCategory),

        new ("View Product Tag Categories", ApplicationAction.View, ApplicationResource.ProductTagCategories, ProductManagementCategory),
        new ("Create Product Tag Categories", ApplicationAction.Create, ApplicationResource.ProductTagCategories, ProductManagementCategory),
        new ("Update Product Tag Categories", ApplicationAction.Update, ApplicationResource.ProductTagCategories, ProductManagementCategory),
        new ("Delete Product Tag Categories", ApplicationAction.Delete, ApplicationResource.ProductTagCategories, ProductManagementCategory),

        new ("View Incident Severity Sets", ApplicationAction.View, ApplicationResource.IncidentSeveritySets, ProductManagementCategory),
        new ("Create Incident Severity Sets", ApplicationAction.Create, ApplicationResource.IncidentSeveritySets, ProductManagementCategory),
        new ("Update Incident Severity Sets", ApplicationAction.Update, ApplicationResource.IncidentSeveritySets, ProductManagementCategory),
        new ("Delete Incident Severity Sets", ApplicationAction.Delete, ApplicationResource.IncidentSeveritySets, ProductManagementCategory),

        new ("View Incidents", ApplicationAction.View, ApplicationResource.Incidents, ProductManagementCategory),
        new ("Create Incidents", ApplicationAction.Create, ApplicationResource.Incidents, ProductManagementCategory),
        new ("Update Incidents", ApplicationAction.Update, ApplicationResource.Incidents, ProductManagementCategory),
        new ("Import Incidents", ApplicationAction.Import, ApplicationResource.Incidents, ProductManagementCategory),
    ];

    private static readonly ApplicationPermission[] _all = [.. _common
        .Union(_application)
        .Union(_backgroundJobs)
        .Union(_messaging)
        .Union(_imports)
        .Union(_identity)
        .Union(_employees)
        .Union(_businessOrganizations)
        .Union(_appIntegration)
        .Union(_demandManagement)
        .Union(_kpis)
        .Union(_healthChecks)
        .Union(_organization)
        .Union(_planning)
        .Union(_productManagement)
        .Union(_projectPortfolioManagement)
        .Union(_strategicManagement)
        .Union(_work)];

    /// <summary>Every permission Wayd defines, each of which a custom role may grant.</summary>
    public static IReadOnlyList<ApplicationPermission> All { get; } = new ReadOnlyCollection<ApplicationPermission>(_all);

    /// <summary>The permissions the Admin role is not given, so that somebody chooses who holds each of them.</summary>
    public static IReadOnlyList<ApplicationPermission> Root { get; } = new ReadOnlyCollection<ApplicationPermission>([.. _all.Where(p => p.IsRoot)]);

    /// <summary>The permissions the Admin role holds, and that a user must hold to count as an administrator.</summary>
    public static IReadOnlyList<ApplicationPermission> Admin { get; } = new ReadOnlyCollection<ApplicationPermission>([.. _all.Where(p => !p.IsRoot)]);

    /// <summary>
    /// The permissions that change other people's access: what roles grant, how sign-in works, and who may reach the
    /// accounts holding these. An account holding any of them is privileged, and user administration reaches it only
    /// with <c>Permissions.PrivilegedUsers.Manage</c>.
    /// </summary>
    public static IReadOnlyList<ApplicationPermission> Privileged { get; } = new ReadOnlyCollection<ApplicationPermission>([.. _all.Where(p => p.IsPrivileged)]);

    /// <summary>
    /// Names that are no longer permissions but may still be stored on a role: startup takes them off every role, and
    /// saving a role leaves them out rather than refusing it. Never give one a new meaning.
    /// </summary>
    public static IReadOnlyList<string> Retired { get; } =
    [
        // Not replaced on the roles that had it: Permissions.EmployeeTimeAway.Manage needs no admin access, so who
        // gets it is for someone to decide.
        "Permissions.EmployeeTimeAway.Administer",
    ];

    private static readonly Dictionary<string, ElevationArea> _elevationAreas =
        _all.Where(p => p.ElevationArea is not null).ToDictionary(p => p.Name, p => p.ElevationArea!.Value);

    /// <summary>
    /// The area that must be elevated before <paramref name="permission"/> takes effect for a user whose roles grant
    /// it, or null for a permission that takes effect as soon as it is granted.
    /// </summary>
    public static ElevationArea? ElevationAreaOf(string permission) =>
        _elevationAreas.TryGetValue(permission, out var area) ? area : null;

    /// <summary>
    /// The name of the permission that takes effect while <paramref name="area"/> is elevated, or null for an area
    /// that is only read back from the history of admin access and opens nothing.
    /// </summary>
    public static string? PermissionFor(ElevationArea area) => _all.SingleOrDefault(p => p.ElevationArea == area)?.Name;
}

/// <summary>A permission in the catalog, granted to users through the roles that carry it.</summary>
/// <param name="IsRoot">
/// Whether the permission is left out of the Admin role, for access that running Wayd does not call for. A custom role
/// may still grant it. See <see cref="ApplicationPermissions.Root"/>.
/// </param>
/// <param name="IsPrivileged">
/// Whether the permission changes other people's access, which makes whoever holds it a privileged account. See
/// <see cref="ApplicationPermissions.Privileged"/>.
/// </param>
/// <param name="ElevationArea">
/// The area its holder must elevate before the permission takes effect, set on a permission that reveals records
/// hidden from everyone else; null when it takes effect as soon as it is granted.
/// </param>
public record ApplicationPermission(string Description, string Action, string Resource, string Category = "", bool IsRoot = false, bool IsPrivileged = false, ElevationArea? ElevationArea = null)
{
    public string Name => NameFor(Action, Resource);
    public static string NameFor(string action, string resource) => $"Permissions.{resource}.{action}";
}