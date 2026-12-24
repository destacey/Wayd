using Wayd.Common.Application.BusinessOrganizations.Dtos;
using Wayd.Common.Application.Persistence;
using Wayd.Common.Domain.BusinessOrganizations;

namespace Wayd.Common.Application.BusinessOrganizations.Ownership.Queries;

/// <summary>
/// Which business organization owned each of the records on every day from <paramref name="From"/> to
/// <paramref name="To"/> inclusive. For one day, give it as both.
/// </summary>
/// <remarks>
/// <para>
/// The one place the inheritance rule is applied: on a day a record has a parent it has its parent's owner, and at the top
/// of the hierarchy it has the owner set for it, or the root of the tree when none is. A module never works it out itself.
/// </para>
/// <para>
/// Asks nothing of the caller, so send it only about records they can read. An id no record has is answered as a record
/// at the top with no owner set.
/// </para>
/// </remarks>
/// <param name="SubjectType">The records' registered subject type.</param>
/// <param name="SubjectIds">The records' ids.</param>
/// <param name="From">The first day.</param>
/// <param name="To">The last day.</param>
public sealed record GetRecordOwnersQuery(string SubjectType, IReadOnlyCollection<Guid> SubjectIds, LocalDate From, LocalDate To)
    : IQuery<Result<RecordOwners>>;

public sealed class GetRecordOwnersQueryValidator : CustomValidator<GetRecordOwnersQuery>
{
    public GetRecordOwnersQueryValidator()
    {
        RuleFor(q => q.SubjectType).NotEmpty();
        RuleFor(q => q.SubjectIds).NotNull();
        RuleFor(q => q.To).GreaterThanOrEqualTo(q => q.From);
    }
}

/// <summary>The owners of the records asked about, over the days asked about.</summary>
/// <param name="Periods">Each record's owners in date order. A record's periods cover every day, without gaps.</param>
/// <param name="Organizations">Every business organization the periods name, by its id.</param>
public sealed record RecordOwners(
    IReadOnlyList<ResolvedOwnerPeriod> Periods, IReadOnlyDictionary<Guid, BusinessOrganizationReferenceDto> Organizations)
{
    private readonly ILookup<Guid, ResolvedOwnerPeriod> _bySubject = Periods.ToLookup(p => p.SubjectId);

    /// <summary>The record's owners in date order; empty for a record that was not asked about.</summary>
    public IEnumerable<ResolvedOwnerPeriod> Of(Guid subjectId) => _bySubject[subjectId];

    /// <summary>The record's owner on the day, or null for a record or a day that was not asked about.</summary>
    public ResolvedOwnerPeriod? On(Guid subjectId, LocalDate date) => _bySubject[subjectId].FirstOrDefault(p => p.Includes(date));
}

/// <summary>Days on which one business organization owned a record, and where that came from.</summary>
/// <param name="SubjectId">The record.</param>
/// <param name="OrganizationId">The business organization that owned it.</param>
/// <param name="Start">The first day, no earlier than the first asked about.</param>
/// <param name="End">The last day, inclusive and no later than the last asked about.</param>
/// <param name="SetOn">
/// The record the owner is set on: the record itself, or the one above it that it inherits from. Null when none was set
/// and the owner is the root of the tree.
/// </param>
public sealed record ResolvedOwnerPeriod(Guid SubjectId, Guid OrganizationId, LocalDate Start, LocalDate End, OwnershipSubject? SetOn)
{
    /// <summary>Whether the period covers <paramref name="date"/>, both ends inclusive.</summary>
    public bool Includes(LocalDate date) => Start <= date && date <= End;
}

/// <summary>One record that can be owned by a business organization.</summary>
/// <param name="SubjectType">Its registered subject type.</param>
/// <param name="SubjectId">Its id.</param>
public sealed record OwnershipSubject(string SubjectType, Guid SubjectId);

