using Wayd.Common.Domain.Authorization;

namespace Wayd.Organization.Application.Teams;

/// <summary>
/// The permissions that gate a team or a team of teams, for the record types other features build on teams (KPIs,
/// metric sets, links), so each asks for the same names the team's own endpoints do.
/// </summary>
public static class TeamAuthorization
{
    /// <summary>The permission reading a team, and anything shown as part of it, needs.</summary>
    public static readonly string ViewPermission = ApplicationPermission.NameFor(ApplicationAction.View, ApplicationResource.Teams);

    /// <summary>The permission editing a team needs.</summary>
    public static readonly string UpdatePermission = ApplicationPermission.NameFor(ApplicationAction.Update, ApplicationResource.Teams);
}
