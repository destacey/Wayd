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

namespace Wayd.ProductManagement.Application.Tests.Sut.Incidents.Queries;

public sealed class GetIncidentActivitiesQueryHandlerTests : ProductCommandTestBase
{
    private readonly Mock<IActivityLogReader> _activityLogReader = new();

    private GetIncidentActivitiesQueryHandler CreateSut() => new(DbContext, _activityLogReader.Object);

    [Fact]
    public async Task Handle_ReturnsNull_WhenIncidentDoesNotExist()
    {
        // Arrange
        var query = new GetIncidentActivitiesQuery(new IdOrKey(Guid.NewGuid()), new PageRequest());

        // Act
        var result = await CreateSut().Handle(query, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeNull();
        _activityLogReader.Verify(r => r.Read(It.IsAny<Guid>(), It.IsAny<string?>(), It.IsAny<PageRequest?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_ReturnsActivities_WhenIncidentExists()
    {
        // Arrange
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
        DbContext.AddIncident(incident);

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
            1,
            1,
            50);

        _activityLogReader
            .Setup(r => r.Read(incident.Id, "Incident", new PageRequest(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedResponse);

        // Act
        var result = await CreateSut().Handle(
            new GetIncidentActivitiesQuery(new IdOrKey(incident.Id), new PageRequest()),
            TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEquivalentTo(expectedResponse);
    }
}
