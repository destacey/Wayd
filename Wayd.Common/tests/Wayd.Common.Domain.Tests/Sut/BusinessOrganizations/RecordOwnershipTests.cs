using Wayd.Common.Domain.BusinessOrganizations;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.BusinessOrganizations;
using Wayd.Common.Domain.Tests.Data;

namespace Wayd.Common.Domain.Tests.Sut.BusinessOrganizations;

public sealed class RecordOwnershipTests
{
    private static readonly OwnershipSubjectTypeDescriptor _crew = new("test.crew", "Crew", "CrewRecord");
    private static readonly EventActor _actor = EventActor.User("user-1", null);
    private static readonly LocalDate _april = new(2026, 4, 1);
    private static readonly LocalDate _july = new(2026, 7, 1);
    private static readonly LocalDate _october = new(2026, 10, 1);

    private readonly BusinessTree _data = new();
    private readonly BusinessOrganization _emea;
    private readonly BusinessOrganization _apac;

    public RecordOwnershipTests() => (_emea, _apac) = (_data.Add("EMEA"), _data.Add("APAC"));

    private static (Guid OrganizationId, LocalDate Start, LocalDate? End)[] Periods(RecordOwnership ownership) =>
        [.. ownership.Periods.Select(p => (p.OrganizationId, p.DateRange.Start, p.DateRange.End))];

    private CSharpFunctionalExtensions.Result<RecordOwnership> Create(BusinessOrganization owner, LocalDate from, Guid? subjectId = null) =>
        RecordOwnership.Create(_data.Tree, _crew, subjectId ?? Guid.NewGuid(), owner.Id, from, lastDay: null, _actor, BusinessTree.Now);

    /// <summary>An ownership with an owner from each day, and no events waiting.</summary>
    private RecordOwnership Owned(params (BusinessOrganization Owner, LocalDate From)[] owners)
    {
        var ownership = Create(owners[0].Owner, owners[0].From).Value;
        foreach (var (owner, from) in owners.Skip(1))
            ownership.ChangeOwner(_data.Tree, owner.Id, from, lastDay: null, _actor, BusinessTree.Now).IsSuccess.Should().BeTrue();

        ownership.ClearDomainEvents();
        return ownership;
    }

    [Fact]
    public void Create_TakesTheRecordFromTheRoot_AndIsListedOnTheRecord()
    {
        // Arrange
        var subjectId = Guid.NewGuid();

        // Act
        var ownership = Create(_emea, _july, subjectId).Value;

        // Assert
        Periods(ownership).Should().Equal((_emea.Id, _july, null));
        _data.Tree.FindOwnership(_crew, subjectId).Should().BeSameAs(ownership);
        var raised = ownership.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<RecordOwnerChangedEvent>().Which;
        (raised.FromOrganizationId, raised.ToOrganizationId, raised.EffectiveOn).Should().Be((_data.Root.Id, _emea.Id, _july));
        raised.PreviousPeriods.Should().BeEmpty();
        raised.Periods.Should().ContainSingle().Which.OrganizationId.Should().Be(_emea.Id);
        raised.RelatedAggregates.Should().Equal(new AggregateReference("CrewRecord", subjectId));
    }

    [Fact]
    public void Create_IsRefused_AndLeavesTheTreeAlone_WhenTheOrganizationIsNotThereThroughout()
    {
        // Arrange
        var ending = _data.Add("ENDING", end: _october);

        // Act
        var pastItsEnd = Create(ending, _july);
        var beforeItsStart = Create(_emea, BusinessTree.Start.PlusDays(-1));

        // Assert
        pastItsEnd.Error.Should().Contain("ENDING is not in the tree for the whole time from 2026-07-01 on");
        beforeItsStart.Error.Should().Contain("EMEA is not in the tree");
        _data.Tree.IsOwnerOfAny(ending.Id).Should().BeFalse();
    }

