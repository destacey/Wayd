using Mapster;
using Wayd.Common.Application.Activities.Dtos;
using Wayd.Common.Application.Dtos;
using Wayd.Common.Application.Persistence;

namespace Wayd.Common.Application.Activities;

/// <inheritdoc cref="IActivityLogReader"/>
public sealed class ActivityLogReader(IActivityLogDbContext dbContext, IKpisDbContext kpisDbContext) : IActivityLogReader
{
    /// <summary>The aggregate type every KPI event is filed under.</summary>
    private const string KpiAggregateType = "Kpi";

    private readonly IActivityLogDbContext _dbContext = dbContext;
    private readonly IKpisDbContext _kpisDbContext = kpisDbContext;

    public Task<PagedResponse<ActivityLogDto>> Read(
        Guid aggregateId,
        string? aggregateType = null,
        PageRequest? paging = null,
        CancellationToken cancellationToken = default) =>
        Read(aggregateId, aggregateType, eventTypes: null, hiddenEventTypes: null, parts: null, repeats: null, paging ?? new(), cancellationToken);

    public Task<PagedResponse<ActivityLogDto>> ReadWithParts(
        Guid aggregateId,
        string aggregateType,
        string partType,
        IReadOnlyCollection<Guid> partIds,
        PageRequest? paging = null,
        CancellationToken cancellationToken = default) =>
        Read(aggregateId, aggregateType, eventTypes: null, hiddenEventTypes: null, (partType, partIds), repeats: null, paging ?? new(), cancellationToken);

    public Task<PagedResponse<ActivityLogDto>> ReadEventTypes(
        Guid aggregateId,
        string aggregateType,
        IReadOnlyCollection<string> eventTypes,
        PageRequest? paging = null,
        CancellationToken cancellationToken = default) =>
        Read(aggregateId, aggregateType, eventTypes, hiddenEventTypes: null, parts: null, repeats: null, paging ?? new(), cancellationToken);

    public Task<PagedResponse<ActivityLogDto>> ReadWithoutEventTypes(
        Guid aggregateId,
        string aggregateType,
        IReadOnlyCollection<string> hiddenEventTypes,
        PageRequest? paging = null,
        CancellationToken cancellationToken = default) =>
        Read(aggregateId, aggregateType, eventTypes: null, hiddenEventTypes, parts: null, repeats: null, paging ?? new(), cancellationToken);

    public Task<PagedResponse<ActivityLogDto>> ReadWithoutRepeats(
        Guid aggregateId,
        string aggregateType,
        string repeatingEventType,
        string heldType,
        PageRequest? paging = null,
        CancellationToken cancellationToken = default) =>
        Read(aggregateId, aggregateType, eventTypes: null, hiddenEventTypes: null, parts: null, (repeatingEventType, heldType), paging ?? new(), cancellationToken);

