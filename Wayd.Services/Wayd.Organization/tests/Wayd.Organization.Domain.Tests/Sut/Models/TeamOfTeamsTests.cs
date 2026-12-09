using Wayd.Common.Domain.Enums.Organization;
using Wayd.Common.Domain.Events.Organization;
using Wayd.Common.Domain.Models.Organizations;
using Wayd.Common.Models;
using Wayd.Organization.Domain.Models;
using Wayd.Organization.Domain.Tests.Data;
using Wayd.Tests.Shared;
using Wayd.Tests.Shared.Extensions;
using NodaTime;
using NodaTime.Extensions;
using NodaTime.Testing;
using Wayd.Common.Domain.Events;

namespace Wayd.Organization.Domain.Tests.Sut.Models;

public class TeamOfTeamsTests
{
    private readonly TestingDateTimeProvider _dateTimeProvider;
    private readonly TeamOfTeamsFaker _teamOfTeamsFaker;

    public TeamOfTeamsTests()
    {
        _dateTimeProvider = new(new FakeClock(DateTime.UtcNow.ToInstant()));
        _teamOfTeamsFaker = new();
    }

    #region Create

    [Fact]
    public void Create_WhenValid_Success()
    {
        // Arrange
        var fakeTeamOfTeams = _teamOfTeamsFaker.Generate();

        // Act
        var sut = TeamOfTeams.Create(fakeTeamOfTeams.Name, fakeTeamOfTeams.Code, fakeTeamOfTeams.Description, fakeTeamOfTeams.ActiveDate, "UTC", EventActor.System, _dateTimeProvider.Now);

        // Assert
        sut.Type.Should().Be(TeamType.TeamOfTeams);
        sut.Code.Should().Be(fakeTeamOfTeams.Code);
        sut.Name.Should().Be(fakeTeamOfTeams.Name);
        sut.Description.Should().Be(fakeTeamOfTeams.Description);
        sut.IsActive.Should().BeTrue();
        sut.ParentMemberships.Should().BeEmpty();
        sut.ChildMemberships.Should().BeEmpty();

        sut.PostPersistenceActions.Should().NotBeEmpty();

        // get the first action and execute it to ensure it's a valid TeamCreatedEvent
        var action = sut.PostPersistenceActions.First();
        action.Should().NotBeNull();
        action();
        sut.DomainEvents.Should().NotBeEmpty();
        sut.DomainEvents.Should().ContainSingle(e => e is TeamCreatedEvent);

        // get the event and verify its properties
        var createdEvent = sut.DomainEvents.OfType<TeamCreatedEvent>().First();
        createdEvent.Id.Should().Be(sut.Id);
        createdEvent.Key.Should().Be(sut.Key);
        createdEvent.Code.Should().Be(sut.Code);
        createdEvent.Name.Should().Be(sut.Name);
        createdEvent.Description.Should().Be(sut.Description);
        createdEvent.Type.Should().Be(TeamType.TeamOfTeams);
        createdEvent.ActiveDate.Should().Be(sut.ActiveDate);
        createdEvent.InactiveDate.Should().BeNull();
        createdEvent.IsActive.Should().BeTrue();
    }

    [Fact]
    public void Create_ThenDeactivatedBeforeTheFirstSave_RecordsTheTeamAsCreated()
    {
        // Arrange — what the team import does for an already-retired row: create the team active, the
        // only way the domain allows, then deactivate it, all before one save
        var fakeTeamOfTeams = _teamOfTeamsFaker.Generate();
        var sut = TeamOfTeams.Create(fakeTeamOfTeams.Name, fakeTeamOfTeams.Code, fakeTeamOfTeams.Description, fakeTeamOfTeams.ActiveDate, "UTC", EventActor.System, _dateTimeProvider.Now);
        var inactiveDate = fakeTeamOfTeams.ActiveDate.PlusDays(30);

        // Act
        sut.Deactivate(TeamDeactivatableArgs.Create(inactiveDate, EventActor.System, _dateTimeProvider.Now));
        sut.ExecutePostPersistenceActions();

        // Assert
        var createdEvent = sut.DomainEvents.OfType<TeamCreatedEvent>().Should().ContainSingle().Subject;
        createdEvent.IsActive.Should().BeTrue("the deactivation is its own event");
        createdEvent.InactiveDate.Should().BeNull();
        sut.DomainEvents.Should().ContainSingle(e => e is TeamDeactivatedEvent);
    }

    [Fact]
    public void Deactivate_BeforeTheFirstSave_WaitsForTheKey()
    {
        // Arrange — a new team of teams has no Key until the save assigns one
        var fakeTeamOfTeams = _teamOfTeamsFaker.Generate();
        var sut = TeamOfTeams.Create(fakeTeamOfTeams.Name, fakeTeamOfTeams.Code, fakeTeamOfTeams.Description, fakeTeamOfTeams.ActiveDate, "UTC", EventActor.System, _dateTimeProvider.Now);
        var inactiveDate = fakeTeamOfTeams.ActiveDate.PlusDays(30);

        // Act
        sut.Deactivate(TeamDeactivatableArgs.Create(inactiveDate, EventActor.System, _dateTimeProvider.Now));

        // Assert
        sut.DomainEvents.Should().BeEmpty();
        sut.PostPersistenceActions.Should().HaveCount(3);
    }

