using CSharpFunctionalExtensions;
using Microsoft.EntityFrameworkCore;
using NodaTime;
using Wayd.Common.Application.BusinessOrganizations.Ownership;
using Wayd.Common.Application.Imports;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Links;
using Wayd.Common.Application.Persistence;
using Wayd.Common.Application.SystemSettings;
using Wayd.Common.Domain.Authorization;
using Wayd.Common.Domain.Enums.Imports;
using Wayd.Common.Domain.Enums.Organization;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Models.Organizations;
using Wayd.Common.Domain.Settings;
using Wayd.Organization.Application.Persistence;
using Wayd.Organization.Domain;
using Wayd.Organization.Domain.Models;

namespace Wayd.Organization.Application.Teams.Imports;

/// <summary>
/// Imports teams and teams of teams, discriminated per row by <see cref="ImportTeamDto.Type"/>.
/// </summary>
/// <remarks>
/// Atomic, matching the single save the command it replaces did. Creating a team publishes events that
/// replicate it into the PPM, Planning and Work projections, so a half-applied file leaves those areas
/// holding half an organization.
/// </remarks>
public sealed class TeamImportDefinition(
    IOrganizationDbContext organizationDbContext,
    IDateTimeProvider dateTimeProvider,
    ICurrentUser currentUser,
    ISettings<SchedulingSettings> schedulingSettings,
    ISettings<GeneralSettings> generalSettings,
    ILinkWriter linkWriter,
    IBusinessOrganizationsDbContext businessOrganizationsDbContext,
    IRecordOwnershipWriter ownershipWriter,
    IImportPayloadSerializer serializer) : ImportDefinition<ImportTeamDto>(serializer)
{
    public const string ImportKey = "teams";

    private readonly IOrganizationDbContext _organizationDbContext = organizationDbContext;
    private readonly ILinkWriter _linkWriter = linkWriter;
    private readonly IBusinessOrganizationsDbContext _businessOrganizationsDbContext = businessOrganizationsDbContext;
    private readonly IRecordOwnershipWriter _ownershipWriter = ownershipWriter;
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider;
    private readonly ICurrentUser _currentUser = currentUser;
    private readonly ISettings<SchedulingSettings> _schedulingSettings = schedulingSettings;
    private readonly ISettings<GeneralSettings> _generalSettings = generalSettings;

    public override string Key => ImportKey;

    /// <inheritdoc />
    public override async Task<IReadOnlyDictionary<Guid, ImportRecordLink>> DescribeCreatedRecords(
        IReadOnlyCollection<Guid> createdEntityIds,
        CancellationToken cancellationToken) =>
        await TeamImportLinks.ForTeams(_organizationDbContext, createdEntityIds, cancellationToken);
    public override string DisplayName => "Teams";
    public override string PermissionAction => ApplicationAction.Import;
    public override string PermissionResource => ApplicationResource.Teams;

    public override ImportAtomicity Atomicity => ImportAtomicity.Atomic;

    // An atomic import cannot be split, so the row cap is what actually bounds one run.
    public override int MaxRows => 10_000;

    /// <summary>
    /// Takes the business organization tree's lock, so an organization cannot end between a row being given it as owner
    /// and the save.
    /// </summary>
    public override async Task<IUnitOfWork?> BeginExclusiveChange(CancellationToken cancellationToken) =>
        await _businessOrganizationsDbContext.BeginBusinessOrganizationTreeChange(cancellationToken);

    protected override IReadOnlyList<ImportPass<ImportTeamDto>> Steps =>
    [
        new("CreateTeams", ImportPassScope.WholeSet, CreateTeams),
    ];

    /// <summary>
    /// Rejects a row whose name or code is already taken, then creates what is left.
    /// </summary>
    /// <remarks>
    /// Both are unique indexes, so a collision used to surface as a constraint violation when the batch
    /// saved — an exception naming a column, taking every good row with it. Checking here names the row
    /// instead. Uniqueness <em>within</em> the file is the submission command's rule, since it is a
    /// property of the file rather than of any one row.
    /// </remarks>
    private async Task<Result> CreateTeams(ImportPassContext<ImportTeamDto> context, CancellationToken cancellationToken)
    {
        var timestamp = _dateTimeProvider.Now;

        // One import run is one actor: the events say "the import", not "this person edited every row by
        // hand", while still recording who set it running.
        var actor = EventActor.Import(_currentUser.GetUserId());

        var scheduling = await _schedulingSettings.Get(cancellationToken);
        var general = await _generalSettings.Get(cancellationToken);

        // Compare against TeamCode instances, never t.Code.Value: Code is a value converter, so the
        // property translates but a member of it does not.
        var codes = context.Rows.Select(r => r.Data.Code).ToList();
        var names = context.Rows.Select(r => r.Data.Name).ToList();

        var takenCodes = (await _organizationDbContext.BaseTeams
                .AsNoTracking()
                .Where(t => codes.Contains(t.Code))
                .Select(t => t.Code)
                .ToListAsync(cancellationToken))
            .Select(c => c.Value)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var takenNames = (await _organizationDbContext.BaseTeams
                .AsNoTracking()
                .Where(t => names.Contains(t.Name))
                .Select(t => t.Name)
                .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        Result<NewRecordOwners>? owners = context.Rows.Any(r => r.Data.OwnerOrganizationCode is not null)
            ? await _ownershipWriter.LoadForNewRecords(OrganizationOwnershipSubjects.Team.Key, actor, cancellationToken)
            : null;

        foreach (var row in context.Accepted)
        {
            var data = row.Data;

            if (takenCodes.Contains(data.Code.Value))
            {
                row.Failed($"A team already exists with code '{data.Code.Value}'.");
                continue;
            }

            if (takenNames.Contains(data.Name))
            {
                row.Failed($"A team already exists named '{data.Name}'.");
                continue;
            }

            var links = ImportedLinks.Parse(data.Links);
            if (links.IsFailure)
            {
                row.Failed(links.Error);
                continue;
            }

            BaseTeam team;

            if (data.Type == TeamType.TeamOfTeams)
            {
                var teamOfTeams = TeamOfTeams.Create(data.Name, data.Code, data.Description, data.ActiveDate, general.TimeZone, actor, timestamp);
                await _organizationDbContext.TeamOfTeams.AddAsync(teamOfTeams, cancellationToken);
                team = teamOfTeams;
            }
            else
            {
                // Match the single-create default operating model (Kanban + Count).
                var plainTeam = Team.Create(
                    data.Name, data.Code, data.Description, data.ActiveDate,
                    Methodology.Kanban, SizingMethod.Count,
                    general.TimeZone, scheduling.DefaultCommitmentGraceDays, scheduling.DefaultWorkingWeek(),
                    actor, timestamp);

                await _organizationDbContext.Teams.AddAsync(plainTeam, cancellationToken);
                team = plainTeam;
            }

            // A row may represent an already-retired team. It is created active — the only way the domain
            // allows — and then deactivated through the same behavior the UI uses, so the deactivation
            // event fires. A freshly-created team has no memberships, so the only rule Deactivate can trip
            // is AsOfDate > ActiveDate, which the row validator has already enforced.
            if (!data.IsActive)
            {
                var deactivated = Deactivate(team, data.InactiveDate!.Value, actor, timestamp);
                if (deactivated.IsFailure)
                {
                    row.Failed(deactivated.Error);
                    continue;
                }
            }

            if (data.OwnerOrganizationCode is { } ownerCode)
            {
                var owned = owners!.Value.Bind(o => o.FindOrganization(ownerCode) is { } organizationId
                    ? o.Set(team.Id, organizationId, data.OwnerStartsOn ?? data.ActiveDate)
                    : Result.Failure($"No business organization has the code '{ownerCode}'."));
                if (owned.IsFailure)
                {
                    row.Failed(owned.Error);
                    continue;
                }
            }

            var added = await _linkWriter.AddImported(OrganizationLinkOwners.Team.Key, team.Id, links.Value, actor, cancellationToken);
            if (added.IsFailure)
                return added;

            row.Created(team.Id);
        }

        return Result.Success();
    }
    // Team and TeamOfTeams each define their own Deactivate(TeamDeactivatableArgs); there is no shared
    // BaseTeam method, so dispatch on the concrete type.
    private static Result Deactivate(BaseTeam team, LocalDate inactiveDate, EventActor actor, Instant timestamp)
    {
        var args = TeamDeactivatableArgs.Create(inactiveDate, actor, timestamp);

        return team switch
        {
            TeamOfTeams teamOfTeams => teamOfTeams.Deactivate(args),
            Team plainTeam => plainTeam.Deactivate(args),
            _ => Result.Failure($"Unsupported team type '{team.GetType().Name}'."),
        };
    }
}
