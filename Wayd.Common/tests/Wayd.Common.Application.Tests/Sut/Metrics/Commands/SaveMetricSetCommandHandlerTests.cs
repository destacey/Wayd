using CSharpFunctionalExtensions;
using NodaTime;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using NodaTime.Testing;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Metrics;
using Wayd.Common.Application.Metrics.Commands;
using Wayd.Common.Application.Tests.Infrastructure;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.Metrics;
using Wayd.Common.Domain.Kpis;
using Wayd.Common.Domain.Metrics;
using Wayd.Tests.Shared;
using Wayd.Tests.Shared.Infrastructure;
using static Wayd.Common.Application.Tests.Infrastructure.MetricSetTestHarness;

namespace Wayd.Common.Application.Tests.Sut.Metrics.Commands;

public sealed class SaveMetricSetCommandHandlerTests
{
    private static readonly Instant Now = Instant.FromUtc(2026, 12, 19, 9, 0);

    private readonly MetricSetTestHarness _harness = new();
    private readonly FakeKpisDbContext _dbContext = new();
    private readonly Mock<ICurrentUser> _currentUser = new();
    private readonly TestingDateTimeProvider _dateTimeProvider = new(new FakeClock(Now));

    public SaveMetricSetCommandHandlerTests() => _currentUser.Setup(u => u.GetUserId()).Returns("user-1");

    private SaveMetricSetCommandHandler CreateHandler() =>
        new(_dbContext, _harness.Resolver, _harness.Principal.Object, _currentUser.Object, _dateTimeProvider);

    private async Task<Result> Save(params MetricChoiceInput[] metrics) =>
        await CreateHandler().Handle(new SaveMetricSetCommand(Gadget.Key, _harness.SubjectId, metrics), TestContext.Current.CancellationToken);

    private MetricSet Saved(params MetricChoice[] metrics)
    {
        var set = MetricSet.Create(Gadget, _harness.SubjectId, [], metrics, EventActor.System, Now).Value;
        set.ClearDomainEvents();
        _dbContext.AddMetricSets(set);
        return set;
    }

    [Fact]
    public async Task Handle_ShouldCreateTheSet_RecordingTheDefaultItReplaced()
    {
        // Arrange
        _harness.SubjectIs(defaultSet: [Velocity, CycleTime]);
        var window = new MetricWindow(30, MetricWindowUnit.Days);

        // Act
        var result = await Save(
            new MetricChoiceInput("TEST.metric-sets.cycle-time", false, window, KpiSampling.MedianOfAll),
            new MetricChoiceInput(Wip.Code, true, null, null));

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        _dbContext.SaveChangesCallCount.Should().Be(1);
        var set = _dbContext.SavedMetricSets.Should().ContainSingle().Subject;
        set.Id.Should().Be(MetricSet.IdFor(Gadget.Key, _harness.SubjectId));
        set.Metrics.Should().Equal(
            new MetricChoice(CycleTime.Code, false, window, KpiSampling.MedianOfAll),
            new MetricChoice(Wip.Code));

        var created = set.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<MetricSetCreatedEvent>().Subject;
        created.FromMetrics.Should().Equal(new MetricChoice(Velocity.Code), new MetricChoice(CycleTime.Code));
        created.Actor.EmployeeId.Should().Be(_harness.EmployeeId);
        created.Timestamp.Should().Be(Now);
    }

    [Fact]
    public async Task Handle_ShouldChangeTheSavedSet()
    {
        // Arrange
        _harness.SubjectIs();
        var set = Saved(new MetricChoice(Velocity.Code));

        // Act
        var result = await Save(new MetricChoiceInput(Wip.Code, false, null, null), new MetricChoiceInput(Velocity.Code, true, null, null));

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        _dbContext.SaveChangesCallCount.Should().Be(1);
        set.Metrics.Should().Equal(new MetricChoice(Wip.Code, false), new MetricChoice(Velocity.Code));
        set.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<MetricSetMetricsChangedEvent>();
    }

