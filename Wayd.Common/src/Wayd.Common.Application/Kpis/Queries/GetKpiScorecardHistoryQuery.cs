using Wayd.Common.Application.Kpis.Dtos;
using Wayd.Common.Application.Persistence;
using Wayd.Common.Domain.Kpis;

namespace Wayd.Common.Application.Kpis.Queries;

/// <summary>
/// The values of each KPI on a record's scorecard, oldest first, for drawing their history on the scorecard's cards:
/// every value, up to the newest <see cref="GetKpiScorecardHistoryQueryHandler.MaxValues"/>. Null when the record does
/// not exist or the caller cannot read it.
/// </summary>
/// <param name="SubjectType">The record's registered subject type.</param>
/// <param name="SubjectId">The record's id.</param>
/// <param name="Closed">Whether to read the closed KPIs rather than the active ones.</param>
public sealed record GetKpiScorecardHistoryQuery(string SubjectType, Guid SubjectId, bool Closed = false)
    : IQuery<Result<List<KpiHistoryDto>?>>;

/// <summary>Rejects malformed input before the record is resolved.</summary>
public sealed class GetKpiScorecardHistoryQueryValidator : CustomValidator<GetKpiScorecardHistoryQuery>
{
    public GetKpiScorecardHistoryQueryValidator()
    {
        RuleFor(q => q.SubjectType).NotEmpty().MaximumLength(KpiSubjectTypeDescriptor.KeyMaxLength);
        RuleFor(q => q.SubjectId).NotEmpty();
    }
}

/// <summary>Reads the KPIs' values once the record's subject type allows it.</summary>
public sealed class GetKpiScorecardHistoryQueryHandler(KpiSubjectAccessResolver accessResolver, IKpisDbContext dbContext)
    : IQueryHandler<GetKpiScorecardHistoryQuery, Result<List<KpiHistoryDto>?>>
{
    /// <summary>
    /// The most values read per KPI: years of weekly or daily values, more than a card can draw apart, while a KPI read
    /// several times a day cannot make a scorecard load without bound.
    /// </summary>
    public const int MaxValues = 500;

    private readonly KpiSubjectAccessResolver _accessResolver = accessResolver;
    private readonly IKpisDbContext _dbContext = dbContext;

    public async Task<Result<List<KpiHistoryDto>?>> Handle(GetKpiScorecardHistoryQuery request, CancellationToken cancellationToken)
    {
        var resolved = await _accessResolver.Resolve(request.SubjectType, request.SubjectId, cancellationToken);
        if (resolved.IsFailure)
            return Result.Failure<List<KpiHistoryDto>?>(resolved.Error);

        if (resolved.Value is not { } subject)
            return Result.Success<List<KpiHistoryDto>?>(null);

        var subjectType = subject.SubjectType;
        var status = request.Closed ? KpiStatus.Closed : KpiStatus.Active;

        var newestFirst = await _dbContext.Kpis
            .Where(k => k.SubjectType == subjectType && k.SubjectId == request.SubjectId && k.Status == status)
            .Select(k => new
            {
                k.Id,
                Points = k.Measurements
                    .OrderByDescending(m => m.PeriodEnd)
                    .ThenByDescending(m => m.MeasuredAt)
                    .Take(MaxValues)
                    .Select(m => new KpiPointDto(m.PeriodStart, m.PeriodEnd, m.Value, m.MeasuredAt))
                    .ToList(),
            })
            .ToListAsync(cancellationToken);

        return newestFirst.Select(k => new KpiHistoryDto(k.Id, Enumerable.Reverse(k.Points).ToList())).ToList();
    }
}
