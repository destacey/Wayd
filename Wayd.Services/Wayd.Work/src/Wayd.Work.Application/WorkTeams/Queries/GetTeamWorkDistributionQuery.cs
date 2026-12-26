using System.Linq.Expressions;
using Wayd.Common.Application.Models.Organizations;
using Wayd.Common.Application.Requests.Organization;
using Wayd.Common.Application.Requests.ProjectPortfolioManagement;
using Wayd.Common.Domain.Enums.Work;
using Wayd.Common.Domain.StatusWorkflows.Enums;
using Wayd.Work.Application.Persistence;
using Wayd.Work.Application.WorkTeams.Dtos;
using Wayd.Work.Application.WorkTeams.WorkDistribution;

namespace Wayd.Work.Application.WorkTeams.Queries;

/// <summary>
/// Where the Requirement-tier work a team, or a team of teams and everything beneath it, completed from
/// <paramref name="From"/> to <paramref name="To"/> went, both inclusive and counted in the time zone of the
/// team's, or the team of teams', operating model.
/// </summary>
public sealed record GetTeamWorkDistributionQuery(
    TeamIdOrCode TeamIdOrCode,
    LocalDate From,
    LocalDate To,
    WorkDistributionOptions Options) : IQuery<Result<TeamWorkDistributionDto?>>, ILongRunningRequest;

public sealed class GetTeamWorkDistributionQueryValidator : AbstractValidator<GetTeamWorkDistributionQuery>
{
    /// <summary>A year, both ends inclusive, with room for a leap day.</summary>
    public const int MaxDays = 366;

    public GetTeamWorkDistributionQueryValidator()
    {
        RuleFor(q => q.To)
            .GreaterThanOrEqualTo(q => q.From)
            .WithMessage("The end date must not be before the start date.");

        RuleFor(q => q)
            .Must(q => Period.Between(q.From, q.To, PeriodUnits.Days).Days + 1 <= MaxDays)
            .WithMessage($"The date range must be at most {MaxDays} days.");

        RuleFor(q => q.Options).NotNull();
        RuleFor(q => q.Options.Dimension).IsInEnum();
        RuleFor(q => q.Options.Measure).IsInEnum();
        RuleFor(q => q.Options.Unestimated).IsInEnum();
        RuleFor(q => q.Options.ThemeCounting).IsInEnum();
        RuleFor(q => q.Options.TeamRelationships).IsInEnum();
    }
}

public sealed class GetTeamWorkDistributionQueryHandler(IWorkDbContext workDbContext, IDispatcher dispatcher, ISystemCalendar systemCalendar)
    : IQueryHandler<GetTeamWorkDistributionQuery, Result<TeamWorkDistributionDto?>>
{
    private readonly IWorkDbContext _workDbContext = workDbContext;
    private readonly IDispatcher _dispatcher = dispatcher;
    private readonly ISystemCalendar _systemCalendar = systemCalendar;

    public async Task<Result<TeamWorkDistributionDto?>> Handle(GetTeamWorkDistributionQuery request, CancellationToken cancellationToken)
    {
        var team = await _workDbContext.WorkTeams
            .Where(request.TeamIdOrCode.Match<Expression<Func<WorkTeam, bool>>>(
                id => t => t.Id == id,
                code => t => t.Code == code))
            .ProjectToType<WorkTeamNavigationDto>()
            .FirstOrDefaultAsync(cancellationToken);

        if (team is null)
            return Result.Success<TeamWorkDistributionDto?>(null);

        // Work teams share their Organization team's id.
        var historical = await _dispatcher.Send(new GetTeamStructureQuery(team.Id, request.From, request.To), cancellationToken);
        if (historical is null)
            return Result.Success<TeamWorkDistributionDto?>(null);

        // The system's day rather than the team's, as the team's own page names its owner.
        var today = await _systemCalendar.Today(cancellationToken);
        var byCurrent = request.Options.TeamRelationships == TeamRelationships.Current;
        var structure = byCurrent
            ? await _dispatcher.Send(new GetCurrentTeamStructureQuery(team.Id, request.From, request.To, today), cancellationToken)
            : historical;
        if (structure is null)
            return Result.Success<TeamWorkDistributionDto?>(null);

        // By current relationships, the teams that have left are read too, to say how much of their work is not counted.
        var teamIds = structure.Teams.Concat(historical.Teams).Select(t => t.Id).Distinct().ToList();
        var calendar = await TeamReportCalendar.Load(_dispatcher, _systemCalendar, team.Id, cancellationToken);
        var start = calendar.StartOf(request.From);
        var end = calendar.StartOf(request.To.PlusDays(1));

        // Removed items also carry a DoneTimestamp, so the status category is what excludes them. Only the
        // Requirement tier counts, so a feature is never counted on top of the stories beneath it.
        var completions = await _workDbContext.WorkItems
            .Where(w => w.TeamId.HasValue && teamIds.Contains(w.TeamId.Value))
            .Where(w => w.Type.Level!.Tier == WorkTypeTier.Requirement)
            .Where(w => w.StatusCategory == StatusCategory.Done)
            .Where(w => w.DoneTimestamp >= start && w.DoneTimestamp < end)
            .Select(w => new
            {
                w.Id,
                TeamId = w.TeamId!.Value,
                TypeName = w.Type.Name,
                DoneTimestamp = w.DoneTimestamp!.Value,
                ProjectId = w.ProjectId ?? w.ParentProjectId,
                w.StoryPoints,
                w.Effort,
                w.Size,
            })
            .ToListAsync(cancellationToken);

        var workItems = completions
            .Select(c => new WorkDistributionItem(c.Id, c.TeamId, c.TypeName, calendar.DateOf(c.DoneTimestamp), c.ProjectId, c.StoryPoints, c.Effort, c.Size))
            .ToList();

        var projectIds = workItems.Where(w => w.ProjectId.HasValue).Select(w => w.ProjectId!.Value).Distinct().ToList();
        var projects = projectIds.Count == 0
            ? []
            : (await _dispatcher.Send(new GetProjectClassificationsQuery(projectIds), cancellationToken))
                .ToDictionary(p => p.ProjectId);

        WorkDistributionOwners? owners = null;
        if (request.Options.Dimension == WorkDistributionDimension.BusinessOrganization)
        {
            var ownedTeamIds = workItems.Select(w => w.TeamId).Distinct().ToList();
            var teamOwners = await _dispatcher.Send(new GetTeamOwnersQuery(ownedTeamIds, request.From, request.To), cancellationToken);
            var currentOwners = byCurrent
                ? await _dispatcher.Send(new GetCurrentTeamOwnersQuery(ownedTeamIds, today), cancellationToken)
                : null;
            if (teamOwners is null || (byCurrent && currentOwners is null))
                return Result.Failure<TeamWorkDistributionDto?>("Work cannot be grouped by business organization while the Business Organizations feature is off.");

            owners = new WorkDistributionOwners(teamOwners, today, currentOwners);
        }

        return WorkDistributionCalculator.Calculate(
            team, request.From, request.To, calendar, structure, workItems, projects, request.Options, owners, byCurrent ? historical : null);
    }
}
