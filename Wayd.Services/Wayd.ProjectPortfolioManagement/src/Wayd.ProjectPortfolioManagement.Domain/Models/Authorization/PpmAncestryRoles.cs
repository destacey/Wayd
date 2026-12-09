using Wayd.ProjectPortfolioManagement.Domain.Enums;

namespace Wayd.ProjectPortfolioManagement.Domain.Models.Authorization;

/// <summary>
/// The role assignments on a project's ancestors — the parent portfolio, and the parent program when
/// the project is assigned to one. The domain cannot load a project's ancestors, so the application layer
/// supplies them from the <c>Portfolio.Roles</c> and <c>Program.Roles</c> navigations its query must include.
///
/// Delivery leadership inherits downward: an Owner/Manager on the portfolio or program may manage
/// every project beneath it. This type carries the inputs that rule needs.
/// </summary>
/// <param name="PortfolioRoles">Role assignments on the parent portfolio.</param>
/// <param name="ProgramRoles">Role assignments on the parent program, or null when unassigned.</param>
public sealed record ProjectAncestryRoles(
    IEnumerable<RoleAssignment<ProjectPortfolioRole>> PortfolioRoles,
    IEnumerable<RoleAssignment<ProgramRole>>? ProgramRoles)
{
    /// <summary>
    /// Ancestry with no inherited leadership. Used where the caller has already established that
    /// membership is irrelevant — for example a <see cref="PpmActor.System"/> import path.
    /// </summary>
    public static ProjectAncestryRoles None { get; } = new([], null);
}

/// <summary>
/// The role assignments on a program's ancestor — its parent portfolio. The domain cannot load it, so the
/// application layer supplies them from the <c>Portfolio.Roles</c> navigation its query must include.
/// </summary>
/// <param name="PortfolioRoles">Role assignments on the parent portfolio.</param>
public sealed record ProgramAncestryRoles(IEnumerable<RoleAssignment<ProjectPortfolioRole>> PortfolioRoles)
{
    /// <summary>
    /// Ancestry with no inherited leadership.
    /// </summary>
    public static ProgramAncestryRoles None { get; } = new([]);
}
