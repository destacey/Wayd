using CSharpFunctionalExtensions;
using NodaTime;
using AwesomeAssertions;
using NodaTime.Testing;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Metrics;
using Wayd.Common.Application.Metrics.Commands;
using Wayd.Common.Application.Tests.Infrastructure;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.Metrics;
using Wayd.Common.Domain.Metrics;
using Wayd.Tests.Shared;
using Wayd.Tests.Shared.Infrastructure;
using static Wayd.Common.Application.Tests.Infrastructure.MetricSetTestHarness;

namespace Wayd.Common.Application.Tests.Sut.Metrics.Commands;

public sealed class ResetMetricSetCommandHandlerTests
{
    private static readonly Instant Now = Instant.FromUtc(2026, 12, 19, 9, 0);

    private readonly MetricSetTestHarness _harness = new();
    private readonly FakeKpisDbContext _dbContext = new();
    private readonly Mock<ICurrentUser> _currentUser = new();
    private readonly TestingDateTimeProvider _dateTimeProvider = new(new FakeClock(Now));

    public ResetMetricSetCommandHandlerTests() => _currentUser.Setup(u => u.GetUserId()).Returns("user-1");

    private ResetMetricSetCommandHandler CreateHandler() =>
        new(_dbContext, _harness.Resolver, _harness.Principal.Object, _currentUser.Object, _dateTimeProvider);

    private async Task<Result> Reset() =>
        await CreateHandler().Handle(new ResetMetricSetCommand(Gadget.Key, _harness.SubjectId), TestContext.Current.CancellationToken);

    private MetricSet Saved(params MetricChoice[] metrics)
    {
        var set = MetricSet.Create(Gadget, _harness.SubjectId, [], metrics, EventActor.System, Now).Value;
        set.ClearDomainEvents();
        _dbContext.AddMetricSets(set);
        return set;
    }

    [Fact]
    public async Task Handle_ShouldRemoveTheSavedSet_RecordingTheDefaultItReturnsTo()
    {
        // Arrange
        _harness.SubjectIs(defaultSet: [Velocity, CycleTime]);
        var set = Saved(new MetricChoice(Wip.Code));

        // Act
        var result = await Reset();

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        _dbContext.SaveChangesCallCount.Should().Be(1);
        _dbContext.SavedMetricSets.Should().BeEmpty();

        var reset = set.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<MetricSetResetEvent>().Subject;
        reset.FromMetrics.Should().Equal(new MetricChoice(Wip.Code));
        reset.ToMetrics.Should().Equal(new MetricChoice(Velocity.Code), new MetricChoice(CycleTime.Code));
        reset.Timestamp.Should().Be(Now);
    }

    [Fact]
    public async Task Handle_ShouldChangeNothing_WhenNoSetIsSaved()
    {
        // Arrange
        _harness.SubjectIs();

        // Act
        var result = await Reset();

        // Assert
        result.IsSuccess.Should().BeTrue();
        _dbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldRefuse_WhenTheCallerCannotManage()
    {
        // Arrange
        _harness.SubjectIs(canManage: false);
        Saved(new MetricChoice(Wip.Code));

        // Act
        var result = await Reset();

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(MetricAccessErrors.CannotManage);
        _dbContext.SaveChangesCallCount.Should().Be(0);
        _dbContext.SavedMetricSets.Should().ContainSingle();
    }

    [Fact]
    public async Task Handle_ShouldReportNotFound_WhenTheCallerCannotReadTheRecord()
    {
        // Arrange
        _harness.SubjectIsHidden();

        // Act
        var result = await Reset();

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(MetricAccessErrors.NotFound);
        _dbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldReportAConflict_WhenAnotherSaveChangedTheSetMeanwhile()
    {
        // Arrange
        _harness.SubjectIs();
        Saved(new MetricChoice(Wip.Code));
        _dbContext.NextSaveThrows = new Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException("collided");
        _dbContext.WhenNextSaveThrows = () => Saved(new MetricChoice(Wip.Code, ShowOnHome: false));

        // Act
        var result = await Reset();

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(MetricAccessErrors.Conflict);
        _dbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_ShouldSucceed_WhenAnotherResetRemovedTheSetMeanwhile()
    {
        // Arrange
        _harness.SubjectIs();
        Saved(new MetricChoice(Wip.Code));
        _dbContext.NextSaveThrows = new Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException("collided");

        // Act
        var result = await Reset();

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        _dbContext.SavedMetricSets.Should().BeEmpty();
        _dbContext.SaveChangesCallCount.Should().Be(1);
    }
}