    [Fact]
    public async Task Handle_ShouldNotSave_WhenNothingChanged()
    {
        // Arrange
        _harness.SubjectIs();
        var set = Saved(new MetricChoice(Velocity.Code));

        // Act
        var result = await Save(new MetricChoiceInput(Velocity.Code, true, null, null));

        // Assert
        result.IsSuccess.Should().BeTrue();
        _dbContext.SaveChangesCallCount.Should().Be(0);
        set.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_ShouldKeepASavedMetricThatNoLongerApplies()
    {
        // Arrange
        _harness.SubjectIs(applicable: [CycleTime]);
        var set = Saved(new MetricChoice(Velocity.Code), new MetricChoice(CycleTime.Code));

        // Act
        var result = await Save(new MetricChoiceInput(CycleTime.Code, true, null, null), new MetricChoiceInput(Velocity.Code, true, null, null));

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        set.Metrics.Select(m => m.Code).Should().Equal(CycleTime.Code, Velocity.Code);
        _dbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_ShouldKeepADefaultMetricThatNoLongerApplies_OnTheFirstSave()
    {
        // Arrange
        _harness.SubjectIs(defaultSet: [Velocity], applicable: [CycleTime]);

        // Act
        var result = await Save(new MetricChoiceInput(Velocity.Code, false, null, null));

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        _dbContext.SaveChangesCallCount.Should().Be(1);
        _dbContext.SavedMetricSets.Should().ContainSingle().Which.Metrics.Should().Equal(new MetricChoice(Velocity.Code, ShowOnHome: false));
    }

    [Fact]
    public async Task Handle_ShouldRefuseAddingAMetricThatDoesNotApply()
    {
        // Arrange
        _harness.SubjectIs(defaultSet: [CycleTime], applicable: [CycleTime]);

        // Act
        var result = await Save(new MetricChoiceInput(Wip.Code, true, null, null));

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Work in Progress does not apply to Gadget One.");
        _dbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldRefuseAnUnknownMetric()
    {
        // Arrange
        _harness.SubjectIs();

        // Act
        var result = await Save(new MetricChoiceInput("test.metric-sets.unknown", true, null, null));

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(MetricErrors.UnknownMetric("test.metric-sets.unknown"));
        _dbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldRefuseSettingsTheMetricDoesNotTake()
    {
        // Arrange
        _harness.SubjectIs();

        // Act
        var result = await Save(new MetricChoiceInput(Wip.Code, true, null, KpiSampling.MedianOfAll));

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Work in Progress takes no sampling.");
        _dbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldRefuseAMetricNamedTwice()
    {
        // Arrange
        _harness.SubjectIs();

        // Act
        var result = await Save(new MetricChoiceInput(Wip.Code, true, null, null), new MetricChoiceInput(Wip.Code.ToUpperInvariant(), false, null, null));

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(MetricErrors.MetricRepeated);
        _dbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldRefuse_WhenTheCallerCannotManage()
    {
        // Arrange
        _harness.SubjectIs(canManage: false);

        // Act
        var result = await Save(new MetricChoiceInput(Wip.Code, true, null, null));

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(MetricAccessErrors.CannotManage);
        _dbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldReportNotFound_WhenTheCallerCannotReadTheRecord()
    {
        // Arrange
        _harness.SubjectIsHidden();

        // Act
        var result = await Save(new MetricChoiceInput(Wip.Code, true, null, null));

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(MetricAccessErrors.NotFound);
        _dbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldReportAConflict_WhenTheSaveCollides()
    {
        // Arrange
        _harness.SubjectIs();
        _dbContext.NextSaveThrows = new DbUpdateConcurrencyException("collided");

        // Act
        var result = await Save(new MetricChoiceInput(Wip.Code, true, null, null));

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(MetricAccessErrors.Conflict);
        _dbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_ShouldLetAnUnrelatedSaveFailurePropagate()
    {
        // Arrange
        _harness.SubjectIs();
        _dbContext.NextSaveThrows = new DbUpdateException("string or binary data would be truncated");

        // Act
        var act = () => Save(new MetricChoiceInput(Wip.Code, true, null, null));

        // Assert
        await act.Should().ThrowAsync<DbUpdateException>();
        _dbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_ShouldCarryASavedMetricTheCatalogueNoLongerKnows_AtItsPosition()
    {
        // Arrange
        _harness.SubjectIs();
        var retired = new MetricChoice("test.metric-sets.retired", ShowOnHome: false);
        var set = Saved(new MetricChoice(Velocity.Code), retired, new MetricChoice(Wip.Code));

        // Act
        var result = await Save(new MetricChoiceInput(Wip.Code, true, null, null), new MetricChoiceInput(Velocity.Code, true, null, null));

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        _dbContext.SaveChangesCallCount.Should().Be(1);
        set.Metrics.Should().Equal(new MetricChoice(Wip.Code), retired, new MetricChoice(Velocity.Code));
    }
}
