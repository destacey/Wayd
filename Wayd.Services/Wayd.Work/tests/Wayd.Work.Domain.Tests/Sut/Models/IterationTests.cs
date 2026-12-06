using NodaTime;
using NodaTime.Extensions;
using NodaTime.Testing;
using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.Enums.AppIntegrations;
using Wayd.Common.Domain.Enums.Organization;
using Wayd.Common.Domain.Enums.Planning;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.Planning.Iterations;
using Wayd.Common.Domain.Models;
using Wayd.Common.Domain.Models.Planning.Iterations;
using Wayd.Work.Domain.Models;
using Wayd.Work.Domain.Tests.Data;
using Wayd.Tests.Shared;

namespace Wayd.Work.Domain.Tests.Sut.Models;

public class IterationTests
{
    private readonly TestingDateTimeProvider _dateTimeProvider;
    private readonly IterationFaker _faker = new();

    public IterationTests()
    {
        _dateTimeProvider = new(new FakeClock(DateTime.UtcNow.ToInstant()));
    }

    [Fact]
    public void Update_WhenOnlyTheNameChanges_RaisesOnlyTheDetailsEvent()
    {
        // Arrange
        var iteration = _faker.Generate();
        var previous = new IterationDetails(iteration.Name, iteration.Type);

        // Act
        var result = iteration.Update("Sprint 42 ", iteration.Type, iteration.DateRange, iteration.TeamId, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        iteration.Name.Should().Be("Sprint 42");
        var raised = iteration.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<IterationDetailsUpdatedEvent>().Subject;
        raised.Id.Should().Be(iteration.Id);
        raised.Key.Should().Be(iteration.Key);
        raised.Name.Should().Be("Sprint 42");
        raised.Type.Should().Be(iteration.Type);
        raised.Previous.Should().Be(previous);
    }

    [Fact]
    public void Update_WhenTheDatesMove_RaisesTheDateRangeEventWithBothEnds()
    {
        // Arrange
        var iteration = _faker.Generate();
        var previous = iteration.DateRange;
        var moved = new IterationDateRange(previous.Start, previous.EffectiveEnd.PlusDays(7));

        // Act
        iteration.Update(iteration.Name, iteration.Type, moved, iteration.TeamId, EventActor.System, _dateTimeProvider.Now);

        // Assert
        var raised = iteration.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<IterationDateRangeChangedEventV2>().Subject;
        raised.PreviousDateRange.Should().Be(previous);
        raised.DateRange.Should().Be(moved);
    }

    [Fact]
    public void Update_WhenTheTeamChanges_RaisesTheTeamEventWithBothEnds()
    {
        // Arrange
        var iteration = _faker.Generate();
        var previousTeamId = iteration.TeamId;
        var teamId = Guid.NewGuid();

        // Act
        iteration.Update(iteration.Name, iteration.Type, iteration.DateRange, teamId, EventActor.System, _dateTimeProvider.Now);

        // Assert
        var raised = iteration.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<IterationTeamChangedEvent>().Subject;
        raised.PreviousTeamId.Should().Be(previousTeamId);
        raised.TeamId.Should().Be(teamId);
    }

    [Fact]
    public void Update_WhenEverythingChanges_RaisesOneEventPerPart()
    {
        // Arrange
        var iteration = _faker.Generate();
        var moved = new IterationDateRange(iteration.DateRange.Start, iteration.DateRange.EffectiveEnd.PlusDays(7));
        var type = iteration.Type == IterationType.Sprint ? IterationType.Iteration : IterationType.Sprint;

        // Act
        iteration.Update("Renamed", type, moved, Guid.NewGuid(), EventActor.System, _dateTimeProvider.Now);

        // Assert
        iteration.DomainEvents.Select(e => e.GetType()).Should().Equal(
            typeof(IterationDetailsUpdatedEvent),
            typeof(IterationDateRangeChangedEventV2),
            typeof(IterationTeamChangedEvent));
    }

    [Fact]
    public void Update_WhenNothingChanged_RaisesNoEvent()
    {
        // Arrange — the values a sync sends back, before the setter trims the name
        var iteration = _faker.Generate();

        // Act
        var result = iteration.Update($"{iteration.Name} ", iteration.Type, iteration.DateRange, iteration.TeamId, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        iteration.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Delete_RaisesDeletedEvent()
    {
        // Arrange
        var iteration = _faker.Generate();

        // Act
        iteration.Delete(EventActor.Sync(null), _dateTimeProvider.Now);

        // Assert
        iteration.DomainEvents.Should().ContainSingle()
            .Which.Should().BeOfType<IterationDeletedEvent>()
            .Which.Id.Should().Be(iteration.Id);
    }

    [Fact]
    public void Update_BeforeTheFirstSave_WaitsForTheKey()
    {
        // Arrange
        var range = new IterationDateRange(_dateTimeProvider.Now.InUtc().Date, _dateTimeProvider.Now.InUtc().Date.PlusDays(13));
        var iteration = Iteration.Create("Sprint 1", IterationType.Sprint, range, null,
            OwnershipInfo.CreateWaydOwned(), [], EventActor.System, _dateTimeProvider.Now);

        // Act
        iteration.Update("Sprint 1a", IterationType.Sprint, range, null, EventActor.System, _dateTimeProvider.Now);

        // Assert
        iteration.DomainEvents.Should().BeEmpty();
        iteration.ExecutePostPersistenceActions();
        iteration.DomainEvents.OfType<IterationCreatedEventV3>().Should().ContainSingle().Which.Name.Should().Be("Sprint 1");
        iteration.DomainEvents.OfType<IterationDetailsUpdatedEvent>().Should().ContainSingle().Which.Name.Should().Be("Sprint 1a");
    }

    private static readonly DateTimeZone Chicago = DateTimeZoneProviders.Tzdb["America/Chicago"];
    private static readonly LocalDate Sprint1Start = new(2026, 9, 14);
    private static readonly LocalDate Sprint2Start = new(2026, 9, 28);

    private static Instant InChicago(LocalDate date, int hour) =>
        date.At(new LocalTime(hour, 0)).InZoneLeniently(Chicago).ToInstant();

    private static (Iteration Sprint1, Iteration Sprint2, TeamSprintTimeline Timeline) TwoSprints(Instant? sprint1Started = null, Instant? sprint1Completed = null)
    {
        var teamId = Guid.NewGuid();
        var sprint1 = new IterationFaker().AsSprint().WithKey(1).WithTeamId(teamId)
            .WithDateRange(new IterationDateRange(Sprint1Start, Sprint1Start.PlusDays(13)))
            .WithStarted(sprint1Started).WithCompleted(sprint1Completed).Generate();
        var sprint2 = new IterationFaker().AsSprint().WithKey(2).WithTeamId(teamId)
            .WithDateRange(new IterationDateRange(Sprint2Start, Sprint2Start.PlusDays(13))).Generate();
        var schedules = new TeamSprintSchedules([new SprintSchedulePeriod(new LocalDate(2026, 1, 1), null, new SprintSchedule(Chicago, 1, SizingMethod.Count))], new SprintSchedule(DateTimeZone.Utc, 1, SizingMethod.Count));

        return (sprint1, sprint2, new TeamSprintTimeline(teamId, [sprint1, sprint2], schedules));
    }

    [Fact]
    public void Start_OnTheFridayBeforeAHoliday_AtTheMomentTheOpenSprintCompleted_Succeeds()
    {
        // Arrange — Monday is a holiday, so the team plans on Friday afternoon
        var (sprint1, sprint2, timeline) = TwoSprints(sprint1Started: InChicago(Sprint1Start, 10));
        var friday = InChicago(Sprint2Start.PlusDays(-3), 15);
        sprint1.Complete(timeline, friday, EventActor.System, friday).IsSuccess.Should().BeTrue();

        // Act
        var result = sprint2.Start(timeline, friday, EventActor.System, friday);

        // Assert
        result.IsSuccess.Should().BeTrue();
        sprint2.Started.Should().Be(friday);
        sprint1.Completed.Should().Be(friday);
        sprint1.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<SprintCompletedEvent>()
            .Which.Completed.Should().Be(friday);
        sprint2.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<SprintStartedEvent>()
            .Which.Started.Should().Be(friday);
    }

    [Fact]
    public void Start_WhileAnotherSprintIsOpen_FailsAndChangesNothing()
    {
        // Arrange
        var (sprint1, sprint2, timeline) = TwoSprints(sprint1Started: InChicago(Sprint1Start, 10));

        // Act
        var result = sprint2.Start(timeline, InChicago(Sprint2Start, 9), EventActor.System, InChicago(Sprint2Start, 9));

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain(sprint1.Name);
        sprint1.Completed.Should().BeNull();
        sprint2.Started.Should().BeNull();
        sprint1.DomainEvents.Should().BeEmpty();
        sprint2.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Start_WhenTheRulesRefuse_RaisesNothing()
    {
        // Arrange — sprint 1 has not reached its default start
        var (_, sprint2, timeline) = TwoSprints();

        // Act
        var result = sprint2.Start(timeline, InChicago(Sprint1Start, 9), EventActor.System, InChicago(Sprint1Start, 9));

        // Assert
        result.IsFailure.Should().BeTrue();
        sprint2.Started.Should().BeNull();
        sprint2.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Complete_RecordsTheInstantAndRaisesTheCompletedEvent()
    {
        // Arrange
        var (sprint1, _, timeline) = TwoSprints(sprint1Started: InChicago(Sprint1Start, 10));
        var now = InChicago(Sprint2Start, 9);

        // Act
        var result = sprint1.Complete(timeline, now, EventActor.System, now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        sprint1.Completed.Should().Be(now);
        sprint1.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<SprintCompletedEvent>()
            .Which.Completed.Should().Be(now);
    }

    [Fact]
    public void Reopen_ClearsTheCompletionAndCarriesIt()
    {
        // Arrange
        var completed = InChicago(Sprint2Start, 9);
        var (sprint1, _, timeline) = TwoSprints(sprint1Started: InChicago(Sprint1Start, 10), sprint1Completed: completed);

        // Act
        var result = sprint1.Reopen(timeline, EventActor.System, InChicago(Sprint2Start, 10));

        // Assert
        result.IsSuccess.Should().BeTrue();
        sprint1.Completed.Should().BeNull();
        sprint1.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<SprintReopenedEvent>()
            .Which.PreviousCompleted.Should().Be(completed);
    }

    [Fact]
    public void CorrectActualDates_RecordsTheDatesAndCarriesBothEnds()
    {
        // Arrange — a past sprint the team never started or completed
        var (sprint1, _, timeline) = TwoSprints();
        var started = InChicago(Sprint1Start, 10);
        var completed = InChicago(Sprint2Start.PlusDays(-3), 15);
        var now = InChicago(Sprint2Start.PlusDays(5), 9);

        var correction = timeline.ValidateCorrection(new Dictionary<Iteration, SprintActualDates> { [sprint1] = new(started, completed) }, now).Value;

        // Act
        sprint1.CorrectActualDates(correction, EventActor.System, now);

        // Assert
        sprint1.Started.Should().Be(started);
        sprint1.Completed.Should().Be(completed);
        var correctedEvent = sprint1.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<SprintActualDatesCorrectedEvent>().Subject;
        correctedEvent.Previous.Should().Be(new SprintActualDates(null, null));
        correctedEvent.Current.Should().Be(new SprintActualDates(started, completed));
    }

    [Fact]
    public void CorrectActualDates_WhenUnchanged_RaisesNothing()
    {
        // Arrange
        var started = InChicago(Sprint1Start, 10);
        var (sprint1, _, timeline) = TwoSprints(sprint1Started: started);
        var now = InChicago(Sprint1Start, 12);
        var correction = timeline.ValidateCorrection(new Dictionary<Iteration, SprintActualDates> { [sprint1] = new(started, null) }, now).Value;

        // Act
        sprint1.CorrectActualDates(correction, EventActor.System, now);

        // Assert
        sprint1.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void CorrectActualDates_ForASprintTheCorrectionLeavesOut_Throws()
    {
        // Arrange
        var (sprint1, sprint2, timeline) = TwoSprints();
        var now = InChicago(Sprint2Start, 9);
        var correction = timeline.ValidateCorrection(new Dictionary<Iteration, SprintActualDates> { [sprint1] = new(InChicago(Sprint1Start, 10), null) }, now).Value;

        // Act
        var act = () => sprint2.CorrectActualDates(correction, EventActor.System, now);

        // Assert
        act.Should().Throw<ArgumentException>();
        sprint2.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void CompleteOnTeamMove_CompletesAnOpenSprintAndKeepsItsStart()
    {
        // Arrange
        var started = InChicago(Sprint1Start, 10);
        var (sprint1, _, _) = TwoSprints(sprint1Started: started);
        var now = InChicago(Sprint1Start.PlusDays(2), 9);

        // Act
        var result = sprint1.CompleteOnTeamMove(EventActor.System, now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        sprint1.Started.Should().Be(started);
        sprint1.Completed.Should().Be(now);
        sprint1.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<SprintCompletedEvent>();
    }

    [Fact]
    public void CompleteOnTeamMove_WhenTheSprintIsNotOpen_FailsAndRaisesNothing()
    {
        // Arrange
        var (sprint1, _, _) = TwoSprints();

        // Act
        var result = sprint1.CompleteOnTeamMove(EventActor.System, InChicago(Sprint1Start, 9));

        // Assert
        result.IsFailure.Should().BeTrue();
        sprint1.DomainEvents.Should().BeEmpty();
    }

    private static readonly LocalDate DaysOffSprintStart = new(2026, 10, 5);

    private Iteration TwoWeekSprint() =>
        new IterationFaker().AsSprint().WithKey(9)
            .WithDateRange(new IterationDateRange(DaysOffSprintStart, DaysOffSprintStart.PlusDays(13)))
            .Generate();

    [Fact]
    public void SetTeamDaysOff_RecordsThemInDateOrderAndRaisesTheChange()
    {
        // Arrange
        var sprint = TwoWeekSprint();
        var friday = DaysOffSprintStart.PlusDays(4);
        var monday = DaysOffSprintStart.PlusDays(7);

        // Act
        var result = sprint.SetTeamDaysOff([new(monday), new(friday), new(monday)], EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        sprint.TeamDaysOff.Should().Equal(new TeamDayOff(friday), new TeamDayOff(monday));
        var raised = sprint.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<SprintTeamDaysOffChangedEvent>().Subject;
        raised.Added.Should().Equal(friday, monday);
        raised.Removed.Should().BeEmpty();
        raised.TeamDaysOff.Should().Equal(friday, monday);
        raised.PartDaysOff.Should().BeEmpty();
        raised.EventVersion.Should().Be("1.1");
    }

    [Fact]
    public void SetTeamDaysOff_WithAPartDay_RecordsItsPercentAndCarriesItAsAPartDay()
    {
        // Arrange
        var sprint = TwoWeekSprint();
        var friday = DaysOffSprintStart.PlusDays(4);
        var monday = DaysOffSprintStart.PlusDays(7);

        // Act
        var result = sprint.SetTeamDaysOff([new(monday), new(friday, 50)], EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        sprint.TeamDaysOff.Should().Equal(new TeamDayOff(friday, 50), new TeamDayOff(monday));
        var raised = sprint.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<SprintTeamDaysOffChangedEvent>().Subject;
        raised.TeamDaysOff.Should().Equal(friday, monday);
        raised.PartDaysOff.Should().Equal(new TeamDayOff(friday, 50));
        raised.PreviousPartDaysOff.Should().BeEmpty();
    }

    [Fact]
    public void SetTeamDaysOff_WhenOnlyAPercentChanges_RaisesTheChangeWithBothEnds()
    {
        // Arrange
        var sprint = TwoWeekSprint();
        var friday = DaysOffSprintStart.PlusDays(4);
        sprint.SetTeamDaysOff([new(friday, 50)], EventActor.System, _dateTimeProvider.Now);
        sprint.ClearDomainEvents();

        // Act
        var result = sprint.SetTeamDaysOff([new(friday, 25)], EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        sprint.TeamDaysOff.Should().Equal(new TeamDayOff(friday, 25));
        var raised = sprint.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<SprintTeamDaysOffChangedEvent>().Subject;
        raised.Added.Should().BeEmpty();
        raised.Removed.Should().BeEmpty();
        raised.PartDaysOff.Should().Equal(new TeamDayOff(friday, 25));
        raised.PreviousPartDaysOff.Should().Equal(new TeamDayOff(friday, 50));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public void SetTeamDaysOff_WithAPercentOutsideOneTo100_FailsAndChangesNothing(int percentOff)
    {
        // Arrange
        var sprint = TwoWeekSprint();

        // Act
        var result = sprint.SetTeamDaysOff([new(DaysOffSprintStart, percentOff)], EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        sprint.TeamDaysOff.Should().BeEmpty();
        sprint.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void SetTeamDaysOff_WithOneDayListedTwiceAtDifferentPercents_FailsAndChangesNothing()
    {
        // Arrange
        var sprint = TwoWeekSprint();

        // Act
        var result = sprint.SetTeamDaysOff([new(DaysOffSprintStart), new(DaysOffSprintStart, 50)], EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        sprint.TeamDaysOff.Should().BeEmpty();
        sprint.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void SetTeamDaysOff_WhenReplacing_CarriesWhatWasAddedAndRemoved()
    {
        // Arrange
        var sprint = TwoWeekSprint();
        var friday = DaysOffSprintStart.PlusDays(4);
        var monday = DaysOffSprintStart.PlusDays(7);
        sprint.SetTeamDaysOff([new(friday, 50)], EventActor.System, _dateTimeProvider.Now);
        sprint.ClearDomainEvents();

        // Act
        var result = sprint.SetTeamDaysOff([new(monday)], EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var raised = sprint.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<SprintTeamDaysOffChangedEvent>().Subject;
        raised.Added.Should().Equal(monday);
        raised.Removed.Should().Equal(friday);
        raised.TeamDaysOff.Should().Equal(monday);
        raised.PartDaysOff.Should().BeEmpty();
        raised.PreviousPartDaysOff.Should().Equal(new TeamDayOff(friday, 50));
    }

    [Fact]
    public void SetTeamDaysOff_WhenUnchanged_RaisesNothing()
    {
        // Arrange
        var sprint = TwoWeekSprint();
        var friday = DaysOffSprintStart.PlusDays(4);
        sprint.SetTeamDaysOff([new(friday, 50)], EventActor.System, _dateTimeProvider.Now);
        sprint.ClearDomainEvents();

        // Act
        var result = sprint.SetTeamDaysOff([new(friday, 50)], EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        sprint.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void TeamDaysOff_AfterTheSprintIsRedated_ListsOnlyTheDaysStillInIt()
    {
        // Arrange
        var sprint = TwoWeekSprint();
        var firstMonday = DaysOffSprintStart;
        var lastFriday = DaysOffSprintStart.PlusDays(11);
        sprint.SetTeamDaysOff([new(firstMonday), new(lastFriday)], EventActor.System, _dateTimeProvider.Now);

        // Act — the source moves the sprint a week later
        sprint.Update(sprint.Name, sprint.Type, new IterationDateRange(DaysOffSprintStart.PlusDays(7), DaysOffSprintStart.PlusDays(20)), sprint.TeamId, EventActor.System, _dateTimeProvider.Now);

        // Assert
        sprint.TeamDaysOff.Should().Equal(new TeamDayOff(lastFriday));
    }

    [Fact]
    public void SetTeamDaysOff_OutsideThePlannedDates_FailsAndChangesNothing()
    {
        // Arrange
        var sprint = TwoWeekSprint();

        // Act
        var result = sprint.SetTeamDaysOff([new(DaysOffSprintStart.PlusDays(14))], EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        sprint.TeamDaysOff.Should().BeEmpty();
        sprint.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void SetTeamDaysOff_OnAnIterationThatIsNotASprint_Fails()
    {
        // Arrange
        var iteration = new IterationFaker().AsIteration()
            .WithDateRange(new IterationDateRange(DaysOffSprintStart, DaysOffSprintStart.PlusDays(13)))
            .Generate();

        // Act
        var result = iteration.SetTeamDaysOff([new(DaysOffSprintStart)], EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        iteration.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void SetSprintType_WhenFollowingTheMapping_RecordsItAndRaisesTheChange()
    {
        // Arrange
        var sprint = TwoWeekSprint();

        // Act
        var result = sprint.SetSprintType(SprintType.NonStandard, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        sprint.SprintTypeOverride.Should().Be(SprintType.NonStandard);
        var raised = sprint.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<SprintTypeSetEvent>().Subject;
        raised.Id.Should().Be(sprint.Id);
        raised.Key.Should().Be(sprint.Key);
        raised.FromSprintType.Should().BeNull();
        raised.ToSprintType.Should().Be(SprintType.NonStandard);
    }

    [Fact]
    public void SetSprintType_WhenChangingTheTeamsType_CarriesBothEnds()
    {
        // Arrange
        var sprint = new IterationFaker().AsSprint().WithSprintTypeOverride(SprintType.NonStandard).Generate();

        // Act
        var result = sprint.SetSprintType(SprintType.Standard, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var raised = sprint.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<SprintTypeSetEvent>().Subject;
        raised.FromSprintType.Should().Be(SprintType.NonStandard);
        raised.ToSprintType.Should().Be(SprintType.Standard);
    }

    [Fact]
    public void SetSprintType_WhenUnchanged_RaisesNothing()
    {
        // Arrange
        var sprint = new IterationFaker().AsSprint().WithSprintTypeOverride(SprintType.NonStandard).Generate();

        // Act
        var result = sprint.SetSprintType(SprintType.NonStandard, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        sprint.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void SetSprintType_OnAnIterationThatIsNotASprint_FailsAndChangesNothing()
    {
        // Arrange
        var iteration = new IterationFaker().AsIteration().Generate();

        // Act
        var result = iteration.SetSprintType(SprintType.NonStandard, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        iteration.SprintTypeOverride.Should().BeNull();
        iteration.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void ClearSprintType_RemovesTheTeamsTypeAndRaisesWhatItWas()
    {
        // Arrange
        var sprint = new IterationFaker().AsSprint().WithSprintTypeOverride(SprintType.NonStandard).Generate();

        // Act
        var result = sprint.ClearSprintType(EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        sprint.SprintTypeOverride.Should().BeNull();
        var raised = sprint.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<SprintTypeClearedEvent>().Subject;
        raised.Id.Should().Be(sprint.Id);
        raised.PreviousSprintType.Should().Be(SprintType.NonStandard);
    }

    [Fact]
    public void ClearSprintType_WhenTheTeamHasNotSetOne_RaisesNothing()
    {
        // Arrange
        var sprint = TwoWeekSprint();

        // Act
        var result = sprint.ClearSprintType(EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        sprint.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void ResolveSprintType_WhenTheTeamSetOne_OverridesTheMapping()
    {
        // Arrange
        var sprint = new IterationFaker().AsSprint().WithSprintTypeOverride(SprintType.Standard).Generate();

        // Act
        var resolved = sprint.ResolveSprintType(IterationCategory.InnovationAndPlanning);

        // Assert
        resolved.Should().Be(new ResolvedSprintType(SprintType.Standard, SprintTypeSource.Team));
    }

    [Theory]
    [InlineData(IterationCategory.Development, SprintType.Standard)]
    [InlineData(IterationCategory.InnovationAndPlanning, SprintType.NonStandard)]
    public void ResolveSprintType_WhenMapped_FollowsTheIterationCategory(IterationCategory category, SprintType expected)
    {
        // Arrange
        var sprint = TwoWeekSprint();

        // Act
        var resolved = sprint.ResolveSprintType(category);

        // Assert
        resolved.Should().Be(new ResolvedSprintType(expected, SprintTypeSource.PlanningInterval));
    }

    [Fact]
    public void ResolveSprintType_WhenNeitherSetNorMapped_IsStandard()
    {
        // Arrange
        var sprint = TwoWeekSprint();

        // Act
        var resolved = sprint.ResolveSprintType(null);

        // Assert
        resolved.Should().Be(new ResolvedSprintType(SprintType.Standard, SprintTypeSource.Default));
    }

    private static readonly ExternalReference SprintReference = new(Connector.AzureDevOps, "org-1", "b2e7d4a1-3c58-4f90-8e16-7a0d9c5b2f34");

    private static Iteration CreateManagedSprint() =>
        new IterationFaker()
            .WithKey(42)
            .WithOwnershipInfo(OwnershipInfo.CreateExternalOwned(SprintReference.Connector, SprintReference.SystemId, SprintReference.ExternalId))
            .Generate();

    [Fact]
    public void Release_WhenManaged_HandsItToWayd_KeepsTheReference_AndRaisesReleased()
    {
        // Arrange
        var iteration = CreateManagedSprint();

        // Act
        var result = iteration.Release(EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        iteration.OwnershipInfo.Ownership.Should().Be(Ownership.Owned);
        iteration.OwnershipInfo.GetExternalReference().Should().Be(SprintReference);

        var released = iteration.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<IterationReleasedEvent>().Subject;
        released.Id.Should().Be(iteration.Id);
        released.Key.Should().Be(42);
        released.Connector.Should().Be(SprintReference.Connector);
        released.SystemId.Should().Be(SprintReference.SystemId);
        released.ExternalId.Should().Be(SprintReference.ExternalId);
    }

    [Fact]
    public void Release_WhenOwned_ReturnsFailure()
    {
        // Arrange
        var iteration = new IterationFaker().WithKey(42).Generate();

        // Act
        var result = iteration.Release(EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        iteration.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Adopt_AfterRelease_ReturnsItToManaged_WithTheSameIdAndKey_AndRaisesAdoptedWithBothEnds()
    {
        // Arrange
        var iteration = CreateManagedSprint();
        var id = iteration.Id;
        iteration.Release(EventActor.System, _dateTimeProvider.Now);
        iteration.ClearDomainEvents();

        // Act
        var result = iteration.Adopt(SprintReference, EventActor.Sync(null), _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        iteration.Id.Should().Be(id);
        iteration.Key.Should().Be(42);
        iteration.OwnershipInfo.Ownership.Should().Be(Ownership.Managed);
        iteration.OwnershipInfo.GetExternalReference().Should().Be(SprintReference);

        var adopted = iteration.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<IterationAdoptedEvent>().Subject;
        adopted.PreviousConnector.Should().Be(SprintReference.Connector);
        adopted.PreviousExternalId.Should().Be(SprintReference.ExternalId);
        adopted.Connector.Should().Be(SprintReference.Connector);
        adopted.SystemId.Should().Be(SprintReference.SystemId);
        adopted.ExternalId.Should().Be(SprintReference.ExternalId);
    }

    [Fact]
    public void Adopt_AsADifferentIteration_ReturnsFailure()
    {
        // Arrange
        var iteration = CreateManagedSprint();
        iteration.Release(EventActor.System, _dateTimeProvider.Now);
        iteration.ClearDomainEvents();

        // Act
        var result = iteration.Adopt(SprintReference with { ExternalId = "e9a4c1f7-25d0-4b83-a6e2-1f7c8d3b5a06" }, EventActor.Sync(null), _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        iteration.OwnershipInfo.Ownership.Should().Be(Ownership.Owned);
        iteration.DomainEvents.Should().BeEmpty();
    }
}
