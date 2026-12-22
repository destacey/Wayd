using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.Metrics;
using Wayd.Common.Domain.Kpis;
using Wayd.Common.Domain.Metrics;

namespace Wayd.Common.Domain.Tests.Sut.Metrics;

public sealed class MetricSetTests
{
    private static readonly KpiSubjectTypeDescriptor Widget = new("test.metric-sets.widget", "Widget", "Widget");
    private static readonly KpiSubjectTypeDescriptor Gadget = new("test.metric-sets.gadget", "Gadget", "Gadget");

    private static readonly Instant Now = Instant.FromUtc(2026, 12, 19, 9, 0);
    private static readonly EventActor Actor = EventActor.User("user-1", Guid.NewGuid());

    private static readonly MetricChoice CycleTime = new("test.cycle-time", ShowOnHome: false, new MetricWindow(30, MetricWindowUnit.Days), KpiSampling.MedianOfAll);
    private static readonly MetricChoice Throughput = new("test.throughput");
    private static readonly MetricChoice Velocity = new("test.velocity");

    /// <summary>One more registered metric than a set may hold.</summary>
    private static readonly MetricDescriptor[] Known = [.. Enumerable.Range(1, MetricSet.MaxMetrics + 1)
        .Select(i => new MetricDescriptor(
            $"test.metric-sets.known-{i}", $"Known {i}", "Widgets made.", KpiMetricKind.Count, MetricUnit.Sizing, [Widget.Key]))];

    static MetricSetTests() => MetricCatalogue.Register(Known);

    [Fact]
    public void Create_ShouldStoreTheMetricsInOrder_AndRecordTheDefaultItReplaced()
    {
        // Arrange
        var subjectId = Guid.NewGuid();
        IReadOnlyList<MetricChoice> inherited = [Velocity, Throughput];

        // Act
        var result = MetricSet.Create(Widget, subjectId, inherited, [CycleTime, Throughput], Actor, Now);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        var set = result.Value;
        set.Id.Should().Be(MetricSet.IdFor(Widget.Key, subjectId));
        set.SubjectType.Should().Be(Widget.Key);
        set.SubjectId.Should().Be(subjectId);
        set.Metrics.Should().Equal(CycleTime, Throughput);

        var created = set.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<MetricSetCreatedEvent>().Subject;
        created.Id.Should().Be(set.Id);
        created.SubjectType.Should().Be(Widget.Key);
        created.SubjectId.Should().Be(subjectId);
        created.FromMetrics.Should().Equal(Velocity, Throughput);
        created.ToMetrics.Should().Equal(CycleTime, Throughput);
        created.Timestamp.Should().Be(Now);
        created.RelatedAggregates.Should().ContainSingle().Which.Should().Be(new AggregateReference("Widget", subjectId));
    }

    [Fact]
    public void Create_ShouldKeepASetEqualToTheDefault()
    {
        // Arrange
        IReadOnlyList<MetricChoice> inherited = [Velocity];

        // Act
        var result = MetricSet.Create(Widget, Guid.NewGuid(), inherited, [Velocity], Actor, Now);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        result.Value.Metrics.Should().Equal(Velocity);
        result.Value.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<MetricSetCreatedEvent>();
    }

    public static TheoryData<IReadOnlyList<MetricChoice>, string> InvalidSets() => new()
    {
        { Array.Empty<MetricChoice>(), MetricErrors.SetEmpty },
        { Known.Select(m => new MetricChoice(m.Code)).ToList(), MetricErrors.SetTooLong },
        { new[] { Velocity, new MetricChoice("TEST.VELOCITY") }, MetricErrors.MetricRepeated },
        { new[] { new MetricChoice(" ") }, MetricErrors.MetricRequired },
    };

