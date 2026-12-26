using Wayd.Common.Application.BusinessOrganizations.Dtos;
using Wayd.Common.Application.BusinessOrganizations.Ownership.Queries;
using Wayd.Common.Application.Requests.Organization;

namespace Wayd.Work.Application.WorkTeams.WorkDistribution;

/// <summary>The business organizations that owned the teams of a work distribution report.</summary>
/// <param name="Owners">Each team's owners on every day of the range.</param>
/// <param name="Today">The last day a change of owner counts as having happened.</param>
/// <param name="Current">Each team's current owner; needed only when work is placed by current relationships.</param>
public sealed record WorkDistributionOwners(RecordOwners Owners, LocalDate Today, CurrentTeamOwners? Current = null)
{
    /// <summary>The organization work the team did on the day is put under.</summary>
    /// <exception cref="InvalidOperationException">The owners were not read for that team and day.</exception>
    public BusinessOrganizationReferenceDto OwnerOf(Guid teamId, LocalDate doneOn, TeamRelationships relationships) =>
        relationships == TeamRelationships.Historical
            ? OwnerOn(teamId, doneOn)
            : Current?.ByTeam.GetValueOrDefault(teamId)
                ?? throw new InvalidOperationException($"The current owner of team {teamId} was not read.");

    /// <summary>The organization that owned the team on the day.</summary>
    /// <exception cref="InvalidOperationException">The owners were not read for that team and day.</exception>
    public BusinessOrganizationReferenceDto OwnerOn(Guid teamId, LocalDate date) =>
        Owners.On(teamId, date) is { } period
            ? Owners.Organizations[period.OrganizationId]
            : throw new InvalidOperationException($"The owner of team {teamId} on {date} was not read.");
}
