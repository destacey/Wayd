using Wayd.Common.Domain.BusinessOrganizations;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.BusinessOrganizations;
using Wayd.Common.Domain.Tests.Data;

namespace Wayd.Common.Domain.Tests.Sut.BusinessOrganizations;

public sealed class BusinessOrganizationTests
{
    private static readonly EventActor _actor = EventActor.User("user-1", null);
    private static readonly LocalDate _july = new(2026, 7, 1);
    private static readonly LocalDate _october = new(2026, 10, 1);

    private readonly BusinessTree _data = new();

    private static (Guid ParentId, LocalDate Start, LocalDate? End)[] Periods(BusinessOrganization organization) =>
        [.. organization.ParentPeriods.Select(p => (p.ParentId, p.DateRange.Start, p.DateRange.End))];

    private CSharpFunctionalExtensions.Result<BusinessOrganization> Create(
        string name = "Sales", string code = "SALES", string? description = null, Guid? parentId = null, LocalDate? endsOn = null) =>
        BusinessOrganization.Create(_data.Tree, name, new BusinessOrganizationCode(code), description, null, parentId ?? _data.Root.Id, BusinessTree.Start, endsOn, _actor, BusinessTree.Now);

    [Fact]
    public void CreateRoot_HasNoParent_AndIsActiveOnEveryDay()
    {
        // Act
        var root = BusinessOrganization.CreateRoot("Company", new BusinessOrganizationCode("company"), null, _actor, BusinessTree.Now).Value;

        // Assert
        root.IsRoot.Should().BeTrue();
        root.Code.Value.Should().Be("COMPANY");
        root.ParentPeriods.Should().BeEmpty();
        root.StartsOn.Should().BeNull();
        root.StateOn(LocalDate.MinIsoValue).Should().Be(BusinessOrganizationState.Active);
        root.StateOn(LocalDate.MaxIsoValue).Should().Be(BusinessOrganizationState.Active);
    }

    [Fact]
    public void Create_AddsItToTheTree_BeneathItsParent()
    {
        // Act
        var result = Create(" Sales ", " sales ", "  ");

        // Assert
        result.IsSuccess.Should().BeTrue();
        var created = result.Value;
        created.Name.Should().Be("Sales");
        created.Code.Value.Should().Be("SALES");
        created.Description.Should().BeNull();
        created.IsRoot.Should().BeFalse();
        Periods(created).Should().Equal((_data.Root.Id, BusinessTree.Start, null));
        _data.Tree.Find(created.Id).Should().BeSameAs(created);
    }

    [Fact]
    public void Create_ThenChangedBeforeItsFirstSave_RecordsWhatEachStepSaw()
    {
        // Arrange — a new record has no key, so its events wait for the save
        var created = Create(endsOn: _october).Value;
        created.UpdateDetails("Global Sales", new BusinessOrganizationCode("GSALES"), null, null, _actor, BusinessTree.Now);

        // Act
        created.DomainEvents.Should().BeEmpty();
        created.ExecutePostPersistenceActions();

        // Assert
        created.DomainEvents.Should().HaveCount(3);
        var createdEvent = created.DomainEvents.OfType<BusinessOrganizationCreatedEvent>().Single();
        createdEvent.Name.Should().Be("Sales");
        createdEvent.Code.Value.Should().Be("SALES");
        createdEvent.ParentId.Should().Be(_data.Root.Id);
        createdEvent.StartsOn.Should().Be(BusinessTree.Start);
        createdEvent.EventVersion.Should().Be("1.0");
        created.DomainEvents.OfType<BusinessOrganizationEndedEvent>().Single().EndsOn.Should().Be(_october);
        var updated = created.DomainEvents.OfType<BusinessOrganizationDetailsUpdatedEvent>().Single();
        updated.Name.Should().Be("Global Sales");
        updated.Previous.Name.Should().Be("Sales");
    }

    [Fact]
    public void Create_RejectsABlankName()
    {
        // Act
        var result = Create(" ");

        // Assert
        result.Error.Should().Be("An organization needs a name.");
        _data.Tree.Organizations.Should().ContainSingle();
    }

    [Fact]
    public void Create_AcceptsTheLongestNameAndDescription_AndNoLonger()
    {
        // Arrange
        var name = new string('n', BusinessOrganization.NameMaxLength);
        var description = new string('d', BusinessOrganization.DescriptionMaxLength);

        // Act
        var longest = Create(name, "LONG", description);
        var longerName = Create(name + "n", "LONGN");
        var longerDescription = Create("Sales", "LONGD", description + "d");

        // Assert
        longest.IsSuccess.Should().BeTrue();
        longerName.Error.Should().Contain("at most 128");
        longerDescription.Error.Should().Contain("at most 1024");
    }

