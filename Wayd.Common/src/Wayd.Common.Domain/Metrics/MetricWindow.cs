namespace Wayd.Common.Domain.Metrics;

/// <summary>
/// The span a metric is computed over on a record's page: the last <paramref name="Length"/> days or periods.
/// </summary>
/// <param name="Length">How many days or periods.</param>
/// <param name="Unit">What the length counts.</param>
public sealed record MetricWindow(int Length, MetricWindowUnit Unit);
