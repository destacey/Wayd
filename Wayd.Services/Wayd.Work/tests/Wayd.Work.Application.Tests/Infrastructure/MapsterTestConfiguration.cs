using Mapster;
using Mapster.Utils;
using Wayd.Common.Application.Employees.Dtos;
using Wayd.Work.Application.WorkTeams.Dtos;

namespace Wayd.Work.Application.Tests.Infrastructure;

/// <summary>
/// Registers the application's Mapster mappings exactly as the host does at startup, so handler tests
/// that project through <c>IMapFrom</c> configurations see the same registration the running
/// application uses. Thread-safe and idempotent — call from any test class constructor that needs it.
/// </summary>
public static class MapsterTestConfiguration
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