    [Fact]
    public void Create_RejectsAnEndBeforeItsStart_ButTakesASingleDay()
    {
        // Act
        var before = Create(endsOn: BusinessTree.Start.PlusDays(-1));
        var sameDay = Create(endsOn: BusinessTree.Start);

        // Assert
        before.Error.Should().Be("The end date cannot be before the start date.");
        sameDay.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Create_RejectsAParentThatDoesNotExist()
    {
        // Act
        var result = Create(parentId: Guid.NewGuid());

        // Assert
        result.Error.Should().Be("The parent organization was not found.");
    }

    [Fact]
    public void StateOn_FollowsTheFirstAndLastDay()
    {
        // Arrange
        var organization = _data.Add("SALES", start: _july, end: _october);

        // Act & Assert
        organization.StateOn(_july.PlusDays(-1)).Should().Be(BusinessOrganizationState.Planned);
        organization.StateOn(_july).Should().Be(BusinessOrganizationState.Active);
        organization.StateOn(_october).Should().Be(BusinessOrganizationState.Active);
        organization.StateOn(_october.PlusDays(1)).Should().Be(BusinessOrganizationState.Ended);
    }

    [Fact]
    public void UpdateDetails_RecordsBothEnds()
    {
        // Arrange
        var organization = _data.Add("SALES");
        var label = Guid.NewGuid();

        // Act
        var result = organization.UpdateDetails("Global Sales", new BusinessOrganizationCode("gsales"), "Sells", label, _actor, BusinessTree.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var raised = organization.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<BusinessOrganizationDetailsUpdatedEvent>().Which;
        raised.Name.Should().Be("Global Sales");
        raised.Code.Value.Should().Be("GSALES");
        raised.Description.Should().Be("Sells");
        raised.LevelLabelId.Should().Be(label);
        raised.Previous.Should().Be(new BusinessOrganizationDetailsValues("SALES", new BusinessOrganizationCode("SALES"), null, null));
    }

    [Fact]
    public void UpdateDetails_RaisesNothing_WhenNothingChangedOnceTrimmed()
    {
        // Arrange
        var organization = _data.Add("SALES");

        // Act
        var result = organization.UpdateDetails(" SALES ", new BusinessOrganizationCode("sales"), " ", null, _actor, BusinessTree.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        organization.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Move_ClosesThePeriodTheDayBefore_AndOpensOne()
    {
        // Arrange
        var emea = _data.Add("EMEA");
        var sales = _data.Add("SALES");

        // Act
        var result = sales.Move(_data.Tree, emea.Id, _july, _actor, BusinessTree.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        Periods(sales).Should().Equal(
            (_data.Root.Id, BusinessTree.Start, new LocalDate(2026, 6, 30)),
            (emea.Id, _july, null));
        var raised = sales.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<BusinessOrganizationMovedEvent>().Which;
        raised.FromParentId.Should().Be(_data.Root.Id);
        raised.ToParentId.Should().Be(emea.Id);
        raised.EffectiveOn.Should().Be(_july);
        raised.PreviousParentPeriods.Should().ContainSingle().Which.DateRange.End.Should().BeNull();
        raised.ParentPeriods.Select(p => p.ParentId).Should().Equal(_data.Root.Id, emea.Id);
        raised.RelatedAggregates.Select(a => a.AggregateId).Should().Equal(_data.Root.Id, emea.Id);
    }

    [Fact]
    public void Move_InsideAPeriodThatHasAnEnd_KeepsThatEnd()
    {
        // Arrange — a later move is already planned
        var emea = _data.Add("EMEA");
        var apac = _data.Add("APAC");
        var sales = _data.Add("SALES");
        sales.Move(_data.Tree, emea.Id, _october, _actor, BusinessTree.Now);

        // Act
        var result = sales.Move(_data.Tree, apac.Id, _july, _actor, BusinessTree.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        Periods(sales).Should().Equal(
            (_data.Root.Id, BusinessTree.Start, new LocalDate(2026, 6, 30)),
            (apac.Id, _july, new LocalDate(2026, 9, 30)),
            (emea.Id, _october, null));
    }

    [Fact]
    public void Move_RejectsDaysAndParentsThatAreNotAMove()
    {
        // Arrange
        var emea = _data.Add("EMEA");
        var sales = _data.Add("SALES", start: _july);
        sales.Move(_data.Tree, emea.Id, _october, _actor, BusinessTree.Now);
        sales.ClearDomainEvents();

        // Act
        var beforeItStarts = sales.Move(_data.Tree, emea.Id, _july.PlusDays(-1), _actor, BusinessTree.Now);
        var sameParent = sales.Move(_data.Tree, _data.Root.Id, _july.PlusDays(5), _actor, BusinessTree.Now);
        var onAStart = sales.Move(_data.Tree, emea.Id, _july, _actor, BusinessTree.Now);
        var towardsTheNext = sales.Move(_data.Tree, emea.Id, _july.PlusDays(5), _actor, BusinessTree.Now);
        var root = _data.Root.Move(_data.Tree, emea.Id, _july, _actor, BusinessTree.Now);

        // Assert
        beforeItStarts.Error.Should().Be("SALES is not in the tree on 2026-06-30.");
        sameParent.Error.Should().Be("SALES is already beneath that parent on 2026-07-06.");
        onAStart.Error.Should().Be("A parent period already starts on 2026-07-01. Correct it instead.");
        towardsTheNext.Error.Should().Be("SALES already moves to that parent on 2026-10-01. Correct that period's start instead.");
        root.Error.Should().Be("The top of the tree has no parent.");
        sales.ParentPeriods.Should().HaveCount(2);
        sales.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void CorrectParentPeriod_MovesTheStart_AndThePeriodBeforeMeetsIt()
    {
        // Arrange
        var emea = _data.Add("EMEA");
        var sales = _data.Add("SALES");
        sales.Move(_data.Tree, emea.Id, _july, _actor, BusinessTree.Now);
        sales.ClearDomainEvents();
        var periodId = sales.ParentPeriods[1].Id;

        // Act
        var result = sales.CorrectParentPeriod(_data.Tree, periodId, emea.Id, _october, _actor, BusinessTree.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        Periods(sales).Should().Equal(
            (_data.Root.Id, BusinessTree.Start, new LocalDate(2026, 9, 30)),
            (emea.Id, _october, null));
        var raised = sales.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<BusinessOrganizationParentPeriodCorrectedEvent>().Which;
        raised.PeriodId.Should().Be(periodId);
        (raised.FromStart, raised.ToStart).Should().Be((_july, _october));
        (raised.FromParentId, raised.ToParentId).Should().Be((emea.Id, emea.Id));
        raised.PreviousParentPeriods[0].DateRange.End.Should().Be(new LocalDate(2026, 6, 30));
        raised.ParentPeriods[0].DateRange.End.Should().Be(new LocalDate(2026, 9, 30));
    }

    [Fact]
    public void CorrectParentPeriod_ChangesTheParent_WithoutAddingAPeriod()
    {
        // Arrange
        var emea = _data.Add("EMEA");
        var sales = _data.Add("SALES");

        // Act
        var result = sales.CorrectParentPeriod(_data.Tree, sales.ParentPeriods[0].Id, emea.Id, BusinessTree.Start, _actor, BusinessTree.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        Periods(sales).Should().Equal((emea.Id, BusinessTree.Start, null));
    }

    [Fact]
    public void CorrectParentPeriod_RaisesNothing_WhenNothingChanged()
    {
        // Arrange
        var sales = _data.Add("SALES");

        // Act
        var result = sales.CorrectParentPeriod(_data.Tree, sales.ParentPeriods[0].Id, _data.Root.Id, BusinessTree.Start, _actor, BusinessTree.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        sales.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void CorrectParentPeriod_RejectsWhatWouldOverlapANeighbour()
    {
        // Arrange — root, then EMEA from July, then APAC from October
        var emea = _data.Add("EMEA");
        var apac = _data.Add("APAC");
        var sales = _data.Add("SALES");
        sales.Move(_data.Tree, emea.Id, _july, _actor, BusinessTree.Now);
        sales.Move(_data.Tree, apac.Id, _october, _actor, BusinessTree.Now);
        var middle = sales.ParentPeriods[1].Id;

        // Act
        var afterItsEnd = sales.CorrectParentPeriod(_data.Tree, middle, emea.Id, _october, _actor, BusinessTree.Now);
        var overThePrevious = sales.CorrectParentPeriod(_data.Tree, middle, emea.Id, BusinessTree.Start, _actor, BusinessTree.Now);
        var unknown = sales.CorrectParentPeriod(_data.Tree, Guid.NewGuid(), emea.Id, _july, _actor, BusinessTree.Now);

        // Assert
        afterItsEnd.Error.Should().Contain("ends on 2026-09-30");
        overThePrevious.Error.Should().Contain("must start after that");
        unknown.Error.Should().Be("The parent period was not found.");
    }

    [Fact]
    public void CorrectParentPeriod_CannotStartLaterThanSomethingBeneathIt()
    {
        // Arrange
        var emea = _data.Add("EMEA");
        _data.Add("SALES", emea);

        // Act
        var result = emea.CorrectParentPeriod(_data.Tree, emea.ParentPeriods[0].Id, _data.Root.Id, _july, _actor, BusinessTree.Now);

        // Assert
        result.Error.Should().Contain("SALES is beneath EMEA from 2026-01-01");
    }

    [Fact]
    public void CancelMove_RunsThePreviousPeriodOn()
    {
        // Arrange
        var emea = _data.Add("EMEA");
        var sales = _data.Add("SALES");
        sales.Move(_data.Tree, emea.Id, _july, _actor, BusinessTree.Now);
        sales.ClearDomainEvents();

        // Act
        var result = sales.CancelMove(_data.Tree, sales.ParentPeriods[1].Id, _actor, BusinessTree.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        Periods(sales).Should().Equal((_data.Root.Id, BusinessTree.Start, null));
        var raised = sales.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<BusinessOrganizationMoveCanceledEvent>().Which;
        (raised.FromParentId, raised.ToParentId, raised.EffectiveOn).Should().Be((emea.Id, _data.Root.Id, _july));
        raised.ParentPeriods.Should().ContainSingle();
        raised.PreviousParentPeriods.Should().HaveCount(2);
    }

    [Fact]
    public void CancelMove_RejectsTheFirstPeriod()
    {
        // Arrange
        var sales = _data.Add("SALES");

        // Act
        var result = sales.CancelMove(_data.Tree, sales.ParentPeriods[0].Id, _actor, BusinessTree.Now);

        // Assert
        result.Error.Should().Contain("not a move");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AMistakenMoveAwayAndBack_IsTakenBackWhole_EvenOnceItsParentHasEnded(bool byCanceling)
    {
        // Arrange — the root, EMEA for a while, then the root again; EMEA ended the day SALES left it
        var emea = _data.Add("EMEA");
        var sales = _data.Add("SALES");
        sales.Move(_data.Tree, emea.Id, _july, _actor, BusinessTree.Now);
        sales.Move(_data.Tree, _data.Root.Id, _october, _actor, BusinessTree.Now);
        emea.End(_data.Tree, _october.PlusDays(-1), successorId: null, _actor, BusinessTree.Now);
        var mistaken = sales.ParentPeriods[1].Id;

        // Act
        var result = byCanceling
            ? sales.CancelMove(_data.Tree, mistaken, _actor, BusinessTree.Now)
            : sales.CorrectParentPeriod(_data.Tree, mistaken, _data.Root.Id, _july, _actor, BusinessTree.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        Periods(sales).Should().Equal((_data.Root.Id, BusinessTree.Start, null));
    }

    [Fact]
    public void CorrectParentPeriod_ToTheNextParent_JoinsTheTwo()
    {
        // Arrange — beneath APAC until it ended, then EMEA; it had been beneath EMEA all along
        var emea = _data.Add("EMEA");
        var apac = _data.Add("APAC");
        var sales = _data.Add("SALES", apac);
        sales.Move(_data.Tree, emea.Id, _july, _actor, BusinessTree.Now);
        apac.End(_data.Tree, _july.PlusDays(-1), successorId: null, _actor, BusinessTree.Now);
        sales.ClearDomainEvents();

        // Act
        var result = sales.CorrectParentPeriod(_data.Tree, sales.ParentPeriods[0].Id, emea.Id, BusinessTree.Start, _actor, BusinessTree.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        Periods(sales).Should().Equal((emea.Id, BusinessTree.Start, null));
        var raised = sales.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<BusinessOrganizationParentPeriodCorrectedEvent>().Which;
        raised.PreviousParentPeriods.Should().HaveCount(2);
        raised.ParentPeriods.Should().ContainSingle();
    }

    [Fact]
    public void CancelMove_IsRefused_OnceThePreviousParentHasEnded()
    {
        // Arrange
        var emea = _data.Add("EMEA");
        var sales = _data.Add("SALES", emea);
        sales.Move(_data.Tree, _data.Root.Id, _july, _actor, BusinessTree.Now);
        emea.End(_data.Tree, _july.PlusDays(-1), successorId: null, _actor, BusinessTree.Now);

        // Act
        var result = sales.CancelMove(_data.Tree, sales.ParentPeriods[1].Id, _actor, BusinessTree.Now);

        // Assert
        result.Error.Should().Contain("EMEA is not in the tree for the whole time");
        sales.ParentPeriods.Should().HaveCount(2);
    }

    [Fact]
    public void CancelMove_KeepsTheLastDay()
    {
        // Arrange
        var emea = _data.Add("EMEA");
        var sales = _data.Add("SALES");
        sales.Move(_data.Tree, emea.Id, _july, _actor, BusinessTree.Now);
        sales.End(_data.Tree, _october, successorId: null, _actor, BusinessTree.Now);

        // Act
        sales.CancelMove(_data.Tree, sales.ParentPeriods[1].Id, _actor, BusinessTree.Now);

        // Assert
        Periods(sales).Should().Equal((_data.Root.Id, BusinessTree.Start, _october));
    }

    [Fact]
    public void CorrectParentPeriod_OfAStart_ShowsInTheActivityOfTheParentBefore()
    {
        // Arrange
        var (emea, apac) = (_data.Add("EMEA"), _data.Add("APAC"));
        var sales = _data.Add("SALES", emea);
        sales.Move(_data.Tree, apac.Id, _july, _actor, BusinessTree.Now);
        sales.ClearDomainEvents();

        // Act
        sales.CorrectParentPeriod(_data.Tree, sales.ParentPeriods[1].Id, apac.Id, _october, _actor, BusinessTree.Now);

        // Assert — EMEA keeps it three months longer
        sales.DomainEvents.OfType<BusinessOrganizationParentPeriodCorrectedEvent>().Single()
            .RelatedAggregates.Select(a => a.AggregateId).Should().BeEquivalentTo([apac.Id, emea.Id]);
    }

    [Fact]
    public void CorrectEnd_RewritesTheLastDay_EvenOnceItsParentHasEnded()
    {
        // Arrange — both ended the same day
        var emea = _data.Add("EMEA");
        var sales = _data.Add("SALES", emea);
        sales.End(_data.Tree, _october, successorId: null, _actor, BusinessTree.Now);
        emea.End(_data.Tree, _october, successorId: null, _actor, BusinessTree.Now);
        sales.ClearDomainEvents();

        // Act
        var same = sales.CorrectEnd(_data.Tree, _october, successorId: null, _actor, BusinessTree.Now);
        var eventsAfterSame = sales.DomainEvents.Count;
        var later = sales.CorrectEnd(_data.Tree, _october.PlusDays(1), successorId: null, _actor, BusinessTree.Now);
        var earlier = sales.CorrectEnd(_data.Tree, _july, successorId: null, _actor, BusinessTree.Now);
        var beforeStart = sales.CorrectEnd(_data.Tree, BusinessTree.Start.PlusDays(-1), successorId: null, _actor, BusinessTree.Now);

        // Assert
        same.IsSuccess.Should().BeTrue();
        eventsAfterSame.Should().Be(0);
        later.Error.Should().Contain("EMEA is not in the tree for the whole time");
        earlier.IsSuccess.Should().BeTrue();
        beforeStart.Error.Should().Contain("cannot end before that");
        sales.EndsOn.Should().Be(_july);
        var raised = sales.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<BusinessOrganizationEndCorrectedEvent>().Which;
        (raised.FromEndsOn, raised.ToEndsOn, raised.ParentId).Should().Be((_october, _july, emea.Id));
    }

    [Fact]
    public void CorrectEnd_NeedsAnEnd()
    {
        // Arrange
        var sales = _data.Add("SALES");

        // Act
        var open = sales.CorrectEnd(_data.Tree, _july, successorId: null, _actor, BusinessTree.Now);
        var root = _data.Root.CorrectEnd(_data.Tree, _july, successorId: null, _actor, BusinessTree.Now);

        // Assert
        open.Error.Should().Be("SALES has no end to correct.");
        root.Error.Should().Contain("no end to correct");
    }

    [Fact]
    public void End_ThenReinstate_RestoresIt_AndRecordsBoth()
    {
        // Arrange
        var sales = _data.Add("SALES");

        // Act
        var ended = sales.End(_data.Tree, _july, successorId: null, _actor, BusinessTree.Now);
        var endsOn = sales.EndsOn;
        var again = sales.End(_data.Tree, _october, successorId: null, _actor, BusinessTree.Now);
        var reinstated = sales.Reinstate(_data.Tree, _actor, BusinessTree.Now);
        var reinstatedAgain = sales.Reinstate(_data.Tree, _actor, BusinessTree.Now);

        // Assert
        ended.IsSuccess.Should().BeTrue();
        endsOn.Should().Be(_july);
        again.Error.Should().Contain("already ends on 2026-07-01");
        reinstated.IsSuccess.Should().BeTrue();
        sales.EndsOn.Should().BeNull();
        reinstatedAgain.Error.Should().Contain("no end to take back");
        sales.DomainEvents.Should().HaveCount(2);
        sales.DomainEvents.OfType<BusinessOrganizationEndedEvent>().Single().EndsOn.Should().Be(_july);
        sales.DomainEvents.OfType<BusinessOrganizationReinstatedEvent>().Single().PreviousEndsOn.Should().Be(_july);
    }

    [Fact]
    public void End_WaitsForWhatIsBeneathIt()
    {
        // Arrange
        var emea = _data.Add("EMEA");
        var sales = _data.Add("SALES", emea);

        // Act
        var tooSoon = emea.End(_data.Tree, _july, successorId: null, _actor, BusinessTree.Now);
        sales.End(_data.Tree, _july, successorId: null, _actor, BusinessTree.Now);
        var together = emea.End(_data.Tree, _july, successorId: null, _actor, BusinessTree.Now);

        // Assert
        tooSoon.Error.Should().Be("SALES is still beneath EMEA after 2026-07-01. Move or end it first.");
        together.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void End_RejectsTheRoot_ADayBeforeItStarts_AndOneBeforeAPlannedMove()
    {
        // Arrange
        var emea = _data.Add("EMEA");
        var sales = _data.Add("SALES");
        sales.Move(_data.Tree, emea.Id, _october, _actor, BusinessTree.Now);

        // Act
        var root = _data.Root.End(_data.Tree, _july, successorId: null, _actor, BusinessTree.Now);
        var beforeStart = emea.End(_data.Tree, BusinessTree.Start.PlusDays(-1), successorId: null, _actor, BusinessTree.Now);
        var beforeMove = sales.End(_data.Tree, _july, successorId: null, _actor, BusinessTree.Now);

        // Assert
        root.Error.Should().Be("The top of the tree cannot be ended.");
        beforeStart.Error.Should().Contain("cannot end before that");
        beforeMove.Error.Should().Contain("Cancel that move");
    }

    [Fact]
    public void Reinstate_FailsWhileItsParentHasEnded()
    {
        // Arrange
        var emea = _data.Add("EMEA");
        var sales = _data.Add("SALES", emea);
        sales.End(_data.Tree, _july, successorId: null, _actor, BusinessTree.Now);
        emea.End(_data.Tree, _october, successorId: null, _actor, BusinessTree.Now);

        // Act
        var result = sales.Reinstate(_data.Tree, _actor, BusinessTree.Now);

        // Assert
        result.Error.Should().Contain("EMEA is not in the tree for the whole time");
        sales.EndsOn.Should().Be(_july);
    }

    [Fact]
    public void Delete_IsOnlyForOneNothingWasEverBeneath()
    {
        // Arrange — SALES has left EMEA, which still counts
        var emea = _data.Add("EMEA");
        var sales = _data.Add("SALES", emea);
        sales.Move(_data.Tree, _data.Root.Id, _july, _actor, BusinessTree.Now);
        sales.ClearDomainEvents();

        // Act
        var root = _data.Root.Delete(_data.Tree, _actor, BusinessTree.Now);
        var referredTo = emea.Delete(_data.Tree, _actor, BusinessTree.Now);
        var leaf = sales.Delete(_data.Tree, _actor, BusinessTree.Now);

        // Assert
        root.Error.Should().Be("The top of the tree cannot be deleted.");
        referredTo.Error.Should().Contain("End it instead");
        leaf.IsSuccess.Should().BeTrue();
        sales.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<BusinessOrganizationDeletedEvent>()
            .Which.Name.Should().Be("SALES");
    }
}
