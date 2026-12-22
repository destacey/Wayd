using Wayd.Common.Domain.Employees;
using Wayd.Common.Domain.Kpis;
using Wayd.Common.Domain.Metrics;

namespace Wayd.Common.Application.Persistence;

/// <summary>
/// The tables of the <c>Kpis</c> schema: every KPI and its measurements across every subject type, the organization's
/// categories, and the metric sets records have chosen.
/// </summary>
/// <remarks>
/// The boundary of measuring a record, over the one metric catalogue: KPIs and metric sets share its subject types,
/// access rule and calculations, so they would move to a context of their own together.
/// </remarks>
public interface IKpisDbContext
{
    /// <summary>
    /// Every KPI. Reads are keyed by (<c>SubjectType</c>, <c>SubjectId</c>) — <c>SubjectId</c> alone is only unique
    /// within a subject type.
    /// </summary>
    /// <remarks>
    /// Read through this set only after the subject type has said the caller may see the record. Load
    /// <c>Measurements</c> with <c>.Include</c> before changing them: the overlap rule checks the loaded ones only.
    /// </remarks>
    DbSet<Kpi> Kpis { get; }

    /// <summary>
    /// Every measurement, for reading a scorecard's latest values without loading each KPI's history. Change them only
    /// through <see cref="Kpi"/>.
    /// </summary>
    DbSet<KpiMeasurement> KpiMeasurements { get; }

    /// <summary>The organization's KPI categories, one list for every subject type.</summary>
    DbSet<KpiCategory> KpiCategories { get; }

    /// <summary>
    /// Every saved metric set, one per record that has chosen its own. Read through this set only after the subject
    /// type has said the caller may see the record.
    /// </summary>
    DbSet<MetricSet> MetricSets { get; }

    /// <summary>The shared employee table, for naming who took a measurement.</summary>
    DbSet<Employee> Employees { get; }

    /// <summary>
    /// Writes the KPI's own row on the next save although nothing on it changed, so its row version catches another
    /// save of the same KPI made at the same moment.
    /// </summary>
    /// <remarks>
    /// For a measurement change, which otherwise writes only the measurement's row: two overlapping periods recorded at
    /// once would each pass the overlap rule against the measurements their request loaded.
    /// </remarks>
    void TouchKpi(Kpi kpi);

    /// <summary>
    /// Forgets every change not yet saved, so a save that failed for one KPI is not attempted again with the next.
    /// </summary>
    void DiscardUnsavedChanges();

    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
