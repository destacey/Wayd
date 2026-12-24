using Wayd.Common.Application.BusinessOrganizations.Ownership;
using Wayd.Common.Application.Models;
using Wayd.Common.Application.Persistence;
using Wayd.Common.Application.SystemSettings;
using Wayd.Common.Domain.Settings;
using Wayd.Common.Domain.Models.Organizations;
using NodaTime;
using Wayd.Common.Domain.Events;
using Wayd.Organization.Domain;

namespace Wayd.Organization.Application.TeamsOfTeams.Commands;

/// <summary>Creates a team of teams, and may set the business organization that owns it in the same save.</summary>
/// <param name="ActiveDate">The first day the team of teams is active.</param>
/// <param name="OwnerOrganizationId">The business organization that owns the team of teams; null sets none.</param>
/// <param name="OwnerStartsOn">The first day it is the owner; null is <paramref name="ActiveDate"/>.</param>
public sealed record CreateTeamOfTeamsCommand(
    string Name, TeamCode Code, string? Description, LocalDate ActiveDate,
    Guid? OwnerOrganizationId = null, LocalDate? OwnerStartsOn = null) : ICommand<ObjectIdAndKey>;

public sealed class CreateTeamOfTeamsCommandValidator : CustomValidator<CreateTeamOfTeamsCommand>
{
    private readonly IOrganizationDbContext _organizationDbContext;

    public CreateTeamOfTeamsCommandValidator(IOrganizationDbContext organizationDbContext)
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

public sealed class CreateTeamOfTeamsCommandHandler : ICommandHandler<CreateTeamOfTeamsCommand, ObjectIdAndKey>
{
    private const string RequestName = nameof(CreateTeamOfTeamsCommand);

    private readonly IOrganizationDbContext _organizationDbContext;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly ICurrentUser _currentUser;
    private readonly ISettings<GeneralSettings> _generalSettings;
    private readonly IRecordOwnershipWriter _ownershipWriter;
    private readonly ILogger<CreateTeamOfTeamsCommandHandler> _logger;

    public CreateTeamOfTeamsCommandHandler(IOrganizationDbContext organizationDbContext, IDateTimeProvider dateTimeProvider, ICurrentUser currentUser, ISettings<GeneralSettings> generalSettings, IRecordOwnershipWriter ownershipWriter, ILogger<CreateTeamOfTeamsCommandHandler> logger)
    {
        _organizationDbContext = organizationDbContext;
        _dateTimeProvider = dateTimeProvider;
        _currentUser = currentUser;
        _generalSettings = generalSettings;
        _ownershipWriter = ownershipWriter;
        _logger = logger;
    }

    public async Task<Result<ObjectIdAndKey>> Handle(CreateTeamOfTeamsCommand request, CancellationToken cancellationToken)
    {
        var general = await _generalSettings.Get(cancellationToken);

        var actor = EventActor.User(_currentUser.GetUserId(), _currentUser.GetEmployeeId());
        var team = TeamOfTeams.Create(request.Name, request.Code, request.Description, request.ActiveDate, general.TimeZone, actor, _dateTimeProvider.Now);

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
            await _organizationDbContext.TeamOfTeams.AddAsync(team, cancellationToken);
            await _organizationDbContext.SaveChangesAsync(cancellationToken);

            if (unitOfWork is not null)
                await unitOfWork.CommitAsync(cancellationToken);
        }

        _logger.LogDebug("{RequestName}: created Team of Teams with Id {TeamId}, Key {TeamKey}, and Code {TeamCode}", RequestName, team.Id, team.Key, team.Code.Value);

        return Result.Success(new ObjectIdAndKey(team.Id, team.Key));
    }
}
