using Mapster;
using Mapster.Utils;
using Wayd.Common.Application.Scoring.ScoringModels.Dtos;
using Wayd.ProjectPortfolioManagement.Application.Projects.Dtos;

namespace Wayd.ProjectPortfolioManagement.IntegrationTests.Infrastructure;

/// <summary>
/// Registers the application's Mapster mappings exactly as the host does at startup, so handlers that map
/// with <c>.Adapt&lt;&gt;</c> behave here as they do in production. Thread-safe and idempotent.
/// </summary>
internal static class MapsterConfiguration
{
    private static readonly Lazy<bool> _initialized = new(() =>
    {
        // The shared application layer's too: PPM reads scoring models through its DTOs.
        foreach (var assembly in new[] { typeof(ProjectStatusHistoryDto).Assembly, typeof(ScoringModelDetailsDto).Assembly })
        {
            TypeAdapterConfig.GlobalSettings.Scan(assembly);
            TypeAdapterConfig.GlobalSettings.ScanInheritedTypes(assembly);
        }
        return true;
    });

    public static void Ensure() => _ = _initialized.Value;
}
