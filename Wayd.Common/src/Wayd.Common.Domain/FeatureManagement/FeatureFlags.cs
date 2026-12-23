namespace Wayd.Common.Domain.FeatureManagement;

/// <summary>
/// Every feature flag the application knows, and the only source of each flag's display name,
/// description and module. Add an entry here when introducing a flag: on startup the seeder creates
/// missing flags, brings existing ones in line with these definitions, and archives flags no longer
/// listed here. A module is not a flag: it is declared in <see cref="ModuleManagement.Modules"/>, and its key is
/// never reused here.
/// </summary>
public static class FeatureFlags
{
    /// <summary>Following records, the Following list and in-app notifications.</summary>
    public static readonly FeatureFlagDefinition Following = new(Names.Following, "Following", "Follow projects, programs, PI objectives and intake requests, with a Following list and in-app notifications when they change.", FeatureFlagModule.Platform);
    /// <summary>The tree of business organizations, and every owner, home organization and report that uses it.</summary>
    public static readonly FeatureFlagDefinition BusinessOrganizations = new(Names.BusinessOrganizations, "Business Organizations", "The top of the company as a dated tree of business organizations, which say who is accountable for work.", FeatureFlagModule.Platform);
    /// <summary>KPIs and the scorecards that read them.</summary>
    public static readonly FeatureFlagDefinition Kpis = new(Names.Kpis, "KPIs and Scorecards", "KPIs with baselines, targets and measurements on teams, teams of teams, portfolios, programs, projects and strategic initiatives, read together as each one's scorecard.", FeatureFlagModule.Platform);
    /// <summary>The hosted MCP endpoint.</summary>
    public static readonly FeatureFlagDefinition McpServer = new(Names.McpServer, "MCP Server", "The hosted MCP endpoint (/mcp) that exposes the Wayd API as tools for AI agents.", FeatureFlagModule.Platform);
    /// <summary>Planning Poker sessions.</summary>
    public static readonly FeatureFlagDefinition PlanningPoker = new(Names.PlanningPoker, "Planning Poker", "Estimate work together in live poker sessions.", FeatureFlagModule.Planning);
    /// <summary>Story maps.</summary>
    public static readonly FeatureFlagDefinition StoryMaps = new(Names.StoryMaps, "Story Maps", "Lay out work along a user journey to plan releases.", FeatureFlagModule.Planning);
    /// <summary>Monte Carlo delivery forecasts.</summary>
    public static readonly FeatureFlagDefinition DeliveryForecasting = new(Names.DeliveryForecasting, "Delivery Forecasting", "Monte Carlo forecasts of when work will finish, from team throughput.", FeatureFlagModule.Planning);
    /// <summary>Employee allocation to teams and team capacity planning.</summary>
    public static readonly FeatureFlagDefinition TeamCapacityManagement = new(Names.TeamCapacityManagement, "Team Capacity Management", "Allocate employees to teams and plan team capacity, including time away and working days.", FeatureFlagModule.Organization);
    /// <summary>Incident severity scales and records.</summary>
    public static readonly FeatureFlagDefinition IncidentManagement = new(Names.IncidentManagement, "Incident Management", "Severity scales and incident records for products.", FeatureFlagModule.ProductManagement);

    private static readonly Lazy<IReadOnlyList<FeatureFlagDefinition>> _all = new(() => typeof(FeatureFlags)
        .GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
        .Where(f => f.FieldType == typeof(FeatureFlagDefinition))
        .Select(f => (FeatureFlagDefinition)f.GetValue(null)!)
        .ToArray());

    /// <summary>Every definition above, in declaration order.</summary>
    public static IReadOnlyList<FeatureFlagDefinition> All => _all.Value;

    /// <summary>
    /// Compile-time constant names for use in attributes (e.g., [FeatureGate]).
    /// </summary>
    public static class Names
    {
        public const string PlanningPoker = "planning-poker";
        public const string StoryMaps = "story-maps";
        public const string DeliveryForecasting = "delivery-forecasting";
        public const string McpServer = "mcp-server";
        public const string TeamCapacityManagement = "team-capacity-management";
        public const string Following = "following";
        public const string IncidentManagement = "incident-management";
        public const string Kpis = "kpis";
        public const string BusinessOrganizations = "business-organizations";
    }
}

/// <summary>
/// A feature flag as the code defines it.
/// </summary>
/// <param name="Name">The kebab-case key the code gates on. Never rename it: a renamed key is a new flag.</param>
/// <param name="DisplayName">The name shown on the Feature Flags page.</param>
/// <param name="Description">What turning the flag on makes available, shown beneath its name.</param>
/// <param name="Module">
/// The area of the app the flag belongs to. When a module in <see cref="ModuleManagement.Modules"/> claims the
/// area, the flag reads as off while that module is off.
/// </param>
/// <param name="DefaultEnabled">
/// The flag's state when the seeder first creates it. Admins toggle it afterwards; the seeder never
/// changes an existing flag's state.
/// </param>
public sealed record FeatureFlagDefinition(
    string Name,
    string DisplayName,
    string Description,
    FeatureFlagModule Module,
    bool DefaultEnabled = false);