    [Fact]
    public void Create_WithNullName_Throws()
    {
        // Arrange
        var fakeTeamOfTeams = _teamOfTeamsFaker.Generate();
        string? name = null;

        // Act
        Action action = () => TeamOfTeams.Create(name!, fakeTeamOfTeams.Code, fakeTeamOfTeams.Description, fakeTeamOfTeams.ActiveDate, "UTC", EventActor.System, _dateTimeProvider.Now);

        // Assert
        action.Should().Throw<ArgumentException>().WithMessage("Value cannot be null. (Parameter 'Name')");
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Create_WithInvalidName_Throws(string name)
    {
        // Arrange
        var fakeTeamOfTeams = _teamOfTeamsFaker.Generate();

        // Act
        Action action = () => TeamOfTeams.Create(name, fakeTeamOfTeams.Code, fakeTeamOfTeams.Description, fakeTeamOfTeams.ActiveDate, "UTC", EventActor.System, _dateTimeProvider.Now);

        // Assert
        action.Should().Throw<ArgumentException>().WithMessage("Required input Name was empty. (Parameter 'Name')");
    }

    [Fact]
    public void Create_WithNullCode_Throws()
    {
        // Arrange
        var fakeTeamOfTeams = _teamOfTeamsFaker.Generate();
        TeamCode code = null!;

        // Act
        Action action = () => TeamOfTeams.Create(fakeTeamOfTeams.Name, code, fakeTeamOfTeams.Description, fakeTeamOfTeams.ActiveDate, "UTC", EventActor.System, _dateTimeProvider.Now);

        // Assert
        action.Should().Throw<ArgumentException>().WithMessage("Value cannot be null. (Parameter 'Code')");
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    public void Create_WithInvalidDescription_IsNull(string? description)
    {
        // Arrange
        var fakeTeamOfTeams = _teamOfTeamsFaker.Generate();

        // Act
        var sut = TeamOfTeams.Create(fakeTeamOfTeams.Name, fakeTeamOfTeams.Code, description, fakeTeamOfTeams.ActiveDate, "UTC", EventActor.System, _dateTimeProvider.Now);

        // Assert
        sut.Description.Should().BeNull();
    }

    #endregion Create


    #region Update

    [Fact]
    public void UpdateDetails_WhenValid_Success()
    {
        // Arrange
        var team = _teamOfTeamsFaker.Generate();

        var name = "New Team Name ";
        var code = new TeamCode("NEWTEST");
        var description = "New Description ";

        // Act
        team.UpdateDetails(name, code, description, EventActor.System, _dateTimeProvider.Now);

        // Assert
        team.Type.Should().Be(TeamType.TeamOfTeams);
        team.Code.Should().Be(code);
        team.Name.Should().Be(name.Trim());
        team.Description.Should().Be(description.Trim());
        team.IsActive.Should().BeTrue();

        team.DomainEvents.Should().NotBeEmpty();
        team.DomainEvents.Should().ContainSingle(e => e is TeamDetailsUpdatedEvent);
    }

    [Fact]
    public void UpdateDetails_WhenChanged_RaisesEventCarryingBothEnds()
    {
        // Arrange
        var team = _teamOfTeamsFaker.Generate();
        var before = new TeamDetails(team.Code, team.Name, team.Description);
        var timestamp = _dateTimeProvider.Now;

        // Act
        team.UpdateDetails("Borealis ", new TeamCode("BOR"), null, EventActor.System, timestamp);

        // Assert
        var raised = team.DomainEvents.OfType<TeamDetailsUpdatedEvent>().Should().ContainSingle().Subject;
        raised.Id.Should().Be(team.Id);
        raised.Key.Should().Be(team.Key);
        raised.Code.Should().Be(new TeamCode("BOR"));
        raised.Name.Should().Be("Borealis");
        raised.Description.Should().BeNull();
        raised.Previous.Should().Be(before);
        raised.Timestamp.Should().Be(timestamp);
    }

    [Fact]
    public void UpdateDetails_WithNullName_Throws()
    {
        // Arrange
        var team = _teamOfTeamsFaker.Generate();
        string name = null!;

        // Act
        var act = () => team.UpdateDetails(name, team.Code, team.Description, EventActor.System, _dateTimeProvider.Now);

        // Assert
        act.Should().Throw<ArgumentNullException>().WithParameterName("Name");

        team.DomainEvents.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void UpdateDetails_WithInvalidName_Throws(string name)
    {
        // Arrange
        var team = _teamOfTeamsFaker.Generate();

        // Act
        var act = () => team.UpdateDetails(name, team.Code, team.Description, EventActor.System, _dateTimeProvider.Now);

        // Assert
        act.Should().Throw<ArgumentException>().WithParameterName("Name");

        team.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void UpdateDetails_WithNullCode_Throws()
    {
        // Arrange
        var team = _teamOfTeamsFaker.Generate();
        TeamCode code = null!;

        // Act
        var act = () => team.UpdateDetails(team.Name, code, team.Description, EventActor.System, _dateTimeProvider.Now);

        // Assert
        act.Should().Throw<ArgumentNullException>().WithParameterName("Code");

        team.DomainEvents.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    public void UpdateDetails_WithInvalidDescription_IsNull(string? description)
    {
        // Arrange
        var team = _teamOfTeamsFaker.Generate();

        // Act
        var result = team.UpdateDetails(team.Name, team.Code, description, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        team.Description.Should().BeNull();

        team.DomainEvents.Should().NotBeEmpty();
        team.DomainEvents.Should().ContainSingle(e => e is TeamDetailsUpdatedEvent);
    }

    [Fact]
    public void UpdateDetails_WhenNothingChanged_RaisesNoEvent()
    {
        // Arrange — the values a whole-record save sends back, before the setters normalise them
        var team = _teamOfTeamsFaker.Generate();
        var name = $"{team.Name} ";
        var code = new TeamCode(team.Code.Value.ToLower());
        var description = $" {team.Description}";

        // Act
        var result = team.UpdateDetails(name, code, description, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        team.DomainEvents.Should().BeEmpty();
    }

    #endregion Update


    #region IActivatable

    [Fact]
    public void Activate_WhenActive_SetsIsActiveToFalse()
    {
        // Arrange
        var inactiveDate = _dateTimeProvider.Now.Minus(Duration.FromDays(10)).InUtc().LocalDateTime.Date;
        var team = _teamOfTeamsFaker.AsInactive(inactiveDate).Generate();

        // Act
        team.Activate(TeamActivatableArgs.Create(EventActor.System, _dateTimeProvider.Now));

        // Assert
        team.IsActive.Should().BeTrue();

        team.DomainEvents.Should().NotBeEmpty();
        team.DomainEvents.Should().ContainSingle(e => e is TeamActivatedEvent);
    }

    [Fact]
    public void Deactivate_WhenActiveAndNoActiveMemberships_Success()
    {
        // Arrange
        var team = _teamOfTeamsFaker.Generate();
        var inactiveDate = _dateTimeProvider.Now.InUtc().LocalDateTime.Date;
        var args = TeamDeactivatableArgs.Create(inactiveDate, EventActor.System, _dateTimeProvider.Now);

        // Act
        var result = team.Deactivate(args);

        // Assert
        result.IsSuccess.Should().BeTrue();
        team.IsActive.Should().BeFalse();
        team.InactiveDate.Should().Be(inactiveDate);
        team.DomainEvents.Should().ContainSingle(e => e is TeamDeactivatedEvent);
    }

    [Fact]
    public void Deactivate_WhenAlreadyInactive_Failure()
    {
        // Arrange
        var inactiveDate = _dateTimeProvider.Now.Minus(Duration.FromDays(10)).InUtc().LocalDateTime.Date;
        var team = _teamOfTeamsFaker.AsInactive(inactiveDate).Generate();
        var args = TeamDeactivatableArgs.Create(inactiveDate, EventActor.System, _dateTimeProvider.Now);

        // Act
        var result = team.Deactivate(args);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("The team of teams is already inactive.");
        team.IsActive.Should().BeFalse();
        team.InactiveDate.Should().NotBeNull();
        team.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Deactivate_WhenActiveAndAsOfDateBeforeActiveDate_Failure()
    {
        // Arrange
        var team = _teamOfTeamsFaker.Generate();
        var inactiveDate = team.ActiveDate.PlusDays(-5);
        var args = TeamDeactivatableArgs.Create(inactiveDate, EventActor.System, _dateTimeProvider.Now);

        // Act
        var result = team.Deactivate(args);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("The inactive date cannot be on or before the active date.");
        team.IsActive.Should().BeTrue();
        team.InactiveDate.Should().BeNull();
    }


    [Fact]
    public void AddTeamMembership_RecordsTheEdgeOnBothTeams()
    {
        // Arrange
        var child = _teamOfTeamsFaker.Generate();
        var parent = _teamOfTeamsFaker.Generate();
        MembershipDateRange dateRange = new(child.ActiveDate.PlusDays(5), null);

        // Act
        var result = child.AddTeamMembership(parent, dateRange, EventActor.System, _dateTimeProvider.Now);

        // Assert — both ends, so the hierarchy is walkable before anything is saved
        result.IsSuccess.Should().BeTrue();
        child.ParentMemberships.Should().ContainSingle();
        parent.ChildMemberships.Should().ContainSingle();
        result.Value.Source.Should().BeSameAs(child);
        result.Value.Target.Should().BeSameAs(parent);
    }

    [Fact]
    public void AddTeamMembership_RefusesACycleFormedByAnEdgeAddedMomentsEarlier()
    {
        // Arrange — the second edge closes a loop with the first, and neither is saved yet
        var art = _teamOfTeamsFaker.Generate();
        var valueStream = _teamOfTeamsFaker.Generate();
        MembershipDateRange dateRange = new(art.ActiveDate.PlusDays(5), null);
        art.AddTeamMembership(valueStream, dateRange, EventActor.System, _dateTimeProvider.Now).IsSuccess.Should().BeTrue();

        // Act
        var result = valueStream.AddTeamMembership(art, dateRange, EventActor.System, _dateTimeProvider.Now);

        // Assert — the check reads the parent's children, which only holds because the first add recorded
        // the edge on both teams rather than waiting for EF to fix it up on save
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("circular");
        valueStream.ParentMemberships.Should().BeEmpty();
    }

    [Fact]
    public void AddTeamMembership_RefusesACycleThroughAnIntermediateTeam()
    {
        // Arrange — A under B, B under C, then C under A closes the loop two levels up
        var a = _teamOfTeamsFaker.Generate();
        var b = _teamOfTeamsFaker.Generate();
        var c = _teamOfTeamsFaker.Generate();
        MembershipDateRange dateRange = new(a.ActiveDate.PlusDays(5), null);
        a.AddTeamMembership(b, dateRange, EventActor.System, _dateTimeProvider.Now).IsSuccess.Should().BeTrue();
        b.AddTeamMembership(c, dateRange, EventActor.System, _dateTimeProvider.Now).IsSuccess.Should().BeTrue();

        // Act
        var result = c.AddTeamMembership(a, dateRange, EventActor.System, _dateTimeProvider.Now);

        // Assert — recursing needs the Source navigation, which Create now sets
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("circular");
    }

    [Fact]
    public void AddTeamMembership_AllowsAParentWhoseDescendantMembershipEndedBeforeTheNewRange()
    {
        // Arrange — A sat under B, and left before B is to be placed under A
        var a = _teamOfTeamsFaker.Generate();
        var b = _teamOfTeamsFaker.Generate();
        var start = a.ActiveDate.PlusDays(5);
        a.AddTeamMembership(b, new MembershipDateRange(start, start.PlusDays(10)), EventActor.System, _dateTimeProvider.Now).IsSuccess.Should().BeTrue();

        // Act
        var result = b.AddTeamMembership(a, new MembershipDateRange(start.PlusDays(11), null), EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void AddTeamMembership_AllowsAParentWhoseDescendantMembershipStartsAfterTheNewRange()
    {
        // Arrange — A will sit under B, but only once B's spell under A is over
        var a = _teamOfTeamsFaker.Generate();
        var b = _teamOfTeamsFaker.Generate();
        var start = a.ActiveDate.PlusDays(5);
        a.AddTeamMembership(b, new MembershipDateRange(start.PlusDays(30), null), EventActor.System, _dateTimeProvider.Now).IsSuccess.Should().BeTrue();

        // Act
        var result = b.AddTeamMembership(a, new MembershipDateRange(start, start.PlusDays(29)), EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void AddTeamMembership_RefusesAParentWhoseFutureDescendantMembershipOverlapsTheNewRange()
    {
        // Arrange — A joins B next month; B under A from now on would meet it then
        var a = _teamOfTeamsFaker.Generate();
        var b = _teamOfTeamsFaker.Generate();
        var start = a.ActiveDate.PlusDays(5);
        a.AddTeamMembership(b, new MembershipDateRange(start.PlusDays(30), null), EventActor.System, _dateTimeProvider.Now).IsSuccess.Should().BeTrue();

        // Act
        var result = b.AddTeamMembership(a, new MembershipDateRange(start, start.PlusDays(30)), EventActor.System, _dateTimeProvider.Now);

        // Assert — the ranges share a single day, which is enough
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("circular");
    }

    [Fact]
    public void AddTeamMembership_AllowsAChainWhoseLinksNeverOverlap()
    {
        // Arrange — A under B ends before B under C begins, so A is never below C
        var a = _teamOfTeamsFaker.Generate();
        var b = _teamOfTeamsFaker.Generate();
        var c = _teamOfTeamsFaker.Generate();
        var start = a.ActiveDate.PlusDays(5);
        a.AddTeamMembership(b, new MembershipDateRange(start, start.PlusDays(10)), EventActor.System, _dateTimeProvider.Now).IsSuccess.Should().BeTrue();
        b.AddTeamMembership(c, new MembershipDateRange(start.PlusDays(20), null), EventActor.System, _dateTimeProvider.Now).IsSuccess.Should().BeTrue();

        // Act — every pair of links overlaps the new one, but no day has all three
        var result = c.AddTeamMembership(a, new MembershipDateRange(start, null), EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void AddTeamMembership_RefusesAChainWhoseLinksAllOverlapTheNewRange()
    {
        // Arrange — A under B and B under C are both in effect from day 20 to day 30
        var a = _teamOfTeamsFaker.Generate();
        var b = _teamOfTeamsFaker.Generate();
        var c = _teamOfTeamsFaker.Generate();
        var start = a.ActiveDate.PlusDays(5);
        a.AddTeamMembership(b, new MembershipDateRange(start, start.PlusDays(30)), EventActor.System, _dateTimeProvider.Now).IsSuccess.Should().BeTrue();
        b.AddTeamMembership(c, new MembershipDateRange(start.PlusDays(20), null), EventActor.System, _dateTimeProvider.Now).IsSuccess.Should().BeTrue();

        // Act
        var result = c.AddTeamMembership(a, new MembershipDateRange(start.PlusDays(25), start.PlusDays(26)), EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("circular");
    }

    [Fact]
    public void UpdateTeamMembership_RefusesDatesThatReachADescendantMembership()
    {
        // Arrange — A was under B until day 10; B is under A from day 11
        var a = _teamOfTeamsFaker.Generate();
        var b = _teamOfTeamsFaker.Generate();
        var start = a.ActiveDate.PlusDays(5);
        var original = new MembershipDateRange(start, start.PlusDays(10));
        var membership = a.AddTeamMembership(b, original, EventActor.System, _dateTimeProvider.Now).Value;
        b.AddTeamMembership(a, new MembershipDateRange(start.PlusDays(11), null), EventActor.System, _dateTimeProvider.Now).IsSuccess.Should().BeTrue();

        // Act — leaving A under B one day longer meets B under A
        var result = a.UpdateTeamMembership(membership.Id, new MembershipDateRange(start, start.PlusDays(11)), EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("circular");
        membership.DateRange.Should().Be(original);
    }

    [Fact]
    public void UpdateTeamMembership_AllowsDatesThatStayClearOfADescendantMembership()
    {
        // Arrange — A was under B until day 10; B is under A from day 11
        var a = _teamOfTeamsFaker.Generate();
        var b = _teamOfTeamsFaker.Generate();
        var start = a.ActiveDate.PlusDays(5);
        var membership = a.AddTeamMembership(b, new MembershipDateRange(start, start.PlusDays(10)), EventActor.System, _dateTimeProvider.Now).Value;
        b.AddTeamMembership(a, new MembershipDateRange(start.PlusDays(11), null), EventActor.System, _dateTimeProvider.Now).IsSuccess.Should().BeTrue();

        // Act — ending A under B sooner cannot meet B under A
        var result = a.UpdateTeamMembership(membership.Id, new MembershipDateRange(start, start.PlusDays(5)), EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        membership.DateRange.Should().Be(new MembershipDateRange(start, start.PlusDays(5)));
    }

    [Fact]
    public void Deactivate_WhenActiveAndHasActiveParentMemberships_Failure()
    {
        // Arrange
        var team = _teamOfTeamsFaker.Generate();
        var teamOfTeams = _teamOfTeamsFaker.Generate();
        LocalDate start = team.ActiveDate.PlusDays(5);
        LocalDate? end = start.PlusDays(90);
        MembershipDateRange dateRange = new(start, end);
        team.AddTeamMembership(teamOfTeams, dateRange, EventActor.System, _dateTimeProvider.Now);

        var inactiveDate = start.PlusDays(10);
        var args = TeamDeactivatableArgs.Create(inactiveDate, EventActor.System, _dateTimeProvider.Now);

        // Act
        var result = team.Deactivate(args);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("The inactive date must be on or after the end date of the last team membership.");
        team.IsActive.Should().BeTrue();
        team.InactiveDate.Should().BeNull();
    }

    [Fact]
    public void Deactivate_WhenActiveAndHasActiveChildMemberships_Failure()
    {
        // Arrange
        var team = _teamOfTeamsFaker.Generate();
        var childTeam = _teamOfTeamsFaker.Generate();
        LocalDate start = team.ActiveDate.PlusDays(5);
        LocalDate? end = start.PlusDays(90);
        MembershipDateRange dateRange = new(start, end);
        childTeam.AddTeamMembership(team, dateRange, EventActor.System, _dateTimeProvider.Now);
        var membership = childTeam.ParentMemberships.First();

        team.AddToPrivateList("_childMemberships", membership);

        var inactiveDate = start.PlusDays(10);
        var args = TeamDeactivatableArgs.Create(inactiveDate, EventActor.System, _dateTimeProvider.Now);

        // Act
        var result = team.Deactivate(args);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("The inactive date must be on or after the end date of the last child team membership.");
        team.IsActive.Should().BeTrue();
        team.InactiveDate.Should().BeNull();
    }

    [Fact]
    public void Deactivate_WhenActiveAndAsOfDateBeforeLatestParentMembershipEnd_Failure()
    {
        // Arrange
        var team = _teamOfTeamsFaker.Generate();
        var teamOfTeams = _teamOfTeamsFaker.Generate();
        LocalDate start = team.ActiveDate.PlusDays(5);
        LocalDate? end = start.PlusDays(90);
        MembershipDateRange dateRange = new(start, end);
        team.AddTeamMembership(teamOfTeams, dateRange, EventActor.System, _dateTimeProvider.Now);

        var inactiveDate = start.PlusDays(10);
        var args = TeamDeactivatableArgs.Create(inactiveDate, EventActor.System, _dateTimeProvider.Now);

        // Act
        var result = team.Deactivate(args);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("The inactive date must be on or after the end date of the last team membership.");
        team.IsActive.Should().BeTrue();
        team.InactiveDate.Should().BeNull();
    }

    [Fact]
    public void Deactivate_WhenActiveAndAsOfDateBeforeLatestChildMembershipEnd_Failure()
    {
        // Arrange
        var team = _teamOfTeamsFaker.Generate();
        var childTeam = _teamOfTeamsFaker.Generate();
        LocalDate start = team.ActiveDate.PlusDays(5);
        LocalDate? end = start.PlusDays(90);
        MembershipDateRange dateRange = new(start, end);
        childTeam.AddTeamMembership(team, dateRange, EventActor.System, _dateTimeProvider.Now);
        var membership = childTeam.ParentMemberships.First();

        team.AddToPrivateList("_childMemberships", membership);

        var inactiveDate = start.PlusDays(10);
        var args = TeamDeactivatableArgs.Create(inactiveDate, EventActor.System, _dateTimeProvider.Now);

        // Act
        var result = team.Deactivate(args);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("The inactive date must be on or after the end date of the last child team membership.");
        team.IsActive.Should().BeTrue();
        team.InactiveDate.Should().BeNull();
    }

    [Fact]
    public void Deactivate_WhenActiveAndAsOfDateOnLatestParentMembershipEnd_Success()
    {
        // Arrange
        var team = _teamOfTeamsFaker.Generate();
        var teamOfTeams = _teamOfTeamsFaker.Generate();
        LocalDate start = team.ActiveDate.PlusDays(5);
        LocalDate? end = start.PlusDays(90);
        MembershipDateRange dateRange = new(start, end);
        team.AddTeamMembership(teamOfTeams, dateRange, EventActor.System, _dateTimeProvider.Now);

        var args = TeamDeactivatableArgs.Create(end.Value, EventActor.System, _dateTimeProvider.Now);

        // Act
        var result = team.Deactivate(args);

        // Assert
        result.IsSuccess.Should().BeTrue();
        team.IsActive.Should().BeFalse();
        team.InactiveDate.Should().Be(end);
    }

    [Fact]
    public void Deactivate_WhenActiveAndAsOfDateOnLatestChildMembershipEnd_Success()
    {
        // Arrange
        var team = _teamOfTeamsFaker.Generate();
        var childTeam = _teamOfTeamsFaker.Generate();
        LocalDate start = team.ActiveDate.PlusDays(5);
        LocalDate? end = start.PlusDays(90);
        MembershipDateRange dateRange = new(start, end);
        childTeam.AddTeamMembership(team, dateRange, EventActor.System, _dateTimeProvider.Now);
        var membership = childTeam.ParentMemberships.First();

        team.AddToPrivateList("_childMemberships", membership);

        var args = TeamDeactivatableArgs.Create(end.Value, EventActor.System, _dateTimeProvider.Now);

        // Act
        var result = team.Deactivate(args);

        // Assert
        result.IsSuccess.Should().BeTrue();
        team.IsActive.Should().BeFalse();
        team.InactiveDate.Should().Be(end);
    }

    [Fact]
    public void Deactivate_WhenActiveAndAsOfDateAfterLatestParentMembershipEnd_Success()
    {
        // Arrange
        var team = _teamOfTeamsFaker.Generate();
        var teamOfTeams = _teamOfTeamsFaker.Generate();
        LocalDate start = team.ActiveDate.PlusDays(5);
        LocalDate? end = start.PlusDays(90);
        MembershipDateRange dateRange = new(start, end);
        team.AddTeamMembership(teamOfTeams, dateRange, EventActor.System, _dateTimeProvider.Now);

        var inactiveDate = start.PlusDays(100);
        var args = TeamDeactivatableArgs.Create(inactiveDate, EventActor.System, _dateTimeProvider.Now);

        // Act
        var result = team.Deactivate(args);

        // Assert
        result.IsSuccess.Should().BeTrue();
        team.IsActive.Should().BeFalse();
        team.InactiveDate.Should().Be(inactiveDate);
    }

    [Fact]
    public void Deactivate_WhenActiveAndAsOfDateAfterLatestChildMembershipEnd_Success()
    {
        // Arrange
        var team = _teamOfTeamsFaker.Generate();
        var childTeam = _teamOfTeamsFaker.Generate();
        LocalDate start = team.ActiveDate.PlusDays(5);
        LocalDate? end = start.PlusDays(90);
        MembershipDateRange dateRange = new(start, end);
        childTeam.AddTeamMembership(team, dateRange, EventActor.System, _dateTimeProvider.Now);
        var membership = childTeam.ParentMemberships.First();

        team.AddToPrivateList("_childMemberships", membership);

        var inactiveDate = start.PlusDays(100);
        var args = TeamDeactivatableArgs.Create(inactiveDate, EventActor.System, _dateTimeProvider.Now);

        // Act
        var result = team.Deactivate(args);

        // Assert
        result.IsSuccess.Should().BeTrue();
        team.IsActive.Should().BeFalse();
        team.InactiveDate.Should().Be(inactiveDate);
    }

    #endregion IActivatable


    #region Memberships

    [Fact]
    public void AddTeamToTeamMembership_WhenNoExistingMemberships_Success()
    {
        // Arrange
        var team = _teamOfTeamsFaker.Generate();
        var parentTeam = _teamOfTeamsFaker.Generate();
        LocalDate start = new(2023, 1, 1);
        LocalDate? end = new(2023, 5, 1);
        MembershipDateRange dateRange = new(start, end);

        // Act
        var result = team.AddTeamMembership(parentTeam, dateRange, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        team.ParentMemberships.Count.Should().Be(1);
        team.ParentMemberships.First().SourceId.Should().Be(team.Id);
        team.ParentMemberships.First().TargetId.Should().Be(parentTeam.Id);
        team.ParentMemberships.First().DateRange.Start.Should().Be(start);
        team.ParentMemberships.First().DateRange.End.Should().Be(end);
    }

    [Fact]
    public void AddTeamToTeamMembership_WhenNoExistingMembershipsAndWithNullEnd_Success()
    {
        // Arrange
        var team = _teamOfTeamsFaker.Generate();
        var parentTeam = _teamOfTeamsFaker.Generate();
        LocalDate start = new(2023, 1, 1);
        LocalDate? end = null;
        MembershipDateRange dateRange = new(start, end);

        // Act
        var result = team.AddTeamMembership(parentTeam, dateRange, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        team.ParentMemberships.Count.Should().Be(1);
        team.ParentMemberships.First().SourceId.Should().Be(team.Id);
        team.ParentMemberships.First().TargetId.Should().Be(parentTeam.Id);
        team.ParentMemberships.First().DateRange.Start.Should().Be(start);
        team.ParentMemberships.First().DateRange.End.Should().BeNull();
    }

    [Fact]
    public void AddTeamToTeamMembership_WhenSourceInactive_Failure()
    {
        // Arrange
        var inactiveDate = _dateTimeProvider.Now.Minus(Duration.FromDays(10)).InUtc().LocalDateTime.Date;
        var team = _teamOfTeamsFaker.AsInactive(inactiveDate).Generate();
        var parentTeam = _teamOfTeamsFaker.Generate();
        LocalDate start = new(2023, 1, 1);
        LocalDate? end = null;
        MembershipDateRange dateRange = new(start, end);

        var expectedErrorMessage = $"Memberships can not be added to inactive teams. {team.Name} is inactive.";

        // Act
        var result = team.AddTeamMembership(parentTeam, dateRange, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(expectedErrorMessage);
        team.ParentMemberships.Count.Should().Be(0);
    }

    [Fact]
    public void AddTeamToTeamMembership_WhenTargetInactive_Failure()
    {
        // Arrange
        var team = _teamOfTeamsFaker.Generate();
        var inactiveDate = _dateTimeProvider.Now.Minus(Duration.FromDays(10)).InUtc().LocalDateTime.Date;
        var parentTeam = _teamOfTeamsFaker.AsInactive(inactiveDate).Generate();
        LocalDate start = new(2023, 1, 1);
        LocalDate? end = null;
        MembershipDateRange dateRange = new(start, end);

        var expectedErrorMessage = $"Memberships can not be added to inactive teams. {parentTeam.Name} is inactive.";

        // Act
        var result = team.AddTeamMembership(parentTeam, dateRange, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(expectedErrorMessage);
        team.ParentMemberships.Count.Should().Be(0);
    }

    [Fact]
    public void UpdateTeamToTeamMembership_WithValidDates_Success()
    {
        // Arrange
        var team = _teamOfTeamsFaker.Generate();
        var parentTeam = _teamOfTeamsFaker.Generate();
        LocalDate start = new(2023, 1, 1);
        LocalDate? end = new(2023, 5, 1);
        MembershipDateRange dateRange = new(start, end);
        var createresult = team.AddTeamMembership(parentTeam, dateRange, EventActor.System, _dateTimeProvider.Now);

        var membership = team.ParentMemberships.First();
        membership.SetPrivate(m => m.Id, Guid.NewGuid());
        membership.SetPrivate(m => m.Source, team);
        membership.SetPrivate(m => m.Target, parentTeam);

        LocalDate updatedStart = new(2023, 2, 1);
        LocalDate? updatedEnd = new(2023, 5, 10);
        MembershipDateRange updatedDateRange = new(updatedStart, updatedEnd);

        // Act
        var result = team.UpdateTeamMembership(membership.Id, updatedDateRange, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        team.ParentMemberships.Count.Should().Be(1);
        team.ParentMemberships.First().SourceId.Should().Be(team.Id);
        team.ParentMemberships.First().TargetId.Should().Be(parentTeam.Id);
        team.ParentMemberships.First().DateRange.Start.Should().Be(updatedStart);
        team.ParentMemberships.First().DateRange.End.Should().Be(updatedEnd);
    }

    [Fact]
    public void UpdateTeamToTeamMembership_WhenSourceIsInactive_Failure()
    {
        // Arrange
        var team = _teamOfTeamsFaker.Generate();
        var parentTeam = _teamOfTeamsFaker.Generate();
        LocalDate start = new(2023, 1, 1);
        LocalDate? end = new(2023, 5, 1);
        MembershipDateRange dateRange = new(start, end);
        var createresult = team.AddTeamMembership(parentTeam, dateRange, EventActor.System, _dateTimeProvider.Now);

        var membership = team.ParentMemberships.First();
        membership.SetPrivate(m => m.Id, Guid.NewGuid());
        membership.SetPrivate(m => m.Source, team);
        membership.SetPrivate(m => m.Target, parentTeam);

        LocalDate updatedStart = new(2023, 2, 1);
        LocalDate? updatedEnd = new(2023, 5, 10);
        MembershipDateRange updatedDateRange = new(updatedStart, updatedEnd);

        team.SetPrivate(m => m.IsActive, false);

        // Act
        var result = team.UpdateTeamMembership(membership.Id, updatedDateRange, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be($"Memberships can not be updated on inactive teams. {team.Name} is inactive.");
        team.ParentMemberships.Count.Should().Be(1);
        team.ParentMemberships.First().DateRange.Start.Should().Be(start);
        team.ParentMemberships.First().DateRange.End.Should().Be(end);
    }

    [Fact]
    public void UpdateTeamToTeamMembership_WhenTargetIsInactive_Failure()
    {
        // Arrange
        var team = _teamOfTeamsFaker.Generate();
        var parentTeam = _teamOfTeamsFaker.Generate();
        LocalDate start = new(2023, 1, 1);
        LocalDate? end = new(2023, 5, 1);
        MembershipDateRange dateRange = new(start, end);
        var createresult = team.AddTeamMembership(parentTeam, dateRange, EventActor.System, _dateTimeProvider.Now);

        var membership = team.ParentMemberships.First();
        membership.SetPrivate(m => m.Id, Guid.NewGuid());
        membership.SetPrivate(m => m.Source, team);
        membership.SetPrivate(m => m.Target, parentTeam);

        LocalDate updatedStart = new(2023, 2, 1);
        LocalDate? updatedEnd = new(2023, 5, 10);
        MembershipDateRange updatedDateRange = new(updatedStart, updatedEnd);

        parentTeam.SetPrivate(m => m.IsActive, false);

        // Act
        var result = team.UpdateTeamMembership(membership.Id, updatedDateRange, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be($"Memberships can not be updated on inactive teams. {parentTeam.Name} is inactive.");
        team.ParentMemberships.Count.Should().Be(1);
        team.ParentMemberships.First().DateRange.Start.Should().Be(start);
        team.ParentMemberships.First().DateRange.End.Should().Be(end);
    }

    [Fact]
    public void RemoveTeamToTeamMembership_WhenValid_Success()
    {
        // Arrange
        var team = _teamOfTeamsFaker.Generate();
        var parentTeam = _teamOfTeamsFaker.Generate();
        LocalDate start = new(2023, 1, 1);
        LocalDate? end = new(2023, 5, 1);
        MembershipDateRange dateRange = new(start, end);
        var createresult = team.AddTeamMembership(parentTeam, dateRange, EventActor.System, _dateTimeProvider.Now);

        var membership = team.ParentMemberships.First();
        membership.SetPrivate(m => m.Id, Guid.NewGuid());
        membership.SetPrivate(m => m.Source, team);
        membership.SetPrivate(m => m.Target, parentTeam);

        // Act
        var result = team.RemoveTeamMembership(membership.Id, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        team.ParentMemberships.Count.Should().Be(0);
    }

    [Fact]
    public void RemoveTeamToTeamMembership_WhenSourceIsInactive_Failure()
    {
        // Arrange
        var team = _teamOfTeamsFaker.Generate();
        var parentTeam = _teamOfTeamsFaker.Generate();
        LocalDate start = new(2023, 1, 1);
        LocalDate? end = new(2023, 5, 1);
        MembershipDateRange dateRange = new(start, end);
        var createresult = team.AddTeamMembership(parentTeam, dateRange, EventActor.System, _dateTimeProvider.Now);

        var membership = team.ParentMemberships.First();
        membership.SetPrivate(m => m.Id, Guid.NewGuid());
        membership.SetPrivate(m => m.Source, team);
        membership.SetPrivate(m => m.Target, parentTeam);

        team.SetPrivate(m => m.IsActive, false);

        // Act
        var result = team.RemoveTeamMembership(membership.Id, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be($"Memberships can not be removed from inactive teams. {team.Name} is inactive.");
        team.ParentMemberships.Count.Should().Be(1);
    }

    [Fact]
    public void RemoveTeamToTeamMembership_WhenTargetIsInactive_Failure()
    {
        // Arrange
        var team = _teamOfTeamsFaker.Generate();
        var parentTeam = _teamOfTeamsFaker.Generate();
        LocalDate start = new(2023, 1, 1);
        LocalDate? end = new(2023, 5, 1);
        MembershipDateRange dateRange = new(start, end);
        var createresult = team.AddTeamMembership(parentTeam, dateRange, EventActor.System, _dateTimeProvider.Now);

        var membership = team.ParentMemberships.First();
        membership.SetPrivate(m => m.Id, Guid.NewGuid());
        membership.SetPrivate(m => m.Source, team);
        membership.SetPrivate(m => m.Target, parentTeam);

        parentTeam.SetPrivate(m => m.IsActive, false);

        // Act
        var result = team.RemoveTeamMembership(membership.Id, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be($"Memberships can not be removed from inactive teams. {parentTeam.Name} is inactive.");
        team.ParentMemberships.Count.Should().Be(1);
    }


    #endregion Memberships

    #region Operating Models

    [Fact]
    public void Create_OpensTheFirstOperatingModelFromTheActiveDate()
    {
        // Arrange
        var fakeTeamOfTeams = _teamOfTeamsFaker.Generate();

        // Act
        var sut = TeamOfTeams.Create(fakeTeamOfTeams.Name, fakeTeamOfTeams.Code, fakeTeamOfTeams.Description, fakeTeamOfTeams.ActiveDate, "America/Chicago", EventActor.System, _dateTimeProvider.Now);

        // Assert
        var model = sut.OperatingModels.Should().ContainSingle().Subject;
        model.DateRange.Should().Be(new OperatingModelDateRange(fakeTeamOfTeams.ActiveDate, null));
        model.TimeZone.Should().Be("America/Chicago");
        model.IsCurrent.Should().BeTrue();
    }

    [Fact]
    public void Create_WithAnInvalidTimeZone_Throws()
    {
        // Arrange
        var fakeTeamOfTeams = _teamOfTeamsFaker.Generate();

        // Act
        Action action = () => TeamOfTeams.Create(fakeTeamOfTeams.Name, fakeTeamOfTeams.Code, fakeTeamOfTeams.Description, fakeTeamOfTeams.ActiveDate, "Not/AZone", EventActor.System, _dateTimeProvider.Now);

        // Assert
        action.Should().Throw<ArgumentException>().WithMessage("'Not/AZone' is not a valid IANA time zone.");
    }

    [Fact]
    public void Create_RaisesTheFirstOperatingModelAfterTheTeamOfTeams()
    {
        // Arrange
        var fakeTeamOfTeams = _teamOfTeamsFaker.Generate();

        // Act
        var sut = TeamOfTeams.Create(fakeTeamOfTeams.Name, fakeTeamOfTeams.Code, fakeTeamOfTeams.Description, fakeTeamOfTeams.ActiveDate, "America/Chicago", EventActor.System, _dateTimeProvider.Now);

        // Assert
        sut.DomainEvents.Should().BeEmpty();
        sut.SetPrivate(t => t.Key, 42);
        sut.ExecutePostPersistenceActions();
        sut.DomainEvents.Select(e => e.GetType()).Should().Equal(typeof(TeamCreatedEvent), typeof(TeamOfTeamsOperatingModelSetEvent));
        var raised = sut.DomainEvents.OfType<TeamOfTeamsOperatingModelSetEvent>().Single();
        raised.Key.Should().Be(42);
        raised.Period.Should().Be(new FlexibleDateRange(fakeTeamOfTeams.ActiveDate, null));
        raised.Settings.Should().Be(new TeamOfTeamsOperatingModelSettings("America/Chicago"));
        raised.SupersededPeriod.Should().BeNull();
    }

    [Fact]
    public void SetOperatingModel_ClosesTheCurrentModelTheDayBefore()
    {
        // Arrange
        var sut = _teamOfTeamsFaker.Generate();
        var date1 = new LocalDate(2023, 1, 1);
        var date2 = new LocalDate(2024, 1, 1);
        var first = sut.SetOperatingModel(date1, "UTC", EventActor.System, _dateTimeProvider.Now).Value;

        // Act
        var result = sut.SetOperatingModel(date2, "America/Chicago", EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        sut.OperatingModels.Should().HaveCount(2);
        first.DateRange.Should().Be(new OperatingModelDateRange(date1, date2.PlusDays(-1)));
        first.TimeZone.Should().Be("UTC", "a move keeps the old zone for the days before it");
        result.Value.DateRange.Should().Be(new OperatingModelDateRange(date2, null));
        result.Value.TimeZone.Should().Be("America/Chicago");
    }

    [Fact]
    public void SetOperatingModel_WhenACurrentModelExists_RaisesEventCarryingTheModelItEnded()
    {
        // Arrange
        var sut = _teamOfTeamsFaker.Generate();
        var date1 = new LocalDate(2023, 1, 1);
        var date2 = new LocalDate(2024, 1, 1);
        sut.SetOperatingModel(date1, "UTC", EventActor.System, _dateTimeProvider.Now);
        sut.ClearDomainEvents();

        // Act
        sut.SetOperatingModel(date2, "Europe/London", EventActor.System, _dateTimeProvider.Now);

        // Assert
        var raised = sut.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<TeamOfTeamsOperatingModelSetEvent>().Subject;
        raised.Id.Should().Be(sut.Id);
        raised.Key.Should().Be(sut.Key);
        raised.Period.Should().Be(new FlexibleDateRange(date2, null));
        raised.Settings.Should().Be(new TeamOfTeamsOperatingModelSettings("Europe/London"));
        raised.SupersededPeriod.Should().Be(new FlexibleDateRange(date1, date2.PlusDays(-1)));
    }

    [Fact]
    public void SetOperatingModel_OnTheCurrentStart_FailsAndRaisesNoEvent()
    {
        // Arrange
        var sut = _teamOfTeamsFaker.Generate();
        var date1 = new LocalDate(2023, 1, 1);
        var current = sut.SetOperatingModel(date1, "UTC", EventActor.System, _dateTimeProvider.Now).Value;
        sut.ClearDomainEvents();

        // Act
        var result = sut.SetOperatingModel(date1, "Europe/London", EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("New operating model start date must be after the current model's start date.");
        current.IsCurrent.Should().BeTrue();
        sut.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void SetOperatingModel_WithAnInvalidTimeZone_LeavesTheCurrentModelOpen()
    {
        // Arrange
        var sut = _teamOfTeamsFaker.Generate();
        var current = sut.SetOperatingModel(new LocalDate(2023, 1, 1), "UTC", EventActor.System, _dateTimeProvider.Now).Value;
        sut.ClearDomainEvents();

        // Act
        var result = sut.SetOperatingModel(new LocalDate(2024, 1, 1), "Not/AZone", EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        current.IsCurrent.Should().BeTrue();
        sut.OperatingModels.Should().ContainSingle();
        sut.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void CorrectOperatingModel_WhenChanged_CorrectsTheWholePeriodAndRaisesEventCarryingBothEnds()
    {
        // Arrange
        var sut = _teamOfTeamsFaker.Generate();
        var date1 = new LocalDate(2023, 1, 1);
        var date2 = new LocalDate(2024, 1, 1);
        var first = sut.SetOperatingModel(date1, "UTC", EventActor.System, _dateTimeProvider.Now).Value;
        sut.SetOperatingModel(date2, "UTC", EventActor.System, _dateTimeProvider.Now);
        first.SetPrivate(m => m.Id, Guid.NewGuid());
        sut.ClearDomainEvents();

        // Act
        var result = sut.CorrectOperatingModel(first.Id, "America/Denver", EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        first.TimeZone.Should().Be("America/Denver");
        first.DateRange.Should().Be(new OperatingModelDateRange(date1, date2.PlusDays(-1)));
        var raised = sut.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<TeamOfTeamsOperatingModelCorrectedEvent>().Subject;
        raised.Period.Should().Be(new FlexibleDateRange(date1, date2.PlusDays(-1)));
        raised.Settings.Should().Be(new TeamOfTeamsOperatingModelSettings("America/Denver"));
        raised.Previous.Should().Be(new TeamOfTeamsOperatingModelSettings("UTC"));
    }

    [Fact]
    public void CorrectOperatingModel_WhenNothingChanged_RaisesNoEvent()
    {
        // Arrange
        var sut = _teamOfTeamsFaker.Generate();
        var model = sut.SetOperatingModel(new LocalDate(2023, 1, 1), "UTC", EventActor.System, _dateTimeProvider.Now).Value;
        model.SetPrivate(m => m.Id, Guid.NewGuid());
        sut.ClearDomainEvents();

        // Act
        var result = sut.CorrectOperatingModel(model.Id, "UTC", EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        sut.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void CorrectOperatingModel_WithAnInvalidTimeZone_FailsAndChangesNothing()
    {
        // Arrange
        var sut = _teamOfTeamsFaker.Generate();
        var model = sut.SetOperatingModel(new LocalDate(2023, 1, 1), "UTC", EventActor.System, _dateTimeProvider.Now).Value;
        model.SetPrivate(m => m.Id, Guid.NewGuid());
        sut.ClearDomainEvents();

        // Act
        var result = sut.CorrectOperatingModel(model.Id, "Not/AZone", EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        model.TimeZone.Should().Be("UTC");
        sut.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void CorrectOperatingModel_WithAnUnknownModel_Fails()
    {
        // Arrange
        var sut = _teamOfTeamsFaker.Generate();
        sut.SetOperatingModel(new LocalDate(2023, 1, 1), "UTC", EventActor.System, _dateTimeProvider.Now);
        sut.ClearDomainEvents();

        // Act
        var result = sut.CorrectOperatingModel(Guid.NewGuid(), "Europe/London", EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        sut.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void RemoveOperatingModel_ReinstatesThePreviousModelAndRaisesEventCarryingIt()
    {
        // Arrange
        var sut = _teamOfTeamsFaker.Generate();
        var date1 = new LocalDate(2023, 1, 1);
        var date2 = new LocalDate(2024, 1, 1);
        var first = sut.SetOperatingModel(date1, "UTC", EventActor.System, _dateTimeProvider.Now).Value;
        var second = sut.SetOperatingModel(date2, "Europe/London", EventActor.System, _dateTimeProvider.Now).Value;
        second.SetPrivate(m => m.Id, Guid.NewGuid());
        sut.ClearDomainEvents();

        // Act
        var result = sut.RemoveOperatingModel(second.Id, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        sut.OperatingModels.Should().ContainSingle().Which.Should().BeSameAs(first);
        first.IsCurrent.Should().BeTrue();
        var raised = sut.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<TeamOfTeamsOperatingModelRemovedEvent>().Subject;
        raised.Period.Should().Be(new FlexibleDateRange(date2, null));
        raised.Settings.Should().Be(new TeamOfTeamsOperatingModelSettings("Europe/London"));
        raised.ReinstatedPeriod.Should().Be(new FlexibleDateRange(date1, null));
    }

    [Fact]
    public void RemoveOperatingModel_TheLastModel_FailsAndRaisesNoEvent()
    {
        // Arrange
        var sut = _teamOfTeamsFaker.Generate();
        var model = sut.SetOperatingModel(new LocalDate(2023, 1, 1), "UTC", EventActor.System, _dateTimeProvider.Now).Value;
        model.SetPrivate(m => m.Id, Guid.NewGuid());
        sut.ClearDomainEvents();

        // Act
        var result = sut.RemoveOperatingModel(model.Id, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Cannot remove the last operating model. At least one operating model must remain.");
        sut.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void RemoveOperatingModel_AHistoricalModel_Fails()
    {
        // Arrange
        var sut = _teamOfTeamsFaker.Generate();
        var first = sut.SetOperatingModel(new LocalDate(2023, 1, 1), "UTC", EventActor.System, _dateTimeProvider.Now).Value;
        first.SetPrivate(m => m.Id, Guid.NewGuid());
        var second = sut.SetOperatingModel(new LocalDate(2024, 1, 1), "Europe/London", EventActor.System, _dateTimeProvider.Now).Value;
        second.SetPrivate(m => m.Id, Guid.NewGuid());
        sut.ClearDomainEvents();

        // Act
        var result = sut.RemoveOperatingModel(first.Id, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        sut.OperatingModels.Should().HaveCount(2);
        sut.DomainEvents.Should().BeEmpty();
    }

    #endregion Operating Models
}
