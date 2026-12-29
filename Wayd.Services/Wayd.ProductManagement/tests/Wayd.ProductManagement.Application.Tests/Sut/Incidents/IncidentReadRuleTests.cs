using AwesomeAssertions;
using Moq;
using Wayd.Common.Application.Activities;
using Wayd.Common.Application.Activities.Dtos;
using Wayd.Common.Application.FeatureManagement;
using Wayd.Common.Application.Models;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.FeatureManagement;
using Wayd.Common.Domain.ModuleManagement;
using Wayd.ProductManagement.Application.Incidents;
using Wayd.ProductManagement.Application.Tests.Infrastructure;
using Wayd.ProductManagement.Domain;
using Wayd.ProductManagement.Domain.Models;
using Wayd.ProductManagement.Domain.Tests.Data;

namespace Wayd.ProductManagement.Application.Tests.Sut.Incidents;

public sealed class IncidentReadRuleTests : ProductCommandTestBase
{
    private readonly Mock<IFeatureFlags> _featureFlags = new();

    public IncidentReadRuleTests()
    {
        Flag(Modules.Names.ProductManagement, true);
        Flag(FeatureFlags.Names.IncidentManagement, true);
        MayView(true);
    }

    private IncidentReadRule CreateSut() => new(DbContext, CurrentPrincipal.Object, _featureFlags.Object);

    private void Flag(string name, bool enabled) =>
        _featureFlags.Setup(f => f.IsEnabled(name, It.IsAny<CancellationToken>())).ReturnsAsync(enabled);

    private void MayView(bool allowed) =>
        CurrentPrincipal.Setup(p => p.HasPermission(IncidentReadRule.ViewPermission, It.IsAny<CancellationToken>())).ReturnsAsync(allowed);

    private Incident SeedIncident(string title = "Checkout unavailable")
    {
        var workflow = DeliveryWorkflowFactory.Published(DeliveryWorkflowFactory.Seeded(ProductWorkflowOwners.Incident));
        var incident = Incident.Create(
            title, null, null, ActingEmployeeId, Guid.CreateVersion7(), Now, null, null, [],
            DeliveryWorkflowFactory.Initial(workflow), EventActor.System, Now, ActingEmployeeId, ActingEmployeeId).Value;
        DbContext.AddIncident(incident);
        return incident;
    }

    [Fact]
    public async Task ReadActivity_ShouldListALinkChangeOnce_AsTheActivityEndpointDoes()
    {
        // Arrange
        var incidentId = Guid.CreateVersion7();
        var paging = new PageRequest(2, 10);
        var page = new PagedResponse<ActivityLogDto>([], 11, 2, 10);
        var reader = new Mock<IActivityLogReader>();
        reader
            .Setup(r => r.ReadWithoutRepeats(incidentId, "Incident", "IncidentTimelineLinkRecordedEvent", "Link", paging, It.IsAny<CancellationToken>()))
            .ReturnsAsync(page);

        // Act
        var activity = await CreateSut().ReadActivity(incidentId, reader.Object, paging, TestContext.Current.CancellationToken);

        // Assert
        activity.Should().BeSameAs(page);
    }

    [Fact]
    public async Task Readable_ShouldHoldTheIncidentsTheSearchMatches()
    {
        // Arrange
        var incident = SeedIncident();
        SeedIncident("Search is slow");

        // Act
        var readable = await CreateSut().Readable("Checkout", TestContext.Current.CancellationToken);

        // Assert
        readable.Should().ContainSingle(r => r.Id == incident.Id);
    }

    [Theory]
    [InlineData(Modules.Names.ProductManagement)]
    [InlineData(FeatureFlags.Names.IncidentManagement)]
    public async Task Readable_ShouldBeNull_WhileIncidentsAreSwitchedOff(string flag)
    {
        // Arrange
        SeedIncident();
        Flag(flag, false);

        // Act
        var readable = await CreateSut().Readable(null, TestContext.Current.CancellationToken);

        // Assert
        readable.Should().BeNull();
    }

    [Fact]
    public async Task Readable_ShouldBeNull_WhenTheCallerCannotViewIncidents()
    {
        // Arrange
        SeedIncident();
        MayView(false);

        // Act
        var readable = await CreateSut().Readable(null, TestContext.Current.CancellationToken);

        // Assert
        readable.Should().BeNull();
    }
}