    private async Task<PagedResponse<ActivityLogDto>> Read(
        Guid aggregateId,
        string? aggregateType,
        IReadOnlyCollection<string>? eventTypes,
        IReadOnlyCollection<string>? hiddenEventTypes,
        (string Type, IReadOnlyCollection<Guid> Ids)? parts,
        (string EventType, string HeldType)? repeats,
        PageRequest paging,
        CancellationToken cancellationToken)
    {
        var hasType = !string.IsNullOrWhiteSpace(aggregateType);

        var own = _dbContext.ActivityLogs.Where(a => a.AggregateId == aggregateId);

        var related = _dbContext.ActivityLogs
            .SelectMany(a => a.RelatedAggregates, (a, r) => new { a.Id, r.AggregateId, r.AggregateType })
            .Where(r => r.AggregateId == aggregateId);

        // Filtered here rather than inside the predicates as "no type or this type": that form reaches SQL as
        // an OR on a parameter, which keeps the optimizer from seeking the index on it.
        if (hasType)
        {
            own = own.Where(a => a.AggregateType == aggregateType);
            related = related.Where(r => r.AggregateType == aggregateType);
        }

        if (repeats is var (repeatingEventType, heldType))
        {
            own = own.Where(a => a.EventType != repeatingEventType
                || !_dbContext.ActivityLogs.Any(held => held.AggregateType == heldType
                    && held.Timestamp == a.Timestamp
                    && held.RelatedAggregates.Any(r => r.AggregateId == aggregateId && r.AggregateType == aggregateType)));
        }

        // Two id sets unioned rather than one predicate ORing the entry's columns with an EXISTS over its
        // related rows. Each half can seek its own (AggregateId, AggregateType) index; the OR spans two
        // tables, so no single index answers it.
        var ownIds = own.Select(o => o.Id);
        string? partType = null;
        Guid[] partIds = [];
        if (parts is { } p)
        {
            (partType, partIds) = (p.Type, [.. p.Ids]);
            ownIds = ownIds.Concat(_dbContext.ActivityLogs
                .Where(a => a.AggregateType == partType && partIds.Contains(a.AggregateId))
                .Select(a => a.Id));
        }

        var query = _dbContext.ActivityLogs
            .AsNoTracking()
            .Where(a => ownIds.Concat(related.Select(r => r.Id)).Contains(a.Id));

        if (eventTypes is not null)
        {
            var types = eventTypes.ToArray();
            query = query.Where(a => types.Contains(a.EventType));
        }

        if (hiddenEventTypes is not null)
        {
            var hidden = hiddenEventTypes.ToArray();
            query = query.Where(a => !hidden.Contains(a.EventType));
        }

        var totalCount = await query.CountAsync(cancellationToken);

        // Keep the tiebreaks: one command's events often share a Timestamp, and Skip/Take over a sort the
        // database may break differently per query can return an entry on two pages or on neither. Ordinal
        // orders entries from one unit of work as raised; Id settles the rest identically on every read.
        var items = await query
            .Include(a => a.Employee)
            .OrderByDescending(a => a.Timestamp)
            .ThenByDescending(a => a.Ordinal)
            .ThenByDescending(a => a.Id)
            .Skip(paging.Skip)
            .Take(paging.PageSize)
            .ToListAsync(cancellationToken);

        var dtos = items
            .Select(entry => entry.Adapt<ActivityLogDto>() with
            {
                // Ignoring case to agree with the query, which matched the type under the database's case-insensitive
                // collation; an ordinal compare marks a record's own entries related when the caller's casing differs.
                IsRelated = !IsPart(entry.AggregateId, entry.AggregateType) && (entry.AggregateId != aggregateId
                    || (hasType && !string.Equals(entry.AggregateType, aggregateType, StringComparison.OrdinalIgnoreCase))),
            })
            .ToList();

        return new PagedResponse<ActivityLogDto>(await NameKpis(dtos, cancellationToken), totalCount, paging.Page, paging.PageSize);

        bool IsPart(Guid id, string type) =>
            partType is not null && partIds.Contains(id) && string.Equals(type, partType, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Names the KPI each related KPI entry was raised on.
    /// </summary>
    /// <remarks>
    /// Done here rather than by each module reading its record's log: KPIs are a Common model that any module's
    /// record carries, so every record's Activity lists them, and no module knows what a KPI is. A KPI since removed
    /// is left unnamed.
    /// </remarks>
    private async Task<List<ActivityLogDto>> NameKpis(List<ActivityLogDto> dtos, CancellationToken cancellationToken)
    {
        static bool RaisedOnAKpi(ActivityLogDto d) =>
            d.IsRelated && d.RaisedOn is null && string.Equals(d.AggregateType, KpiAggregateType, StringComparison.OrdinalIgnoreCase);

        var kpiIds = dtos
            .Where(RaisedOnAKpi)
            .Select(d => d.AggregateId)
            .Distinct()
            .ToList();

        if (kpiIds.Count == 0)
            return dtos;

        var kpis = await _kpisDbContext.Kpis
            .Where(k => kpiIds.Contains(k.Id))
            .Select(k => new { k.Id, k.Key, k.Name })
            .ToDictionaryAsync(k => k.Id, cancellationToken);

        return [.. dtos.Select(d =>
            RaisedOnAKpi(d) && kpis.TryGetValue(d.AggregateId, out var kpi)
                ? d with { RaisedOn = NavigationDto.Create(kpi.Id, kpi.Key, kpi.Name) }
                : d)];
    }
}
