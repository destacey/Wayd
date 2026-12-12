using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NodaTime;
using Wayd.Common.Application.Models;
using Wayd.Common.Models;
using Wayd.Planning.Application.PlanningIntervals.Queries;
using Wayd.Planning.Application.Tests.Infrastructure;
using Wayd.Planning.Domain.Tests.Data;

namespace Wayd.Planning.Application.Tests.Sut.PlanningIntervals.Queries;

public sealed class GetPlanningIntervalCalendarQueryHandlerTests : IDisposable
{
    private readonly FakePlanningDbContext _dbContext = new();
    private readonly GetPlanningIntervalCalendarQueryHandler _handler;

    public GetPlanningIntervalCalendarQueryHandlerTests()
    {
        _handler = new GetPlanningIntervalCalendarQueryHandler(
            _dbContext,
            NullLogger<GetPlanningIntervalCalendarQueryHandler>.Instance);
    }

    public void Dispose() => _dbContext.Dispose();

    [Fact]
    public async Task Handle_ExistingPlanningInterval_MapsItsIdentityAndDates()
    {
        // Arrange
        var dates = new LocalDateRange(new LocalDate(2026, 7, 1), new LocalDate(2026, 7, 28));
        var planningInterval = new PlanningIntervalFaker()
            .WithKey(42)
            .WithName("PI 26.3")
            .WithDateRange(dates)
            .WithIterations(dates)
            .Generate();
        _dbContext.AddPlanningInterval(planningInterval);

        // Act
        var result = await _handler.Handle(new GetPlanningIntervalCalendarQuery(new IdOrKey(planningInterval.Id)), TestContext.Current.CancellationToken);

        // Assert
        result.Should().NotBeNull();
        result!.Id.Should().Be(planningInterval.Id);
        result.Key.Should().Be(42);
        result.Name.Should().Be("PI 26.3");
        result.Start.Should().Be(dates.Start);
        result.End.Should().Be(dates.End);
        result.IterationSchedules.Should().HaveCount(planningInterval.Iterations.Count);
    }

    [Fact]
    public async Task Handle_LookedUpByKey_ReturnsThatPlanningIntervalsKey()
    {
        // Arrange
        _dbContext.AddPlanningInterval(new PlanningIntervalFaker().WithKey(6).Generate());
        var planningInterval = new PlanningIntervalFaker()
            .WithKey(7)
            .Generate();
        _dbContext.AddPlanningInterval(planningInterval);

        // Act
        var result = await _handler.Handle(new GetPlanningIntervalCalendarQuery(new IdOrKey("7")), TestContext.Current.CancellationToken);

        // Assert
        result.Should().NotBeNull();
        result!.Id.Should().Be(planningInterval.Id);
        result.Key.Should().Be(7);
    }

    [Fact]
    public async Task Handle_UnknownPlanningInterval_ReturnsNull()
    {
        // Arrange
        _dbContext.AddPlanningInterval(new PlanningIntervalFaker().WithKey(26).Generate());

        // Act
        var result = await _handler.Handle(new GetPlanningIntervalCalendarQuery(new IdOrKey("27")), TestContext.Current.CancellationToken);

        // Assert
        result.Should().BeNull();
    }
}
