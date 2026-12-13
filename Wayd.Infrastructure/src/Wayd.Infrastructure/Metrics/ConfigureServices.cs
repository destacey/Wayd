using Microsoft.Extensions.DependencyInjection;
using Wayd.Work.Domain;

namespace Wayd.Infrastructure.Metrics;

internal static class ConfigureServices
{
    /// <summary>
    /// Registers every module's metrics in the metric catalogue, which records' pages and KPIs both read. A metric not
    /// registered here is unknown to both.
    /// </summary>
    /// <remarks>
    /// Only registration, no services: computing a metric for a KPI is wired in <c>AddKpis</c>.
    /// </remarks>
    internal static IServiceCollection AddMetricCatalogue(this IServiceCollection services)
    {
        WorkMetrics.Register();

        return services;
    }
}
