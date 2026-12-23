namespace Wayd.Web.Api.Mcp;

/// <summary>
/// A group of tools a client can ask the hosted MCP server for, so a connection loads only the tools its
/// work needs. Clients name toolsets in lower case (<c>ppm</c>, <c>planning</c>, ...); see
/// <see cref="McpToolFilter"/>.
/// </summary>
/// <remarks>
/// The names are a contract with every client configuration that selects them, so never rename one.
/// </remarks>
public enum McpToolset
{
    /// <summary>Portfolios, programs, projects, tasks, strategic initiatives and their lookups.</summary>
    Ppm,

    /// <summary>Planning intervals, roadmaps, story maps, poker sessions and estimation scales.</summary>
    Planning,

    /// <summary>The product catalog: products, product types and tag categories.</summary>
    Products,

    /// <summary>Versions, releases, release packages, deployments, environments and delivery metrics.</summary>
    Delivery,

    /// <summary>Teams, teams of teams and users.</summary>
    Teams,

    /// <summary>Work management: workspaces, work items, sprints and the work processes, types and statuses behind them.</summary>
    Work,

    /// <summary>Checking, applying and following CSV imports.</summary>
    Imports,

    /// <summary>Employees, business organizations, holiday calendars, team member roles, team types and risks.</summary>
    Organization,

    /// <summary>Demand Management: intake requests and their review, and the desks, channels and tag categories behind them.</summary>
    Intake,

    /// <summary>The conversation on any record that has one: an intake request, a project.</summary>
    Discussions,

    /// <summary>Incidents: opening, updating and moving them through their lifecycle, their timeline, and the severity scales they are rated on.</summary>
    Incidents,

    /// <summary>The KPIs on a record — a team, a team of teams — and their measurements.</summary>
    Kpis,

    /// <summary>The web links on any record that keeps them: a project, a team, an incident.</summary>
    Links,
}
