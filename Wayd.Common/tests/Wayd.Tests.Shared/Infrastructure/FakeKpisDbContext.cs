using Microsoft.EntityFrameworkCore;
using Wayd.Common.Application.Persistence;
using Wayd.Common.Domain.Employees;
using Wayd.Common.Domain.Kpis;
using Wayd.Common.Domain.Metrics;

namespace Wayd.Tests.Shared.Infrastructure;

/// <summary>
/// An in-memory <see cref="IKpisDbContext"/> for the KPI and metric set handlers and the modules' subject types.
/// </summary>
/// <remarks>
/// <see cref="KpiMeasurements"/> is read from the KPIs' own measurements, as the real context's table would be, so a
/// test adds measurements through the aggregate only.
/// </remarks>
public sealed class FakeKpisDbContext : IKpisDbContext
{
    private readonly List<Kpi> _kpis = [];
    private readonly List<KpiCategory> _categories = [];
    private readonly List<Employee> _employees = [];
    private readonly List<MetricSet> _metricSets = [];

    public DbSet<Kpi> Kpis => _kpis.AsDbSet();
    public DbSet<KpiMeasurement> KpiMeasurements => _kpis.SelectMany(k => k.Measurements).ToList().AsDbSet();
    public DbSet<KpiCategory> KpiCategories => _categories.AsDbSet();
    public DbSet<Employee> Employees => _employees.AsDbSet();
    public DbSet<MetricSet> MetricSets => _metricSets.AsDbSet();

    /// <summary>The saved metric sets, as the handlers left them.</summary>
    public IReadOnlyList<MetricSet> SavedMetricSets => _metricSets;

    /// <summary>The number of times <see cref="SaveChangesAsync"/> has been called, including saves that threw.</summary>
    public int SaveChangesCallCount { get; private set; }

    /// <summary>When set, the next save throws it, as a collision with another change would.</summary>
    public Exception? NextSaveThrows { get; set; }

    /// <summary>Run when <see cref="NextSaveThrows"/> is thrown: what another request wrote meanwhile.</summary>
    public Action? WhenNextSaveThrows { get; set; }

    /// <summary>The KPIs <see cref="TouchKpi"/> was called for, in order.</summary>
    public List<Kpi> TouchedKpis { get; } = [];

    public void TouchKpi(Kpi kpi) => TouchedKpis.Add(kpi);

    /// <summary>The number of times <see cref="DiscardUnsavedChanges"/> has been called.</summary>
    public int DiscardCallCount { get; private set; }

    public void DiscardUnsavedChanges() => DiscardCallCount++;

    public void AddKpis(params Kpi[] kpis) => _kpis.AddRange(kpis);

    public void AddCategories(params KpiCategory[] categories) => _categories.AddRange(categories);

    public void AddEmployees(params Employee[] employees) => _employees.AddRange(employees);

    public void AddMetricSets(params MetricSet[] sets) => _metricSets.AddRange(sets);

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken)
    {
        SaveChangesCallCount++;

        if (NextSaveThrows is { } exception)
        {
            NextSaveThrows = null;
            WhenNextSaveThrows?.Invoke();
            throw exception;
        }

        return Task.FromResult(0);
    }
}
