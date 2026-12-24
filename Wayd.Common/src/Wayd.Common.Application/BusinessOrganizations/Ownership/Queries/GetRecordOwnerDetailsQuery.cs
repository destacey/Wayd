using Wayd.Common.Application.BusinessOrganizations.Dtos;
using Wayd.Common.Application.BusinessOrganizations.Ownership.Dtos;
using Wayd.Common.Application.Persistence;
using Wayd.Common.Domain.BusinessOrganizations;

namespace Wayd.Common.Application.BusinessOrganizations.Ownership.Queries;

/// <summary>
/// Reads one record's owner on a day, with the owners set on the record itself. Null when the record does not exist or
/// the caller cannot read it; fails when its kind cannot be owned.
/// </summary>
/// <param name="SubjectType">The record's registered subject type, such as <c>organization.team</c>.</param>
/// <param name="SubjectId">The record's id.</param>
/// <param name="AsAt">The day, past or future; today when null.</param>
public sealed record GetRecordOwnerDetailsQuery(string SubjectType, Guid SubjectId, LocalDate? AsAt = null) : IQuery<Result<RecordOwnerDetailsDto?>>;

public sealed class GetRecordOwnerDetailsQueryHandler(
    IBusinessOrganizationsDbContext dbContext,
    OwnershipSubjectResolver subjects,
    IDispatcher dispatcher,
    ISystemCalendar systemCalendar) : IQueryHandler<GetRecordOwnerDetailsQuery, Result<RecordOwnerDetailsDto?>>
{
    private readonly IBusinessOrganizationsDbContext _dbContext = dbContext;
    private readonly OwnershipSubjectResolver _subjects = subjects;
    private readonly IDispatcher _dispatcher = dispatcher;
    private readonly ISystemCalendar _systemCalendar = systemCalendar;

    public async Task<Result<RecordOwnerDetailsDto?>> Handle(GetRecordOwnerDetailsQuery request, CancellationToken cancellationToken)
    {
        var subjectType = _subjects.Find(request.SubjectType);
        if (subjectType.IsFailure)
            return Result.Failure<RecordOwnerDetailsDto?>(subjectType.Error);

        var access = await subjectType.Value.Resolve(request.SubjectId, cancellationToken);
        if (access is null)
            return Result.Success<RecordOwnerDetailsDto?>(null);

        var asAt = request.AsAt ?? await _systemCalendar.Today(cancellationToken);
        var owners = await _dispatcher.Send(new GetRecordOwnersQuery(request.SubjectType, [request.SubjectId], asAt, asAt), cancellationToken);
        if (owners.IsFailure)
            return Result.Failure<RecordOwnerDetailsDto?>(owners.Error);

        var owner = owners.Value.On(request.SubjectId, asAt)!;
        var parents = await subjectType.Value.GetParentPeriods([request.SubjectId], asAt, asAt, cancellationToken);

        return new RecordOwnerDetailsDto
        {
            Name = access.Name,
            AsAt = asAt,
            Owner = owners.Value.Organizations[owner.OrganizationId],
            SetOn = await Source(owner.SetOn, cancellationToken),
            IsInherited = parents.Count > 0,
            CanAssign = await _subjects.CanAssign(access, cancellationToken),
            Periods = await ReadPeriods(RecordOwnership.IdFor(subjectType.Value.Descriptor, request.SubjectId), cancellationToken),
        };
    }

    /// <summary>Names the record the owner is set on, if the caller can read it.</summary>
    private async Task<RecordOwnerSourceDto?> Source(OwnershipSubject? setOn, CancellationToken cancellationToken)
    {
        if (setOn is null)
            return null;

        var access = await _subjects.Find(setOn.SubjectType).Value.Resolve(setOn.SubjectId, cancellationToken);

        return new RecordOwnerSourceDto(setOn.SubjectType, setOn.SubjectId, access?.Name);
    }

    private async Task<IReadOnlyList<RecordOwnerPeriodDto>> ReadPeriods(Guid ownershipId, CancellationToken cancellationToken)
    {
        var ownership = await _dbContext.RecordOwnerships
            .AsNoTracking()
            .Include(o => o.Periods)
            .FirstOrDefaultAsync(o => o.Id == ownershipId, cancellationToken);
        if (ownership is null)
            return [];

        var organizationIds = ownership.Periods.Select(p => p.OrganizationId).Distinct().ToList();
        var organizations = (await _dbContext.BusinessOrganizations
                .AsNoTracking()
                .Where(o => organizationIds.Contains(o.Id))
                .ToListAsync(cancellationToken))
            .ToDictionary(o => o.Id, BusinessOrganizationReferenceDto.From);

        return [.. ownership.Periods.Select(p =>
            new RecordOwnerPeriodDto(p.Id, organizations[p.OrganizationId], p.DateRange.Start, p.DateRange.End))];
    }
}
