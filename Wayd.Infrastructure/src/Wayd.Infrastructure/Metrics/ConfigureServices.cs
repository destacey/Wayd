using Microsoft.Extensions.DependencyInjection;
using Wayd.Common.Application.Metrics;
using Wayd.Organization.Application.Teams;
using Wayd.Work.Application.WorkTeams.Metrics;
using Wayd.Work.Domain;

namespace Wayd.Infrastructure.Metrics;

internal static class ConfigureServices
{
    /// <summary>
    /// Registers every module's metrics in the metric catalogue, which records' pages and KPIs both read, and every
    /// kind of record that can carry a metric set, and what computes each module's metrics for those records' pages. A
    /// metric not registered here is unknown to both.
    /// </summary>
    /// <remarks>
    /// Computing a metric for a KPI is wired in <c>AddKpis</c>. A metric set's subject types are the KPI subject types
    /// registered there, each joining here with the implementation that answers for its metric set; a subject type
    /// with none is refused by every metric set endpoint. Implementations are registered by hand, as for KPIs.
    /// </remarks>
    internal static IServiceCollection AddMetricCatalogue(this IServiceCollection services)
    {
        WorkMetrics.Register();

        services.AddScoped<IMetricSubjectType, TeamMetricSubjectType>();
        services.AddScoped<MetricSubjectResolver>();

        services.AddScoped<IMetricCalculator, TeamMetricCalculator>();

        return services;
    }
}
