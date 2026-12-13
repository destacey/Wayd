using Microsoft.Extensions.DependencyInjection;
using Moq;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Kpis.Metrics;
using Wayd.Common.Domain.Kpis;
using Wayd.Common.Domain.Metrics;
using Wayd.Infrastructure.Kpis;
using Wayd.Infrastructure.Metrics;
using Wayd.Work.Application.Persistence;
using Wayd.Work.Domain;

namespace Wayd.Infrastructure.Tests.Sut.Kpis;

/// <summary>
/// Pins that every KPI metric the application registers is computed by exactly one implementation, and that every
/// metric in the catalogue applies only to subject types that are registered.
/// </summary>
/// <remarks>
/// A metric without an implementation is never offered and a KPI sourced from it is never snapshotted; one naming a
/// subject type spelled differently from its module's registration is offered nowhere. Neither fails anywhere else:
/// Work names Organization's team type by its key, since it does not reference Organization.
/// </remarks>
public sealed class KpiMetricRegistrationTests
{
    private static ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();

        services.AddScoped(_ => new Mock<IWorkDbContext>().Object);
        services.AddScoped(_ => new Mock<IDispatcher>().Object);
        services.AddScoped(_ => new Mock<ISystemCalendar>().Object);

        services.AddMetricCatalogue();
        services.AddKpis();

        return services.BuildServiceProvider();
    }

    [Fact]
    public void EveryRegisteredMetric_HasExactlyOneImplementation()
    {
        // Arrange
        using var provider = BuildProvider();
        using var scope = provider.CreateScope();

        // Act
        var implemented = scope.ServiceProvider.GetServices<IKpiMetric>().Select(m => m.Descriptor.Code).ToList();

        // Assert
        implemented.Should().OnlyHaveUniqueItems();
        implemented.Should().BeEquivalentTo(WorkKpiMetrics.All.Select(m => m.Code));
        KpiMetrics.All.Select(m => m.Code).Should().Contain(implemented);
    }

    [Fact]
    public void EveryCatalogueMetric_IsRegistered()
    {
        // Arrange
        new ServiceCollection().AddMetricCatalogue();

        // Act
        var registered = MetricCatalogue.All;

        // Assert
        registered.Should().Contain(WorkMetrics.All);
    }

    [Fact]
    public void EveryMetric_AppliesOnlyToRegisteredSubjectTypes()
    {
        // Arrange: registering the services registers the subject types.
        using var provider = BuildProvider();

        // Act
        var unregistered = WorkMetrics.All
            .SelectMany(m => m.SubjectTypes)
            .Where(type => KpiSubjectTypes.Resolve(type) is not { IsSuccess: true } resolved || resolved.Value.Key != type)
            .ToList();

        // Assert
        unregistered.Should().BeEmpty("a metric's subject type must be spelled exactly as its module registers it");
    }
}