    [Fact]
    public void ChangeOwner_ClosesOnePeriodAndOpensTheNext()
    {
        // Arrange
        var ownership = Owned((_emea, _april));

        // Act
        var result = ownership.ChangeOwner(_data.Tree, _apac.Id, _july, lastDay: null, _actor, BusinessTree.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        Periods(ownership).Should().Equal((_emea.Id, _april, _july.PlusDays(-1)), (_apac.Id, _july, null));
        var raised = ownership.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<RecordOwnerChangedEvent>().Which;
        (raised.FromOrganizationId, raised.ToOrganizationId, raised.EffectiveOn).Should().Be((_emea.Id, _apac.Id, _july));
        raised.PreviousPeriods.Should().ContainSingle().Which.DateRange.End.Should().BeNull();
        raised.Periods[0].DateRange.End.Should().Be(_july.PlusDays(-1));
    }

    [Fact]
    public void ChangeOwner_BeforeAPlannedChange_OrTheFirstPeriod_RunsOnlyUntilIt()
    {
        // Arrange
        var ownership = Owned((_emea, _april), (_apac, _october));
        var sales = _data.Add("SALES");

        // Act
        ownership.ChangeOwner(_data.Tree, sales.Id, _july, lastDay: null, _actor, BusinessTree.Now).IsSuccess.Should().BeTrue();
        ownership.ChangeOwner(_data.Tree, sales.Id, BusinessTree.Start, lastDay: null, _actor, BusinessTree.Now).IsSuccess.Should().BeTrue();

        // Assert
        Periods(ownership).Should().Equal(
            (sales.Id, BusinessTree.Start, _april.PlusDays(-1)),
            (_emea.Id, _april, _july.PlusDays(-1)),
            (sales.Id, _july, _october.PlusDays(-1)),
            (_apac.Id, _october, null));
        ownership.DomainEvents.OfType<RecordOwnerChangedEvent>().Select(e => e.FromOrganizationId).Should().Equal(_emea.Id, _data.Root.Id);
    }

    [Fact]
    public void ChangeOwner_IsRefused_WhenItWouldChangeNothing_OrIsACorrection()
    {
        // Arrange
        var ownership = Owned((_emea, _april), (_apac, _october));

        // Act
        string[] errors =
        [
            ownership.ChangeOwner(_data.Tree, _emea.Id, _july, lastDay: null, _actor, BusinessTree.Now).Error,
            ownership.ChangeOwner(_data.Tree, _data.Root.Id, BusinessTree.Start, lastDay: null, _actor, BusinessTree.Now).Error,
            ownership.ChangeOwner(_data.Tree, _apac.Id, _april, lastDay: null, _actor, BusinessTree.Now).Error,
            ownership.ChangeOwner(_data.Tree, _apac.Id, _july, lastDay: null, _actor, BusinessTree.Now).Error,
        ];

        // Assert
        errors[0].Should().Contain("already the owner on 2026-07-01");
        errors[1].Should().Contain("already the owner on 2026-01-01");
        errors[2].Should().Contain("already starts on 2026-04-01. Correct it");
        errors[3].Should().Contain("already becomes the owner on 2026-10-01");
        Periods(ownership).Should().Equal((_emea.Id, _april, _october.PlusDays(-1)), (_apac.Id, _october, null));
        ownership.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void ChangeOwner_WithALastDay_ReturnsTheRecordToTheOwnerItReplaced()
    {
        // Arrange — an organization that has ended can only have owned it until then
        var closed = _data.Add("CLOSED", end: _october.PlusDays(-1));
        var owned = Owned((_emea, _april));

        // Act
        var result = owned.ChangeOwner(_data.Tree, closed.Id, _july, _october.PlusDays(-1), _actor, BusinessTree.Now);
        var neverSet = RecordOwnership.Create(_data.Tree, _crew, Guid.NewGuid(), closed.Id, _july, _october.PlusDays(-1), _actor, BusinessTree.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        Periods(owned).Should().Equal(
            (_emea.Id, _april, _july.PlusDays(-1)), (closed.Id, _july, _october.PlusDays(-1)), (_emea.Id, _october, null));
        Periods(neverSet.Value).Should().Equal((closed.Id, _july, _october.PlusDays(-1)), (_data.Root.Id, _october, null));
        var raised = owned.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<RecordOwnerChangedEvent>().Which;
        (raised.FromOrganizationId, raised.ToOrganizationId, raised.EffectiveOn).Should().Be((_emea.Id, closed.Id, _july));
        raised.Periods.Should().HaveCount(3);
    }

    [Fact]
    public void ChangeOwner_WithALastDay_MeetsThePlannedChange_OrLeavesAGapTheOldOwnerFills()
    {
        // Arrange
        var sales = _data.Add("SALES");
        var meeting = Owned((_emea, _april), (_apac, _october));
        var leaving = Owned((_emea, _april), (_apac, _october));

        // Act
        var tooLong = meeting.ChangeOwner(_data.Tree, sales.Id, _july, _october, _actor, BusinessTree.Now);
        var backwards = meeting.ChangeOwner(_data.Tree, sales.Id, _july, _july.PlusDays(-1), _actor, BusinessTree.Now);
        var sameAsNext = meeting.ChangeOwner(_data.Tree, _apac.Id, _july, _october.PlusDays(-1), _actor, BusinessTree.Now);
        var meets = meeting.ChangeOwner(_data.Tree, sales.Id, _july, _october.PlusDays(-1), _actor, BusinessTree.Now);
        var oneDay = leaving.ChangeOwner(_data.Tree, _apac.Id, _july, _july, _actor, BusinessTree.Now);

        // Assert
        tooLong.Error.Should().Contain("changes on 2026-10-01");
        backwards.Error.Should().Contain("cannot be before the first");
        sameAsNext.Error.Should().Contain("already becomes the owner on 2026-10-01");
        (meets.IsSuccess, oneDay.IsSuccess).Should().Be((true, true));
        Periods(meeting).Should().Equal((_emea.Id, _april, _july.PlusDays(-1)), (sales.Id, _july, _october.PlusDays(-1)), (_apac.Id, _october, null));
        Periods(leaving).Should().Equal(
            (_emea.Id, _april, _july.PlusDays(-1)), (_apac.Id, _july, _july), (_emea.Id, _july.PlusDays(1), _october.PlusDays(-1)), (_apac.Id, _october, null));
    }

    [Fact]
    public void CorrectPeriod_JoiningThePeriodBefore_RecordsNoStartOfItsOwn()
    {
        // Arrange
        var ownership = Owned((_emea, _april), (_apac, _july));
        var period = ownership.Periods[1].Id;

        // Act
        var result = ownership.CorrectPeriod(_data.Tree, period, _emea.Id, _october, _actor, BusinessTree.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        Periods(ownership).Should().Equal((_emea.Id, _april, null));
        var raised = ownership.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<RecordOwnerPeriodCorrectedEvent>().Which;
        (raised.PeriodId, raised.FromOrganizationId, raised.ToOrganizationId, raised.FromStart, raised.ToStart)
            .Should().Be((period, _apac.Id, _emea.Id, _july, _july));
        (raised.PreviousPeriods.Count, raised.Periods.Count).Should().Be((2, 1));
    }

    [Fact]
    public void Remove_RecordsEveryOwnerItHad_OnTheRecord()
    {
        // Arrange
        var ownership = Owned((_emea, _april), (_apac, _july));

        // Act
        ownership.Remove(_actor, BusinessTree.Now);

        // Assert
        var raised = ownership.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<RecordOwnershipRemovedEvent>().Which;
        raised.PreviousPeriods.Select(p => p.OrganizationId).Should().Equal(_emea.Id, _apac.Id);
        raised.RelatedAggregates.Should().Equal(new AggregateReference("CrewRecord", ownership.SubjectId));
    }

    [Fact]
    public void CorrectPeriod_RewritesIt_AndThePeriodBeforeMeetsIt()
    {
        // Arrange
        var sales = _data.Add("SALES");
        var ownership = Owned((_emea, _april), (_apac, _october));
        var period = ownership.Periods[1].Id;

        // Act
        var result = ownership.CorrectPeriod(_data.Tree, period, sales.Id, _july, _actor, BusinessTree.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        Periods(ownership).Should().Equal((_emea.Id, _april, _july.PlusDays(-1)), (sales.Id, _july, null));
        var raised = ownership.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<RecordOwnerPeriodCorrectedEvent>().Which;
        (raised.PeriodId, raised.FromOrganizationId, raised.ToOrganizationId, raised.FromStart, raised.ToStart)
            .Should().Be((period, _apac.Id, sales.Id, _october, _july));
        raised.PreviousPeriods[1].OrganizationId.Should().Be(_apac.Id);
        raised.Periods[1].OrganizationId.Should().Be(sales.Id);
    }

    [Fact]
    public void CorrectPeriod_GivenItsNeighboursOwner_TakesTheChangeBack()
    {
        // Arrange
        var ownership = Owned((_emea, _april), (_apac, _july), (_emea, _october));

        // Act
        var result = ownership.CorrectPeriod(_data.Tree, ownership.Periods[1].Id, _emea.Id, _july, _actor, BusinessTree.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        Periods(ownership).Should().Equal((_emea.Id, _april, null));
    }

    [Fact]
    public void CorrectPeriod_IsRefused_WhenItWouldPassANeighbour_AndRaisesNothingWhenNothingChanged()
    {
        // Arrange
        var ownership = Owned((_emea, _april), (_apac, _july), (_emea, _october));
        var middle = ownership.Periods[1].Id;

        // Act
        var same = ownership.CorrectPeriod(_data.Tree, middle, _apac.Id, _july, _actor, BusinessTree.Now);
        var tooEarly = ownership.CorrectPeriod(_data.Tree, middle, _apac.Id, _april, _actor, BusinessTree.Now);
        var tooLate = ownership.CorrectPeriod(_data.Tree, middle, _apac.Id, _october, _actor, BusinessTree.Now);
        var unknown = ownership.CorrectPeriod(_data.Tree, Guid.NewGuid(), _apac.Id, _july, _actor, BusinessTree.Now);

        // Assert
        same.IsSuccess.Should().BeTrue();
        tooEarly.Error.Should().Contain("starts on 2026-04-01");
        tooLate.Error.Should().Contain("ends on 2026-09-30");
        unknown.Error.Should().Be(RecordOwnership.PeriodNotFound);
        Periods(ownership).Should().HaveCount(3);
        ownership.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void EndingAnOwner_IsRefused_UnlessASuccessorTakesOver()
    {
        // Arrange
        Owned((_emea, _april));
        Owned((_emea, _april), (_apac, _july));

        // Act
        var refused = _emea.End(_data.Tree, _july.PlusDays(-1), successorId: null, _actor, BusinessTree.Now);

        // Assert — the second record had already moved on by then
        refused.Error.Should().Contain("EMEA still owns 1 record after 2026-06-30");
        _emea.EndsOn.Should().BeNull();
        _emea.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void EndingAnOwner_WithASuccessor_HandsOverEveryDayAfter()
    {
        // Arrange — owned now, planned to return to it, only planned, and gone before the end
        var sales = _data.Add("SALES");
        var now = Owned((_emea, _april));
        var returning = Owned((_emea, _april), (sales, _july), (_emea, _october));
        var planned = Owned((sales, _april), (_emea, _october));
        var gone = Owned((_emea, _april), (_apac, _july));

        // Act
        var result = _emea.End(_data.Tree, _july.PlusDays(8), sales.Id, _actor, BusinessTree.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _emea.EndsOn.Should().Be(_july.PlusDays(8));
        Periods(now).Should().Equal((_emea.Id, _april, _july.PlusDays(8)), (sales.Id, _july.PlusDays(9), null));
        Periods(returning).Should().Equal((_emea.Id, _april, _july.PlusDays(-1)), (sales.Id, _july, null));
        Periods(planned).Should().Equal((sales.Id, _april, null));
        Periods(gone).Should().Equal((_emea.Id, _april, _july.PlusDays(-1)), (_apac.Id, _july, null));
        foreach (var (ownership, effectiveOn, before, after) in new[] { (now, _july.PlusDays(9), 1, 2), (returning, _october, 3, 2), (planned, _october, 2, 1) })
        {
            var raised = ownership.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<RecordOwnerChangedEvent>().Which;
            (raised.FromOrganizationId, raised.ToOrganizationId, raised.EffectiveOn).Should().Be((_emea.Id, sales.Id, effectiveOn));
            (raised.PreviousPeriods.Count, raised.Periods.Count).Should().Be((before, after));
        }
        gone.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void EndingAnOwner_ChangesNothing_WhenTheSuccessorCannotTakeEveryRecord()
    {
        // Arrange — the successor has gone by the time the second record would reach it
        var closing = _data.Add("CLOSING", end: _october);
        var first = Owned((_emea, _april), (_apac, _july));
        var second = Owned((_emea, _april));

        // Act
        var gone = _emea.End(_data.Tree, _april, closing.Id, _actor, BusinessTree.Now);
        var itself = _emea.End(_data.Tree, _april, _emea.Id, _actor, BusinessTree.Now);

        // Assert
        gone.Error.Should().Contain("CLOSING is not in the tree");
        itself.Error.Should().Contain("cannot take over from itself");
        _emea.EndsOn.Should().BeNull();
        Periods(first).Should().HaveCount(2);
        Periods(second).Should().ContainSingle();
        first.DomainEvents.Concat(second.DomainEvents).Should().BeEmpty();
    }

    [Fact]
    public void CorrectingAnEndToAnEarlierDay_HandsOverTheDaysBetween_AndReinstatingBringsNothingBack()
    {
        // Arrange
        var ownership = Owned((_emea, _april));
        _emea.End(_data.Tree, _october.PlusDays(-1), _apac.Id, _actor, BusinessTree.Now);

        // Act
        var refused = _emea.CorrectEnd(_data.Tree, _july.PlusDays(-1), successorId: null, _actor, BusinessTree.Now);
        var corrected = _emea.CorrectEnd(_data.Tree, _july.PlusDays(-1), _apac.Id, _actor, BusinessTree.Now);
        _emea.Reinstate(_data.Tree, _actor, BusinessTree.Now);

        // Assert
        refused.Error.Should().Contain("still owns 1 record");
        corrected.IsSuccess.Should().BeTrue();
        Periods(ownership).Should().Equal((_emea.Id, _april, _july.PlusDays(-1)), (_apac.Id, _july, null));
    }

    [Fact]
    public void Ending_IsRefused_WhenTheSuccessorDoesNotExist_EvenWithNothingToTakeOver()
    {
        // Act
        var ended = _emea.End(_data.Tree, _july, Guid.NewGuid(), _actor, BusinessTree.Now);
        _apac.End(_data.Tree, _july, successorId: null, _actor, BusinessTree.Now);
        var corrected = _apac.CorrectEnd(_data.Tree, _october, Guid.NewGuid(), _actor, BusinessTree.Now);

        // Assert
        ended.Error.Should().Contain("to take over was not found");
        corrected.Error.Should().Contain("to take over was not found");
        (_emea.EndsOn, _apac.EndsOn).Should().Be((null, _july));
    }

    [Fact]
    public void AnOwner_CannotBeDeleted_OrStartAfterItsFirstRecord()
    {
        // Arrange
        Owned((_emea, _april), (_apac, _july));

        // Act
        var deleted = _emea.Delete(_data.Tree, _actor, BusinessTree.Now);
        var startsLater = _emea.CorrectParentPeriod(_data.Tree, _emea.ParentPeriods[0].Id, _data.Root.Id, _april.PlusDays(1), _actor, BusinessTree.Now);
        var startsThatDay = _emea.CorrectParentPeriod(_data.Tree, _emea.ParentPeriods[0].Id, _data.Root.Id, _april, _actor, BusinessTree.Now);

        // Assert
        deleted.Error.Should().Contain("owned or will own records");
        startsLater.Error.Should().Contain("owns records before 2026-04-02");
        startsThatDay.IsSuccess.Should().BeTrue();
    }
}
