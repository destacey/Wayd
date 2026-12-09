using Microsoft.Extensions.Logging;
using Moq;
using NodaTime;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.Enums.Organization;
using Wayd.Planning.Application.PlanningIntervals.HealthChecks.Commands;
using Wayd.Planning.Application.Tests.Infrastructure;
using Wayd.Common.Domain.Enums.Planning;
using Wayd.Planning.Domain.Models;
using Wayd.Planning.Domain.Tests.Data;
using Wayd.Common.Domain.Events;

namespace Wayd.Planning.Application.Tests.Sut.PlanningIntervals.HealthChecks.Commands;

public class UpdatePlanningIntervalObjectiveHealthCheckCommandHandlerTests : IDisposable
{
    private readonly FakePlanningDbContext _dbContext;
    private readonly UpdatePlanningIntervalObjectiveHealthCheckCommandHandler _handler;
    private readonly Mock<ILogger<UpdatePlanningIntervalObjectiveHealthCheckCommandHandler>> _mockLogger = new();
    private readonly Mock<IDateTimeProvider> _mockDateTimeProvider = new();
    private readonly Instant _now = Instant.FromUtc(2026, 4, 1, 0, 0);
    private readonly PlanningIntervalObjectiveFaker _objectiveFaker;
    private readonly EmployeeFaker _employeeFaker = new();

    public UpdatePlanningIntervalObjectiveHealthCheckCommandHandlerTests()
    {
        _dbContext = new FakePlanningDbContext();
        _mockDateTimeProvider.Setup(d => d.Now).Returns(_now);

        var team = new PlanningTeamFaker(TeamType.Team).Generate();
        _objectiveFaker = new PlanningIntervalObjectiveFaker(Guid.NewGuid(), team, ObjectiveStatus.NotStarted, false);

        _handler = new UpdatePlanningIntervalObjectiveHealthCheckCommandHandler(
            _dbContext, _mockDateTimeProvider.Object, Mock.Of<ICurrentUser>(), _mockLogger.Object);
    }

    private (PlanningIntervalObjective objective, PlanningIntervalObjectiveHealthCheck healthCheck) Seed()
    {
        var employee = _employeeFaker.Generate();
        var objective = _objectiveFaker.Generate();
        var hc = objective.AddHealthCheck(HealthStatus.Healthy, employee.Id, _now.Plus(Duration.FromDays(7)), "old", EventActor.System, _now).Value;

        // EF loads ReportedBy through Include; the handler maps it after the update, so set it here.
        typeof(Wayd.Common.Domain.Models.HealthChecks.HealthCheckBase)
            .GetProperty(nameof(PlanningIntervalObjectiveHealthCheck.ReportedBy))!
            .GetSetMethod(nonPublic: true)!
            .Invoke(hc, [employee]);

        _dbContext.AddPlanningIntervalObjective(objective);
        return (objective, hc);
    }

    [Fact]
    public async Task Handle_WhenValid_AppliesUpdateToAggregateAndSaves()
    {
        var (objective, hc) = Seed();
        var newExpiration = _now.Plus(Duration.FromDays(14));
        var command = new UpdatePlanningIntervalObjectiveHealthCheckCommand(
            objective.PlanningIntervalId, objective.Id, hc.Id, HealthStatus.AtRisk, newExpiration, "new note");

        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        // The mapped DTO depends on the Mapster registration AddPlanningApplication makes, so the integration
        // tests cover it; this checks the aggregate changed and was saved.
        hc.Status.Should().Be(HealthStatus.AtRisk);
        hc.Expiration.Should().Be(newExpiration);
        hc.Note.Should().Be("new note");
        _dbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_WhenObjectiveNotFound_ReturnsFailure()
    {
        var command = new UpdatePlanningIntervalObjectiveHealthCheckCommand(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), HealthStatus.AtRisk, _now.Plus(Duration.FromDays(7)), null);

        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("not found");
        _dbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_WhenObjectiveIsInAnotherPlanningInterval_ReturnsFailureAndChangesNothing()
    {
        // Arrange
        var (objective, hc) = Seed();
        var command = new UpdatePlanningIntervalObjectiveHealthCheckCommand(
            Guid.NewGuid(), objective.Id, hc.Id, HealthStatus.AtRisk, _now.Plus(Duration.FromDays(14)), "new note");

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("not found");
        hc.Status.Should().Be(HealthStatus.Healthy);
        hc.Note.Should().Be("old");
        _dbContext.SaveChangesCallCount.Should().Be(0);
    }

    public void Dispose() => _dbContext.Dispose();
}
