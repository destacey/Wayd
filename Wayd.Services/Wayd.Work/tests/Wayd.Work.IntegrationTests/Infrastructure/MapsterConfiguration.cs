using Mapster;
using Mapster.Utils;
using Wayd.Common.Application.Employees.Dtos;
using Wayd.Work.Application.WorkTeams.Dtos;

namespace Wayd.Work.IntegrationTests.Infrastructure;

/// <summary>
/// Registers the application's Mapster mappings exactly as the host does at startup, so handlers that
/// project with <c>ProjectToType</c> translate here as they do in production. Thread-safe and idempotent.
/// </summary>
internal static class MapsterConfiguration
{
    private static readonly Lazy<bool> _initialized = new(() =>
    {
        // Common as well as Work: a work item maps its people through EmployeeNavigationDto's own configuration.
        foreach (var assembly in new[] { typeof(EmployeeNavigationDto).Assembly, typeof(TeamBacklogHealthDto).Assembly })
        {
            TypeAdapterConfig.GlobalSettings.Scan(assembly);
            TypeAdapterConfig.GlobalSettings.ScanInheritedTypes(assembly);
        }

        return true;
    });

    public static void Ensure() => _ = _initialized.Value;
}
