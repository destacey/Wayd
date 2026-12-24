using Wayd.Common.Application.BusinessOrganizations.Ownership;
using Wayd.Common.Application.Models;
using Wayd.Common.Application.Persistence;
using Wayd.Common.Application.SystemSettings;
using Wayd.Common.Domain.Settings;
using Wayd.Common.Domain.Models.Organizations;
using Wayd.Common.Domain.Enums.Organization;
using NodaTime;
using Wayd.Common.Domain.Events;
using Wayd.Organization.Domain;

namespace Wayd.Organization.Application.Teams.Commands;

/// <summary>Creates a team, and may set the business organization that owns it in the same save.</summary>
/// <param name="ActiveDate">The first day the team is active.</param>
/// <param name="OwnerOrganizationId">The business organization that owns the team; null sets none.</param>
/// <param name="OwnerStartsOn">The first day it is the owner; null is <paramref name="ActiveDate"/>.</param>
public sealed record CreateTeamCommand(
    string Name, TeamCode Code, string? Description, LocalDate ActiveDate,
    Guid? OwnerOrganizationId = null, LocalDate? OwnerStartsOn = null) : ICommand<ObjectIdAndKey>;

public sealed class CreateTeamCommandValidator : CustomValidator<CreateTeamCommand>
{
    private readonly IOrganizationDbContext _organizationDbContext;

    public CreateTeamCommandValidator(IOrganizationDbContext organizationDbContext)
    {
        _organizationDbContext = organizationDbContext;

        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(t => t.Name)
            .NotEmpty()
            .MaximumLength(128)
            .MustAsync(BeUniqueTeamName).WithMessage("The Team name already exists.");

        RuleFor(t => t.Code)
            .NotEmpty()
            .SetValidator(new TeamCodeValidator(_organizationDbContext));

        RuleFor(t => t.Description)
            .MaximumLength(1024);

        RuleFor(t => t.ActiveDate)
            .NotEmpty();

        RuleFor(t => t.OwnerOrganizationId)
            .NotEqual(Guid.Empty);

        RuleFor(t => t.OwnerStartsOn)
            .Null()
            .When(t => t.OwnerOrganizationId is null)
            .WithMessage("An owner start date needs an owning business organization.");
    }

    public async Task<bool> BeUniqueTeamName(string name, CancellationToken cancellationToken)
    {
        return await _organizationDbContext.BaseTeams.AllAsync(x => x.Name != name, cancellationToken);
    }
}

public sealed class CreateTeamCommandHandler : ICommandHandler<CreateTeamCommand, ObjectIdAndKey>
{
    private const string RequestName = nameof(CreateTeamCommand);

    private readonly IOrganizationDbContext _organizationDbContext;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly ICurrentUser _currentUser;
    private readonly ISettings<SchedulingSettings> _schedulingSettings;
    private readonly ISettings<GeneralSettings> _generalSettings;
    private readonly IRecordOwnershipWriter _ownershipWriter;
    private readonly ILogger<CreateTeamCommandHandler> _logger;

    public CreateTeamCommandHandler(IOrganizationDbContext organizationDbContext, IDateTimeProvider dateTimeProvider, ICurrentUser currentUser, ISettings<SchedulingSettings> schedulingSettings, ISettings<GeneralSettings> generalSettings, IRecordOwnershipWriter ownershipWriter, ILogger<CreateTeamCommandHandler> logger)
    {
        _organizationDbContext = organizationDbContext;
        _dateTimeProvider = dateTimeProvider;
        _currentUser = currentUser;
        _schedulingSettings = schedulingSettings;
        _generalSettings = generalSettings;
        _ownershipWriter = ownershipWriter;
        _logger = logger;
    }

    public async Task<Result<ObjectIdAndKey>> Handle(CreateTeamCommand request, CancellationToken cancellationToken)
    {
        var scheduling = await _schedulingSettings.Get(cancellationToken);
        var general = await _generalSettings.Get(cancellationToken);

        var actor = EventActor.User(_currentUser.GetUserId(), _currentUser.GetEmployeeId());

        // A new team starts on the default operating model: Kanban, sized by count.
        var team = Team.Create(
            request.Name,
            request.Code,
            request.Description,
            request.ActiveDate,
            Methodology.Kanban,
            SizingMethod.Count,
            general.TimeZone,
            scheduling.DefaultCommitmentGraceDays,
            scheduling.DefaultWorkingWeek(),
            actor,
            _dateTimeProvider.Now);

        IUnitOfWork? unitOfWork = null;
        if (request.OwnerOrganizationId is { } organizationId)
        {
            var owned = await _ownershipWriter.BeginCreation(
                OrganizationOwnershipSubjects.Team.Key, team.Id, organizationId, request.OwnerStartsOn ?? request.ActiveDate, actor, cancellationToken);
            if (owned.IsFailure)
                return Result.Failure<ObjectIdAndKey>(owned.Error);

            unitOfWork = owned.Value;
        }

        await using (unitOfWork)
        {
            await _organizationDbContext.Teams.AddAsync(team, cancellationToken);
            await _organizationDbContext.SaveChangesAsync(cancellationToken);

            if (unitOfWork is not null)
                await unitOfWork.CommitAsync(cancellationToken);
        }

        _logger.LogDebug("{RequestName}: created Team with Id {TeamId}, Key {TeamKey}, and Code {TeamCode}", RequestName, team.Id, team.Key, team.Code.Value);

        return Result.Success(new ObjectIdAndKey(team.Id, team.Key));
    }
}
