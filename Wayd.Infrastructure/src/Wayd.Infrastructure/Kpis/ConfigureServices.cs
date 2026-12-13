using Microsoft.Extensions.DependencyInjection;
using Wayd.Common.Application.Kpis;
using Wayd.Common.Application.Kpis.Metrics;
using Wayd.Organization.Application.Teams;
using Wayd.Organization.Domain;
using Wayd.ProjectPortfolioManagement.Application.Portfolios;
using Wayd.ProjectPortfolioManagement.Application.Programs;
using Wayd.ProjectPortfolioManagement.Application.Projects;
using Wayd.ProjectPortfolioManagement.Application.StrategicInitiatives;
using Wayd.ProjectPortfolioManagement.Domain;
using Wayd.Work.Application.WorkTeams.Kpis;
using Wayd.Work.Domain;

namespace Wayd.Infrastructure.Kpis;

internal static class ConfigureServices
{
    /// <summary>
    /// Registers every kind of record that can carry KPIs: its subject type descriptor and the implementation that
    /// answers who may read and change its KPIs.
    /// </summary>
    /// <remarks>
    /// Descriptors and implementations are registered together, one line each, so a module joining is visible in one
    /// place, as for discussions. Implementations are registered by hand rather than by the marker scan, which binds
    /// each class to its first interface only. A subject type not registered here is refused by every KPI endpoint,
    /// and its KPI events are filed under the KPI alone.
    /// <para>
    /// Metrics are registered the same way: each module's metrics in the catalogue, its KPI metrics over them, then the
    /// implementation that computes each KPI metric. A KPI metric with no implementation is not offered, and a KPI
    /// already sourced from it is skipped by the snapshot job with a warning.
    /// </para>
    /// </remarks>
    internal static IServiceCollection AddKpis(this IServiceCollection services)
    {
        OrganizationKpiSubjects.Register();
        PpmKpiSubjects.Register();

        services.AddScoped<IKpiSubjectType, TeamKpiSubjectType>();
        services.AddScoped<IKpiSubjectType, ProjectKpiSubjectType>();
        services.AddScoped<IKpiSubjectType, ProgramKpiSubjectType>();
        services.AddScoped<IKpiSubjectType, PortfolioKpiSubjectType>();
        services.AddScoped<IKpiSubjectType, StrategicInitiativeKpiSubjectType>();

        WorkMetrics.Register();
        WorkKpiMetrics.Register();

        services.AddScoped<IKpiMetric, TeamCycleTimeMetric>();

        services.AddScoped<KpiSnapshotter>();
        services.AddScoped<KpiSubjectAccessResolver>();
        services.AddScoped<KpiCommandScope>();
        services.AddScoped<IKpiWriter, KpiWriter>();

        return services;
    }
}