public sealed class GetRecordOwnersQueryHandler(IBusinessOrganizationsDbContext dbContext, OwnershipSubjectResolver subjects)
    : IQueryHandler<GetRecordOwnersQuery, Result<RecordOwners>>
{
    private readonly IBusinessOrganizationsDbContext _dbContext = dbContext;
    private readonly OwnershipSubjectResolver _subjects = subjects;

    public async Task<Result<RecordOwners>> Handle(GetRecordOwnersQuery request, CancellationToken cancellationToken)
    {
        var subjectType = _subjects.Find(request.SubjectType);
        if (subjectType.IsFailure)
            return Result.Failure<RecordOwners>(subjectType.Error);

        var asked = request.SubjectIds.Distinct().Select(id => new Node(subjectType.Value.Descriptor, id)).ToList();
        if (asked.Count == 0)
            return new RecordOwners([], new Dictionary<Guid, BusinessOrganizationReferenceDto>());

        var parents = await ReadHierarchy(asked, request.From, request.To, cancellationToken);
        var ownerships = await ReadOwnerships([.. asked.Concat(parents.SelectMany(g => g.Select(p => p.Parent))).Distinct()], cancellationToken);
        var rootId = await _dbContext.BusinessOrganizations.Where(o => o.IsRoot).Select(o => o.Id).SingleAsync(cancellationToken);

        var walk = new Walk(parents, ownerships, rootId);

        List<ResolvedOwnerPeriod> periods = [.. asked.SelectMany(node => Join(walk.Owners(node, request.From, request.To, []))
            .Select(s => new ResolvedOwnerPeriod(node.Id, s.OrganizationId, s.Start, s.End, s.SetOn is { } on ? new OwnershipSubject(on.Type.Key, on.Id) : null)))];

        var organizationIds = periods.Select(p => p.OrganizationId).Distinct().ToList();
        var organizations = await _dbContext.BusinessOrganizations
            .AsNoTracking()
            .Where(o => organizationIds.Contains(o.Id))
            .ToListAsync(cancellationToken);

        return new RecordOwners(periods, organizations.ToDictionary(o => o.Id, BusinessOrganizationReferenceDto.From));
    }

    /// <summary>Every parent the records and those above them had in the days, one query per kind of record per level.</summary>
    private async Task<ILookup<Node, ParentDays>> ReadHierarchy(IReadOnlyCollection<Node> asked, LocalDate from, LocalDate to, CancellationToken cancellationToken)
    {
        List<(Node Child, ParentDays Days)> parents = [];
        HashSet<Node> seen = [.. asked];
        IReadOnlyCollection<Node> level = asked;
        while (level.Count > 0)
        {
            List<Node> next = [];
            foreach (var group in level.GroupBy(n => n.Type))
            {
                var subjectType = _subjects.Find(group.Key.Key);
                if (subjectType.IsFailure)
                    throw new InvalidOperationException($"A record has a parent of type '{group.Key.Key}', which nothing answers for. Register its {nameof(IOwnershipSubjectType)}.");

                foreach (var period in await subjectType.Value.GetParentPeriods([.. group.Select(n => n.Id)], from, to, cancellationToken))
                {
                    var parent = new Node(period.ParentSubjectType, period.ParentId);
                    parents.Add((new Node(group.Key, period.ChildId), new(parent, period.Start ?? LocalDate.MinIsoValue, period.End ?? LocalDate.MaxIsoValue)));
                    if (seen.Add(parent))
                        next.Add(parent);
                }
            }

            level = next;
        }

        return parents.OrderBy(p => p.Days.Start).ToLookup(p => p.Child, p => p.Days);
    }

    private async Task<Dictionary<Guid, RecordOwnership>> ReadOwnerships(IReadOnlyCollection<Node> nodes, CancellationToken cancellationToken)
    {
        var ids = nodes.Select(n => RecordOwnership.IdFor(n.Type, n.Id)).ToList();

        return await _dbContext.RecordOwnerships
            .AsNoTracking()
            .Include(o => o.Periods)
            .Where(o => ids.Contains(o.Id))
            .ToDictionaryAsync(o => o.Id, cancellationToken);
    }

    /// <summary>Joins neighbouring days with the same owner set on the same record, whatever path led there.</summary>
    private static List<OwnedDays> Join(IEnumerable<OwnedDays> days)
    {
        List<OwnedDays> joined = [];
        foreach (var next in days)
        {
            if (joined.Count > 0 && joined[^1] is var last && last.OrganizationId == next.OrganizationId && last.SetOn == next.SetOn)
                joined[^1] = last with { End = next.End };
            else
                joined.Add(next);
        }

        return joined;
    }

    private readonly record struct Node(OwnershipSubjectTypeDescriptor Type, Guid Id);

    private readonly record struct ParentDays(Node Parent, LocalDate Start, LocalDate End);

    private readonly record struct OwnedDays(Guid OrganizationId, LocalDate Start, LocalDate End, Node? SetOn);

    /// <summary>Follows each record up its hierarchy, splitting the days wherever a parent or an owner changes.</summary>
    private sealed class Walk(ILookup<Node, ParentDays> parents, Dictionary<Guid, RecordOwnership> ownerships, Guid rootId)
    {
        /// <param name="beneath">
        /// The records walked through to get here. Two teams may each have been the other's parent on different days, so
        /// this only meets itself when the data says both on one day.
        /// </param>
        public IEnumerable<OwnedDays> Owners(Node node, LocalDate from, LocalDate to, HashSet<Node> beneath)
        {
            HashSet<Node> path = [.. beneath, node];
            var day = from;
            foreach (var period in parents[node])
            {
                if (period.End < day || period.Start > to || path.Contains(period.Parent))
                    continue;

                var start = LocalDate.Max(period.Start, day);
                var end = LocalDate.Min(period.End, to);
                if (day < start)
                {
                    foreach (var owned in Set(node, day, start.PlusDays(-1)))
                        yield return owned;
                }

                foreach (var owned in Owners(period.Parent, start, end, path))
                    yield return owned;

                if (end == to)
                    yield break;
                day = end.PlusDays(1);
            }

            foreach (var owned in Set(node, day, to))
                yield return owned;
        }

        /// <summary>The owners set on a record itself, with the root of the tree on the days before the first.</summary>
        private IEnumerable<OwnedDays> Set(Node node, LocalDate from, LocalDate to)
        {
            var day = from;
            var periods = ownerships.GetValueOrDefault(RecordOwnership.IdFor(node.Type, node.Id))?.Periods ?? [];
            foreach (var period in periods.Where(p => p.DateRange.Start <= to && p.DateRange.EffectiveEnd >= from))
            {
                if (day < period.DateRange.Start)
                    yield return new(rootId, day, period.DateRange.Start.PlusDays(-1), null);

                var end = LocalDate.Min(period.DateRange.EffectiveEnd, to);
                yield return new(period.OrganizationId, LocalDate.Max(period.DateRange.Start, from), end, node);

                if (end == to)
                    yield break;
                day = end.PlusDays(1);
            }

            yield return new(rootId, day, to, null);
        }
    }
}
