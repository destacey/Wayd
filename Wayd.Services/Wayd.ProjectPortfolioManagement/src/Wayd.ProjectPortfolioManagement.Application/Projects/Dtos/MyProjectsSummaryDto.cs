namespace Wayd.ProjectPortfolioManagement.Application.Projects.Dtos;

/// <summary>
/// Summary of the current user's project involvement, with counts per role.
/// </summary>
public sealed record MyProjectsSummaryDto
{
    /// <summary>Projects the current user holds any project role on or is assigned a task in, each counted once.</summary>
    public int TotalCount { get; init; }
    /// <summary>Of those, projects where the user is a Sponsor.</summary>
    public int SponsorCount { get; init; }
    /// <summary>Of those, projects where the user is an Owner.</summary>
    public int OwnerCount { get; init; }
    /// <summary>Of those, projects where the user is a Manager.</summary>
    public int ManagerCount { get; init; }
    /// <summary>Of those, projects where the user is a Member.</summary>
    public int MemberCount { get; init; }
    /// <summary>Of those, projects where the user is assigned at least one task. A project can count under several roles.</summary>
    public int AssigneeCount { get; init; }
}
