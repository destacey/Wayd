using AwesomeAssertions;
using Moq;
using NodaTime;
using Wayd.Common.Application.Activities;
using Wayd.Common.Application.Activities.Dtos;
using Wayd.Common.Application.Models;
using Wayd.Common.Domain.Events;
using Wayd.ProductManagement.Application.Incidents.Queries;
using Wayd.ProductManagement.Application.Tests.Infrastructure;
using Wayd.ProductManagement.Domain;
using Wayd.ProductManagement.Domain.Models;
using Wayd.ProductManagement.Domain.Tests.Data;
using Wayd.Tests.Shared.Extensions;

namespace Wayd.ProductManagement.Application.Tests.Sut.Incidents.Queries;

public sealed class GetIncidentActivitiesQueryHandlerTests : ProductCommandTestBase
{
    private readonly Mock<IActivityLogReader> _activityLogReader = new();

    private int _incidentKey;

    private GetIncidentActivitiesQueryHandler CreateSut() => new(DbContext, _activityLogReader.Object);

    [Fact]
    public async Task Handle_ReturnsNull_WhenIncidentDoesNotExist()
    {
        // Arrange
        SeedIncident();
        var query = new GetIncidentActivitiesQuery(new IdOrKey(Guid.NewGuid()), new PageRequest());

        // Act
        var result = await CreateSut().Handle(query, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeNull();
        _activityLogReader.VerifyNoOtherCalls();
    }

    private Incident SeedIncident()
    {
        var workflow = DeliveryWorkflowFactory.Published(DeliveryWorkflowFactory.Seeded(ProductWorkflowOwners.Incident));
        var incident = Incident.Create(
            "Checkout unavailable",
            null,
            null,
            ActingEmployeeId,
            Guid.CreateVersion7(),
            Now,
            null,
            null,
            [],
            DeliveryWorkflowFactory.Initial(workflow),
            EventActor.System,
            Now,
            ActingEmployeeId,
            ActingEmployeeId).Value;
        incident.SetPrivate(i => i.Key, ++_incidentKey);
        DbContext.AddIncident(incident);

        return incident;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_ReadsTheRequestedPage_OfTheIncidentAsked(bool byKey)
    {
        // Arrange
        SeedIncident();
        var incident = SeedIncident();
        SeedIncident();
        var paging = new PageRequest(2, 10);

        var expectedResponse = new PagedResponse<ActivityLogDto>(
            [
                new()
                {
                    Id = 1,
                    EventType = "IncidentCreatedEvent",
                    DomainArea = "ProductManagement",
                    AggregateType = "Incident",
                    AggregateId = incident.Id,
                    ActorKind = EventActorKind.User,
                    Timestamp = Instant.FromUnixTimeSeconds(100),
                    Payload = "{}",
                    Summary = "Incident Created",
                },
            ],
            11,
            2,
            10);

        _activityLogReader
            .Setup(r => r.ReadWithoutRepeats(incident.Id, "Incident", "IncidentTimelineLinkRecordedEvent", "Link", paging, It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedResponse);

        // Act
        var result = await CreateSut().Handle(
            new GetIncidentActivitiesQuery(byKey ? new IdOrKey(incident.Key) : new IdOrKey(incident.Id), paging),
            TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEquivalentTo(expectedResponse);
    }
}
