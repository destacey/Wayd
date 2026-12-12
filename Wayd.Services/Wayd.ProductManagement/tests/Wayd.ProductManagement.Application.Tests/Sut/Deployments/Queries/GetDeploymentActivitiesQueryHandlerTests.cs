using AwesomeAssertions;
using Moq;
using NodaTime;
using Wayd.Common.Application.Activities;
using Wayd.Common.Application.Activities.Dtos;
using Wayd.Common.Application.Models;
using Wayd.Common.Domain.Events;
using Wayd.ProductManagement.Application.Deployments.Queries;
using Wayd.ProductManagement.Application.Tests.Infrastructure;
using Wayd.ProductManagement.Domain.Tests.Data;

namespace Wayd.ProductManagement.Application.Tests.Sut.Deployments.Queries;

public class GetDeploymentActivitiesQueryHandlerTests : IDisposable
{
    private readonly FakeProductManagementDbContext _dbContext = new();
    private readonly Mock<IActivityLogReader> _activityLogReader = new();
    private readonly GetDeploymentActivitiesQueryHandler _handler;
    private readonly DeploymentFaker _deploymentFaker = new();

    public GetDeploymentActivitiesQueryHandlerTests()
    {
        _handler = new GetDeploymentActivitiesQueryHandler(_dbContext, _activityLogReader.Object);
    }

    [Fact]
    public async Task Handle_ReturnsNull_WhenDeploymentDoesNotExist()
    {
        // Act
        var result = await _handler.Handle(
            new GetDeploymentActivitiesQuery(new IdOrKey(Guid.NewGuid()), new PageRequest()),
            TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeNull();
        _activityLogReader.Verify(r => r.Read(It.IsAny<Guid>(), It.IsAny<string?>(), It.IsAny<PageRequest?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_ReturnsActivities_WhenDeploymentExists()
    {
        // Arrange
        var deployment = _deploymentFaker.Generate();
        _dbContext.AddDeployment(deployment);

        var expectedActivities = new List<ActivityLogDto>
        {
            new()
            {
                Id = 1,
                EventType = "DeploymentStartedEvent",
                DomainArea = "ProductManagement",
                AggregateType = "Deployment",
                AggregateId = deployment.Id,
                ActorKind = EventActorKind.User,
                Timestamp = Instant.FromUnixTimeSeconds(100),
                Payload = "{}",
                Summary = "Deployment Started"
            }
        };

        var expectedResponse = new PagedResponse<ActivityLogDto>(expectedActivities, 1, 1, 50);

        _activityLogReader
            .Setup(r => r.Read(deployment.Id, "Deployment", new PageRequest(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedResponse);

        // Act
        var result = await _handler.Handle(
            new GetDeploymentActivitiesQuery(new IdOrKey(deployment.Id), new PageRequest()),
            TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEquivalentTo(expectedResponse);
    }

    public void Dispose() => _dbContext.Dispose();
}