    [Theory]
    [MemberData(nameof(InvalidSets))]
    public void Create_ShouldFail_WhenTheSetIsInvalid(IReadOnlyList<MetricChoice> metrics, string error)
    {
        // Arrange
        IReadOnlyList<MetricChoice> inherited = [Velocity];

        // Act
        var result = MetricSet.Create(Widget, Guid.NewGuid(), inherited, metrics, Actor, Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(error);
    }

    [Fact]
    public void Create_ShouldNotCountMetricsTheCatalogueDoesNotKnow_AgainstTheLimit()
    {
        // Arrange
        IReadOnlyList<MetricChoice> metrics =
        [
            .. Known.Take(MetricSet.MaxMetrics).Select(m => new MetricChoice(m.Code)),
            new MetricChoice("test.metric-sets.switched-off-1"),
            new MetricChoice("test.metric-sets.switched-off-2"),
        ];

        // Act
        var result = MetricSet.Create(Widget, Guid.NewGuid(), [Velocity], metrics, Actor, Now);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        result.Value.Metrics.Should().HaveCount(MetricSet.MaxMetrics + 2);
    }

    [Fact]
    public void Create_ShouldNotTakeTheCallersList()
    {
        // Arrange
        var metrics = new List<MetricChoice> { Velocity };

        // Act
        var set = MetricSet.Create(Widget, Guid.NewGuid(), [], metrics, Actor, Now).Value;
        metrics.Add(Throughput);

        // Assert
        set.Metrics.Should().Equal(Velocity);
    }

    [Fact]
    public void ChangeMetrics_ShouldReplaceTheSet_AndRecordBothEnds()
    {
        // Arrange
        var set = MetricSet.Create(Widget, Guid.NewGuid(), [], [Velocity, Throughput], Actor, Now).Value;
        set.ClearDomainEvents();
        var later = Now.Plus(Duration.FromHours(1));

        // Act
        var result = set.ChangeMetrics(Widget, [Throughput, CycleTime], Actor, later);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        result.Value.Should().BeTrue();
        set.Metrics.Should().Equal(Throughput, CycleTime);

        var changed = set.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<MetricSetMetricsChangedEvent>().Subject;
        changed.FromMetrics.Should().Equal(Velocity, Throughput);
        changed.ToMetrics.Should().Equal(Throughput, CycleTime);
        changed.Timestamp.Should().Be(later);
        changed.RelatedAggregates.Should().ContainSingle().Which.Should().Be(new AggregateReference("Widget", set.SubjectId));
    }

    [Fact]
    public void ChangeMetrics_ShouldRecordAChangedSetting()
    {
        // Arrange
        var set = MetricSet.Create(Widget, Guid.NewGuid(), [], [CycleTime], Actor, Now).Value;
        set.ClearDomainEvents();
        var shownOnHome = CycleTime with { ShowOnHome = true };

        // Act
        var result = set.ChangeMetrics(Widget, [shownOnHome], Actor, Now);

        // Assert
        result.Value.Should().BeTrue();
        set.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<MetricSetMetricsChangedEvent>()
            .Which.ToMetrics.Should().Equal(shownOnHome);
    }

    [Fact]
    public void ChangeMetrics_ShouldRaiseNothing_WhenNothingChanged()
    {
        // Arrange
        var set = MetricSet.Create(Widget, Guid.NewGuid(), [], [CycleTime, Throughput], Actor, Now).Value;
        set.ClearDomainEvents();

        // Act
        var result = set.ChangeMetrics(Widget, [CycleTime with { }, new MetricChoice("test.throughput")], Actor, Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeFalse();
        set.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void ChangeMetrics_ShouldFailAndKeepTheSet_WhenTheSetIsInvalid()
    {
        // Arrange
        var set = MetricSet.Create(Widget, Guid.NewGuid(), [], [Velocity], Actor, Now).Value;
        set.ClearDomainEvents();

        // Act
        var result = set.ChangeMetrics(Widget, [], Actor, Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(MetricErrors.SetEmpty);
        set.Metrics.Should().Equal(Velocity);
        set.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void ChangeMetrics_ShouldThrow_ForAnotherSubjectType()
    {
        // Arrange
        var set = MetricSet.Create(Widget, Guid.NewGuid(), [], [Velocity], Actor, Now).Value;

        // Act
        var act = () => set.ChangeMetrics(Gadget, [Throughput], Actor, Now);

        // Assert
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Reset_ShouldRecordTheSavedSetAndTheDefaultItReturnsTo()
    {
        // Arrange
        var set = MetricSet.Create(Widget, Guid.NewGuid(), [], [CycleTime], Actor, Now).Value;
        set.ClearDomainEvents();

        // Act
        set.Reset(Widget, [Velocity, Throughput], Actor, Now);

        // Assert
        var reset = set.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<MetricSetResetEvent>().Subject;
        reset.FromMetrics.Should().Equal(CycleTime);
        reset.ToMetrics.Should().Equal(Velocity, Throughput);
        reset.RelatedAggregates.Should().ContainSingle().Which.Should().Be(new AggregateReference("Widget", set.SubjectId));
    }

    [Fact]
    public void IdFor_ShouldDifferBySubject()
    {
        // Arrange
        var subjectId = Guid.NewGuid();

        // Act
        var widget = MetricSet.IdFor(Widget.Key, subjectId);

        // Assert
        widget.Should().Be(MetricSet.IdFor(Widget.Key, subjectId));
        widget.Should().NotBe(MetricSet.IdFor(Gadget.Key, subjectId));
        widget.Should().NotBe(MetricSet.IdFor(Widget.Key, Guid.NewGuid()));
    }
}
