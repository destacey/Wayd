using NodaTime;
using Wayd.Common.Application.BusinessOrganizations.Ownership.Queries;
using Wayd.Common.Application.FeatureManagement;
using Wayd.Common.Domain.FeatureManagement;
using Wayd.Organization.Application.Models;
using Wayd.Organization.Domain;

namespace Wayd.Organization.Application.Teams;

/// <summary>
/// Reads the business organization that owns each of many teams and teams of teams on a day, for the queries that show
/// teams.
/// </summary>
/// <remarks>
/// Everyone who can view a team sees its owner, whether or not they can view business organizations. Registered by
/// Infrastructure; public because Wolverine's generated handlers construct it.
/// </remarks>
public sealed class TeamOwnerReader(IOrganizationDbContext dbContext, IDispatcher dispatcher, IFeatureFlags featureFlags)
{
    private readonly IOrganizationDbContext _dbContext = dbContext;
    private readonly IDispatcher _dispatcher = dispatcher;
    private readonly IFeatureFlags _featureFlags = featureFlags;

    /// <summary>Each team's owner on the day, by the team's id. Empty while the business organizations feature is off.</summary>
    public async Task<IReadOnlyDictionary<Guid, TeamOwnerDto>> OwnersOn(
        IReadOnlyCollection<Guid> teamIds, LocalDate date, CancellationToken cancellationToken)
    {
        if (teamIds.Count == 0 || !await _featureFlags.IsEnabled(FeatureFlags.Names.BusinessOrganizations, cancellationToken))
            return new Dictionary<Guid, TeamOwnerDto>();

        var result = await _dispatcher.Send(new GetRecordOwnersQuery(OrganizationOwnershipSubjects.Team.Key, teamIds, date, date), cancellationToken);
        if (result.IsFailure)
            throw new InvalidOperationException($"The owners of teams could not be read: {result.Error}");

        var owners = result.Value;
        var sourceIds = owners.Periods
            .Where(p => p.SetOn is not null && p.SetOn.SubjectId != p.SubjectId)
            .Select(p => p.SetOn!.SubjectId)
            .Distinct()
            .ToList();
        var sources = sourceIds.Count == 0
            ? []
            : (await _dbContext.BaseTeams
                .AsNoTracking()
                .Where(t => sourceIds.Contains(t.Id))
                .ToListAsync(cancellationToken))
                .ToDictionary(t => t.Id, TeamNavigationDto.FromBaseTeam);

        return owners.Periods.ToDictionary(
            p => p.SubjectId,
            p => new TeamOwnerDto(
                owners.Organizations[p.OrganizationId],
                p.SetOn is not null,
                p.SetOn is { } setOn && setOn.SubjectId != p.SubjectId ? sources.GetValueOrDefault(setOn.SubjectId) : null));
    }

    /// <summary>One team's owner on the day; null while the business organizations feature is off.</summary>
    public async Task<TeamOwnerDto?> OwnerOn(Guid teamId, LocalDate date, CancellationToken cancellationToken) =>
        (await OwnersOn([teamId], date, cancellationToken)).GetValueOrDefault(teamId);
}
