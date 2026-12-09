using Wayd.Common.Domain.Enums.Organization;
using Wayd.Common.Domain.Events.Organization;
using Wayd.Common.Domain.Models.Organizations;
using Wayd.Common.Domain.Tests.Data;
using Wayd.Common.Models;
using Wayd.Organization.Domain.Models;
using Wayd.Organization.Domain.Tests.Data;
using Wayd.Tests.Shared;
using Wayd.Tests.Shared.Extensions;
using NodaTime;
using Wayd.Common.Domain.Events;

namespace Wayd.Organization.Domain.Tests.Sut.Models;

public class TeamTests
{
    private readonly TestingDateTimeProvider _dateTimeProvider;
    private readonly TeamFaker _teamFaker;
    private readonly TeamOfTeamsFaker _teamOfTeamsFaker;
    private readonly TeamOperatingModelFaker _operatingModelFaker;
    private readonly EmployeeFaker _employeeFaker;

    public TeamTests()
    {
        _dateTimeProvider = new(new DateTime(2025, 04, 01, 11, 0, 0));
        _teamFaker = new();
        _teamOfTeamsFaker = new();
        _operatingModelFaker = new TeamOperatingModelFaker();
        _employeeFaker = new();
    }

    #region Create

    [Fact]
    public void Create_WhenValid_Success()
    {
        // Arrange
        var fakeTeam = _teamFaker.Generate();
        var methodology = Methodology.Scrum;
        var sizingMethod = SizingMethod.StoryPoints;

        // Act
        var sut = Team.Create(fakeTeam.Name, fakeTeam.Code, fakeTeam.Description, fakeTeam.ActiveDate, methodology, sizingMethod, "UTC", 1, WorkingWeek.MondayToFriday, EventActor.System, _dateTimeProvider.Now);

        // Assert
        sut.Type.Should().Be(TeamType.Team);
        sut.Code.Should().Be(fakeTeam.Code);
        sut.Name.Should().Be(fakeTeam.Name);
        sut.Description.Should().Be(fakeTeam.Description);
        sut.IsActive.Should().BeTrue();
        sut.ParentMemberships.Should().BeEmpty();

        // Verify initial operating model was created
        sut.OperatingModels.Should().HaveCount(1);
        var operatingModel = sut.OperatingModels.First();
        operatingModel.DateRange.Start.Should().Be(fakeTeam.ActiveDate);
        operatingModel.DateRange.End.Should().BeNull();
        operatingModel.Methodology.Should().Be(methodology);
        operatingModel.SizingMethod.Should().Be(sizingMethod);
        operatingModel.IsCurrent.Should().BeTrue();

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
        createdEvent.Type.Should().Be(TeamType.Team);
        createdEvent.ActiveDate.Should().Be(sut.ActiveDate);
        createdEvent.InactiveDate.Should().BeNull();
        createdEvent.IsActive.Should().BeTrue();
    }

    [Fact]
    public void Create_ThenDeactivatedBeforeTheFirstSave_RecordsTheTeamAsCreated()
    {
        // Arrange — what the team import does for an already-retired row: create the team active, the
        // only way the domain allows, then deactivate it, all before one save
        var fakeTeam = _teamFaker.Generate();
        var sut = Team.Create(fakeTeam.Name, fakeTeam.Code, fakeTeam.Description, fakeTeam.ActiveDate, Methodology.Kanban, SizingMethod.Count, "UTC", 1, WorkingWeek.MondayToFriday, EventActor.System, _dateTimeProvider.Now);
        var inactiveDate = fakeTeam.ActiveDate.PlusDays(30);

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
        // Arrange — a new team has no Key until the save assigns one
        var fakeTeam = _teamFaker.Generate();
        var sut = Team.Create(fakeTeam.Name, fakeTeam.Code, fakeTeam.Description, fakeTeam.ActiveDate, Methodology.Kanban, SizingMethod.Count, "UTC", 1, WorkingWeek.MondayToFriday, EventActor.System, _dateTimeProvider.Now);
        var inactiveDate = fakeTeam.ActiveDate.PlusDays(30);

        // Act
        sut.Deactivate(TeamDeactivatableArgs.Create(inactiveDate, EventActor.System, _dateTimeProvider.Now));

        // Assert
        sut.DomainEvents.Should().BeEmpty();
        sut.PostPersistenceActions.Should().HaveCount(3);
    }

    [Fact]
    public void Deactivate_OnASavedTeam_RaisesEventWithKeyAndCode()
    {
        // Arrange
        var team = _teamFaker.Generate();
        var inactiveDate = team.ActiveDate.PlusDays(30);

        // Act
        team.Deactivate(TeamDeactivatableArgs.Create(inactiveDate, EventActor.System, _dateTimeProvider.Now));

        // Assert
        var raised = team.DomainEvents.OfType<TeamDeactivatedEvent>().Should().ContainSingle().Subject;
        raised.Id.Should().Be(team.Id);
        raised.Key.Should().Be(team.Key);
        raised.Code.Should().Be(team.Code);
        raised.InactiveDate.Should().Be(inactiveDate);
    }

    [Fact]
    public void Create_WithNullName_Throws()
    {
        // Arrange
        var fakeTeam = _teamFaker.Generate();
        string? name = null;

        // Act
        Action action = () => Team.Create(name!, fakeTeam.Code, fakeTeam.Description, fakeTeam.ActiveDate, Methodology.Kanban, SizingMethod.Count, "UTC", 1, WorkingWeek.MondayToFriday, EventActor.System, _dateTimeProvider.Now);

        // Assert
        action.Should().Throw<ArgumentException>().WithMessage("Value cannot be null. (Parameter 'Name')");
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Create_WithInvalidName_Throws(string name)
    {
        // Arrange
        var fakeTeam = _teamFaker.Generate();

        // Act
        Action action = () => Team.Create(name!, fakeTeam.Code, fakeTeam.Description, fakeTeam.ActiveDate, Methodology.Kanban, SizingMethod.Count, "UTC", 1, WorkingWeek.MondayToFriday, EventActor.System, _dateTimeProvider.Now);

        // Assert
        action.Should().Throw<ArgumentException>().WithMessage("Required input Name was empty. (Parameter 'Name')");
    }

    [Fact]
    public void Create_WithNullCode_Throws()
    {
        // Arrange
        var fakeTeam = _teamFaker.Generate();
        TeamCode code = null!;

        // Act
        Action action = () => Team.Create(fakeTeam.Name, code, fakeTeam.Description, fakeTeam.ActiveDate, Methodology.Kanban, SizingMethod.Count, "UTC", 1, WorkingWeek.MondayToFriday, EventActor.System, _dateTimeProvider.Now);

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
        var fakeTeam = _teamFaker.Generate();

        // Act
        var sut = Team.Create(fakeTeam.Name, fakeTeam.Code, description, fakeTeam.ActiveDate, Methodology.Kanban, SizingMethod.Count, "UTC", 1, WorkingWeek.MondayToFriday, EventActor.System, _dateTimeProvider.Now);

        // Assert
        sut.Description.Should().BeNull();
        sut.OperatingModels.Should().HaveCount(1);
    }

    #endregion Create


    #region Update

    [Fact]
    public void UpdateDetails_WhenValid_Success()
    {
        // Arrange
        var team = _teamFaker.Generate();

        var name = "New Team Name ";
        var code = new TeamCode("NEWTEST");
        var description = "New Description ";

        // Act
        team.UpdateDetails(name, code, description, EventActor.System, _dateTimeProvider.Now);

        // Assert
        team.Type.Should().Be(TeamType.Team);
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
        var team = _teamFaker.Generate();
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
        var team = _teamFaker.Generate();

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
        var team = _teamFaker.Generate();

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
        var team = _teamFaker.Generate();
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
        var team = _teamFaker.Generate();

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
        var team = _teamFaker.Generate();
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
        var team = _teamFaker.AsInactive(inactiveDate).Generate();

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
        var team = _teamFaker.Generate();
        var inactiveDate = team.ActiveDate.PlusDays(30);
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
        var team = _teamFaker.AsInactive(inactiveDate).Generate();
        var args = TeamDeactivatableArgs.Create(inactiveDate, EventActor.System, _dateTimeProvider.Now);

        // Act
        var result = team.Deactivate(args);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("The team is already inactive.");
        team.IsActive.Should().BeFalse();
        team.InactiveDate.Should().NotBeNull();
        team.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Deactivate_WhenActiveAndAsOfDateBeforeActiveDate_Failure()
    {
        // Arrange
        var team = _teamFaker.Generate();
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
    public void Deactivate_WhenActiveAndHasActiveMemberships_Failure()
    {
        // Arrange
        var team = _teamFaker.Generate();
        var teamOfTeams = _teamOfTeamsFaker.Generate();
        LocalDate start = team.ActiveDate.PlusDays(5);
        MembershipDateRange dateRange = new(start, null);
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
    public void Deactivate_WhenActiveAndAsOfDateBeforeLatestMembershipEnd_Failure()
    {
        // Arrange
        var team = _teamFaker.Generate();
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
    public void Deactivate_WhenActiveAndAsOfDateOnLatestMembershipEnd_Success()
    {
        // Arrange
        var team = _teamFaker.Generate();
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
    public void Deactivate_WhenActiveAndAsOfDateAfterLatestMembershipEnd_Success()
    {
        // Arrange
        var team = _teamFaker.Generate();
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

    #endregion IActivatable


    #region Memberships

    [Fact]
    public void AddTeamToTeamMembership_WhenNoExistingMemberships_Success()
    {
        // Arrange
        var team = _teamFaker.Generate();
        var teamOfTeams = _teamOfTeamsFaker.Generate();
        LocalDate start = team.ActiveDate.PlusDays(10);
        LocalDate? end = start.PlusDays(100);
        MembershipDateRange dateRange = new(start, end);

        // Act
        var result = team.AddTeamMembership(teamOfTeams, dateRange, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        team.ParentMemberships.Count.Should().Be(1);
        team.ParentMemberships.First().SourceId.Should().Be(team.Id);
        team.ParentMemberships.First().TargetId.Should().Be(teamOfTeams.Id);
        team.ParentMemberships.First().DateRange.Start.Should().Be(start);
        team.ParentMemberships.First().DateRange.End.Should().Be(end);
    }

    [Fact]
    public void AddTeamToTeamMembership_WhenNoExistingMembershipsAndWithNullEnd_Success()
    {
        // Arrange
        var team = _teamFaker.Generate();
        var teamOfTeams = _teamOfTeamsFaker.Generate();
        LocalDate start = team.ActiveDate.PlusDays(10);
        LocalDate? end = null;
        MembershipDateRange dateRange = new(start, end);

        // Act
        var result = team.AddTeamMembership(teamOfTeams, dateRange, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        team.ParentMemberships.Count.Should().Be(1);
        team.ParentMemberships.First().SourceId.Should().Be(team.Id);
        team.ParentMemberships.First().TargetId.Should().Be(teamOfTeams.Id);
        team.ParentMemberships.First().DateRange.Start.Should().Be(start);
        team.ParentMemberships.First().DateRange.End.Should().BeNull();
    }

    [Fact]
    public void AddTeamToTeamMembership_WhenSourceInactive_Failure()
    {
        // Arrange
        var activeDate = new LocalDate(2022, 1, 1);
        var inactiveDate = new LocalDate(2022, 12, 1);
        var team = _teamFaker
            .WithActiveDate(activeDate)
            .AsInactive(inactiveDate)
            .Generate();
        var teamOfTeams = _teamOfTeamsFaker.Generate();
        LocalDate start = new(2023, 1, 1);
        LocalDate? end = null;
        MembershipDateRange dateRange = new(start, end);

        var expectedErrorMessage = $"Memberships can not be added to inactive teams. {team.Name} is inactive.";

        // Act
        var result = team.AddTeamMembership(teamOfTeams, dateRange, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(expectedErrorMessage);
        team.ParentMemberships.Count.Should().Be(0);
    }

    [Fact]
    public void AddTeamToTeamMembership_WhenTargetInactive_Failure()
    {
        // Arrange
        var team = _teamFaker.Generate();
        var inactiveDate = _dateTimeProvider.Now.Minus(Duration.FromDays(10)).InUtc().LocalDateTime.Date;
        var teamOfTeams = _teamOfTeamsFaker.AsInactive(inactiveDate).Generate();
        LocalDate start = team.ActiveDate.PlusDays(10);
        LocalDate? end = null;
        MembershipDateRange dateRange = new(start, end);

        var expectedErrorMessage = $"Memberships can not be added to inactive teams. {teamOfTeams.Name} is inactive.";

        // Act
        var result = team.AddTeamMembership(teamOfTeams, dateRange, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(expectedErrorMessage);
        team.ParentMemberships.Count.Should().Be(0);
    }

    [Fact]
    public void UpdateTeamToTeamMembership_WithValidDates_Success()
    {
        // Arrange
        var team = _teamFaker.Generate();
        var teamOfTeams = _teamOfTeamsFaker.Generate();
        LocalDate start = team.ActiveDate.PlusDays(10);
        LocalDate end = start.PlusDays(100);
        MembershipDateRange dateRange = new(start, end);
        var createresult = team.AddTeamMembership(teamOfTeams, dateRange, EventActor.System, _dateTimeProvider.Now);

        var membership = team.ParentMemberships.First();
        membership.SetPrivate(m => m.Id, Guid.NewGuid());
        membership.SetPrivate(m => m.Source, team);
        membership.SetPrivate(m => m.Target, teamOfTeams);

        LocalDate updatedStart = start.PlusMonths(1);
        LocalDate? updatedEnd = end.PlusMonths(1);
        MembershipDateRange updatedDateRange = new(updatedStart, updatedEnd);

        // Act
        var result = team.UpdateTeamMembership(membership.Id, updatedDateRange, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        team.ParentMemberships.Count.Should().Be(1);
        team.ParentMemberships.First().SourceId.Should().Be(team.Id);
        team.ParentMemberships.First().TargetId.Should().Be(teamOfTeams.Id);
        team.ParentMemberships.First().DateRange.Start.Should().Be(updatedStart);
        team.ParentMemberships.First().DateRange.End.Should().Be(updatedEnd);
    }

    [Fact]
    public void UpdateTeamToTeamMembership_WhenSourceIsInactive_Failure()
    {
        // Arrange
        var team = _teamFaker.Generate();
        var teamOfTeams = _teamOfTeamsFaker.Generate();
        LocalDate start = team.ActiveDate.PlusDays(10);
        LocalDate end = start.PlusDays(100);
        MembershipDateRange dateRange = new(start, end);
        var createresult = team.AddTeamMembership(teamOfTeams, dateRange, EventActor.System, _dateTimeProvider.Now);

        var membership = team.ParentMemberships.First();
        membership.SetPrivate(m => m.Id, Guid.NewGuid());
        membership.SetPrivate(m => m.Source, team);
        membership.SetPrivate(m => m.Target, teamOfTeams);

        LocalDate updatedStart = start.PlusMonths(1);
        LocalDate? updatedEnd = end.PlusMonths(1);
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
        var team = _teamFaker.Generate();
        var teamOfTeams = _teamOfTeamsFaker.Generate();
        LocalDate start = team.ActiveDate.PlusDays(10);
        LocalDate end = start.PlusDays(100);
        MembershipDateRange dateRange = new(start, end);
        var createresult = team.AddTeamMembership(teamOfTeams, dateRange, EventActor.System, _dateTimeProvider.Now);

        var membership = team.ParentMemberships.First();
        membership.SetPrivate(m => m.Id, Guid.NewGuid());
        membership.SetPrivate(m => m.Source, team);
        membership.SetPrivate(m => m.Target, teamOfTeams);

        LocalDate updatedStart = start.PlusMonths(1);
        LocalDate? updatedEnd = end.PlusMonths(1);
        MembershipDateRange updatedDateRange = new(updatedStart, updatedEnd);

        teamOfTeams.SetPrivate(m => m.IsActive, false);

        // Act
        var result = team.UpdateTeamMembership(membership.Id, updatedDateRange, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be($"Memberships can not be updated on inactive teams. {teamOfTeams.Name} is inactive.");
        team.ParentMemberships.Count.Should().Be(1);
        team.ParentMemberships.First().DateRange.Start.Should().Be(start);
        team.ParentMemberships.First().DateRange.End.Should().Be(end);
    }

    [Fact]
    public void RemoveTeamToTeamMembership_WhenValid_Success()
    {
        // Arrange
        var team = _teamFaker.Generate();
        var teamOfTeams = _teamOfTeamsFaker.Generate();
        LocalDate start = team.ActiveDate.PlusDays(10);
        LocalDate end = start.PlusDays(100);
        MembershipDateRange dateRange = new(start, end);
        var createresult = team.AddTeamMembership(teamOfTeams, dateRange, EventActor.System, _dateTimeProvider.Now);

        var membership = team.ParentMemberships.First();
        membership.SetPrivate(m => m.Id, Guid.NewGuid());
        membership.SetPrivate(m => m.Source, team);
        membership.SetPrivate(m => m.Target, teamOfTeams);

        // Act
        var result = team.RemoveTeamMembership(membership.Id, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        team.ParentMemberships.Count.Should().Be(0);
    }

    [Fact]
    public void RemoveTeamMembership_WhenTheMembershipIsUnknown_Failure()
    {
        // Arrange
        var team = _teamFaker.Generate();
        var unknownMembershipId = Guid.NewGuid();

        // Act
        var result = team.RemoveTeamMembership(unknownMembershipId, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be($"Membership {unknownMembershipId} was not found on this team.");
        team.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void UpdateTeamMembership_WhenTheMembershipIsUnknown_Failure()
    {
        // Arrange
        var team = _teamFaker.Generate();
        var unknownMembershipId = Guid.NewGuid();
        MembershipDateRange dateRange = new(team.ActiveDate.PlusDays(10), null);

        // Act
        var result = team.UpdateTeamMembership(unknownMembershipId, dateRange, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be($"Membership {unknownMembershipId} was not found on this team.");
        team.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void RemoveTeamToTeamMembership_WhenSourceIsInactive_Failure()
    {
        // Arrange
        var team = _teamFaker.Generate();
        var teamOfTeams = _teamOfTeamsFaker.Generate();
        LocalDate start = team.ActiveDate.PlusDays(10);
        LocalDate end = start.PlusDays(100);
        MembershipDateRange dateRange = new(start, end);
        var createresult = team.AddTeamMembership(teamOfTeams, dateRange, EventActor.System, _dateTimeProvider.Now);

        var membership = team.ParentMemberships.First();
        membership.SetPrivate(m => m.Id, Guid.NewGuid());
        membership.SetPrivate(m => m.Source, team);
        membership.SetPrivate(m => m.Target, teamOfTeams);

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
        var team = _teamFaker.Generate();
        var teamOfTeams = _teamOfTeamsFaker.Generate();
        LocalDate start = team.ActiveDate.PlusDays(10);
        LocalDate end = start.PlusDays(100);
        MembershipDateRange dateRange = new(start, end);
        var createresult = team.AddTeamMembership(teamOfTeams, dateRange, EventActor.System, _dateTimeProvider.Now);

        var membership = team.ParentMemberships.First();
        membership.SetPrivate(m => m.Id, Guid.NewGuid());
        membership.SetPrivate(m => m.Source, team);
        membership.SetPrivate(m => m.Target, teamOfTeams);

        teamOfTeams.SetPrivate(m => m.IsActive, false);

        // Act
        var result = team.RemoveTeamMembership(membership.Id, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be($"Memberships can not be removed from inactive teams. {teamOfTeams.Name} is inactive.");
        team.ParentMemberships.Count.Should().Be(1);
    }

    [Fact]
    public void AddTeamMembership_RaisesEventNamingTheParent()
    {
        // Arrange
        var team = _teamFaker.Generate();
        var teamOfTeams = _teamOfTeamsFaker.Generate();
        var start = team.ActiveDate.PlusDays(10);

        // Act
        team.AddTeamMembership(teamOfTeams, new MembershipDateRange(start, null), EventActor.System, _dateTimeProvider.Now);

        // Assert
        var raised = team.DomainEvents.OfType<TeamMembershipAddedEvent>().Should().ContainSingle().Subject;
        raised.Id.Should().Be(team.Id);
        raised.Key.Should().Be(team.Key);
        raised.ParentTeamId.Should().Be(teamOfTeams.Id);
        raised.DateRange.Should().Be(new FlexibleDateRange(start, null));
        raised.RelatedAggregates.Should().Equal(new AggregateReference("Team", teamOfTeams.Id));
    }

    [Fact]
    public void AddTeamMembership_WhenItFails_RaisesNoEvent()
    {
        // Arrange
        var team = _teamFaker.Generate();
        var teamOfTeams = _teamOfTeamsFaker.Generate();
        var dateRange = new MembershipDateRange(team.ActiveDate.PlusDays(10), null);
        team.AddTeamMembership(teamOfTeams, dateRange, EventActor.System, _dateTimeProvider.Now);
        team.ClearDomainEvents();

        // Act
        var result = team.AddTeamMembership(teamOfTeams, dateRange, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        team.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void UpdateTeamMembership_WhenDatesChange_RaisesEventCarryingBothEnds()
    {
        // Arrange
        var team = _teamFaker.Generate();
        var teamOfTeams = _teamOfTeamsFaker.Generate();
        var start = team.ActiveDate.PlusDays(10);
        var end = start.PlusDays(100);
        var membership = team.AddTeamMembership(teamOfTeams, new MembershipDateRange(start, null), EventActor.System, _dateTimeProvider.Now).Value;
        membership.SetPrivate(m => m.Id, Guid.NewGuid());
        team.ClearDomainEvents();

        // Act
        team.UpdateTeamMembership(membership.Id, new MembershipDateRange(start, end), EventActor.System, _dateTimeProvider.Now);

        // Assert
        var raised = team.DomainEvents.OfType<TeamMembershipDatesChangedEvent>().Should().ContainSingle().Subject;
        raised.ParentTeamId.Should().Be(teamOfTeams.Id);
        raised.DateRange.Should().Be(new FlexibleDateRange(start, end));
        raised.PreviousDateRange.Should().Be(new FlexibleDateRange(start, null));
        raised.RelatedAggregates.Should().Equal(new AggregateReference("Team", teamOfTeams.Id));
    }

    [Fact]
    public void UpdateTeamMembership_WhenDatesAreUnchanged_RaisesNoEvent()
    {
        // Arrange
        var team = _teamFaker.Generate();
        var teamOfTeams = _teamOfTeamsFaker.Generate();
        var start = team.ActiveDate.PlusDays(10);
        var membership = team.AddTeamMembership(teamOfTeams, new MembershipDateRange(start, null), EventActor.System, _dateTimeProvider.Now).Value;
        membership.SetPrivate(m => m.Id, Guid.NewGuid());
        team.ClearDomainEvents();

        // Act
        var result = team.UpdateTeamMembership(membership.Id, new MembershipDateRange(start, null), EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        team.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void RemoveTeamMembership_RaisesEventCarryingTheRemovedDates()
    {
        // Arrange
        var team = _teamFaker.Generate();
        var teamOfTeams = _teamOfTeamsFaker.Generate();
        var start = team.ActiveDate.PlusDays(10);
        var end = start.PlusDays(100);
        var membership = team.AddTeamMembership(teamOfTeams, new MembershipDateRange(start, end), EventActor.System, _dateTimeProvider.Now).Value;
        membership.SetPrivate(m => m.Id, Guid.NewGuid());
        team.ClearDomainEvents();

        // Act
        team.RemoveTeamMembership(membership.Id, EventActor.System, _dateTimeProvider.Now);

        // Assert
        var raised = team.DomainEvents.OfType<TeamMembershipRemovedEvent>().Should().ContainSingle().Subject;
        raised.ParentTeamId.Should().Be(teamOfTeams.Id);
        raised.DateRange.Should().Be(new FlexibleDateRange(start, end));
        raised.RelatedAggregates.Should().Equal(new AggregateReference("Team", teamOfTeams.Id));
    }

    #endregion Memberships


    #region Members

    [Fact]
    public void AddMember_WhenNotYetAMember_RaisesAddedWithEveryRole()
    {
        // Arrange
        var team = _teamFaker.Generate();
        var employee = _employeeFaker.Generate();
        Guid[] roleIds = [Guid.NewGuid(), Guid.NewGuid()];

        // Act
        var result = team.AddMember(employee, roleIds, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var raised = team.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<TeamMemberAddedEvent>().Subject;
        raised.Id.Should().Be(team.Id);
        raised.Key.Should().Be(team.Key);
        raised.EmployeeId.Should().Be(employee.Id);
        raised.RoleIds.Should().BeEquivalentTo(roleIds);
    }

    [Fact]
    public void AddMember_WhenAlreadyAMemberInAnotherRole_RaisesRolesChanged()
    {
        // Arrange
        var team = _teamFaker.Generate();
        var employee = _employeeFaker.Generate();
        var existingRoleId = Guid.NewGuid();
        var newRoleId = Guid.NewGuid();
        team.AddMember(employee, [existingRoleId], EventActor.System, _dateTimeProvider.Now);
        team.ClearDomainEvents();

        // Act
        team.AddMember(employee, [newRoleId], EventActor.System, _dateTimeProvider.Now);

        // Assert
        var raised = team.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<TeamMemberRolesChangedEvent>().Subject;
        raised.EmployeeId.Should().Be(employee.Id);
        raised.AddedRoleIds.Should().Equal(newRoleId);
        raised.RemovedRoleIds.Should().BeEmpty();
        raised.RoleIds.Should().BeEquivalentTo([existingRoleId, newRoleId]);
    }

    [Fact]
    public void AddMember_WhenItFails_RaisesNoEvent()
    {
        // Arrange
        var team = _teamFaker.Generate();
        var employee = _employeeFaker.Generate();
        var roleId = Guid.NewGuid();
        team.AddMember(employee, [roleId], EventActor.System, _dateTimeProvider.Now);
        team.ClearDomainEvents();

        // Act
        var result = team.AddMember(employee, [roleId], EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        team.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void AddMember_WithARoleRepeated_AddsItOnce()
    {
        // Arrange
        var team = _teamFaker.Generate();
        var employee = _employeeFaker.Generate();
        var roleId = Guid.NewGuid();

        // Act
        var result = team.AddMember(employee, [roleId, roleId], EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        team.Members.Should().ContainSingle(m => m.EmployeeId == employee.Id && m.RoleId == roleId);
        team.DomainEvents.OfType<TeamMemberAddedEvent>().Should().ContainSingle().Which.RoleIds.Should().Equal(roleId);
    }

    [Fact]
    public void AddMember_WithNoRoles_FailsAndRaisesNoEvent()
    {
        // Arrange
        var team = _teamFaker.Generate();
        var employee = _employeeFaker.Generate();

        // Act
        var result = team.AddMember(employee, [], EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("At least one role must be specified.");
        team.Members.Should().BeEmpty();
        team.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void AddMember_BeforeTheFirstSave_WaitsForTheKey()
    {
        // Arrange
        var fakeTeam = _teamFaker.Generate();
        var team = Team.Create(fakeTeam.Name, fakeTeam.Code, fakeTeam.Description, fakeTeam.ActiveDate, Methodology.Kanban, SizingMethod.Count, "UTC", 1, WorkingWeek.MondayToFriday, EventActor.System, _dateTimeProvider.Now);
        var employee = _employeeFaker.Generate();

        // Act
        team.AddMember(employee, [Guid.NewGuid()], EventActor.System, _dateTimeProvider.Now);

        // Assert
        team.DomainEvents.Should().BeEmpty();
        team.SetPrivate(t => t.Key, 42);
        team.ExecutePostPersistenceActions();
        team.DomainEvents.OfType<TeamMemberAddedEvent>().Should().ContainSingle().Which.Key.Should().Be(42);
    }

    [Fact]
    public void UpdateMemberRoles_WhenRolesChange_RaisesRolesChangedCarryingBothEnds()
    {
        // Arrange
        var team = _teamFaker.Generate();
        var employee = _employeeFaker.Generate();
        var keptRoleId = Guid.NewGuid();
        var droppedRoleId = Guid.NewGuid();
        var addedRoleId = Guid.NewGuid();
        team.AddMember(employee, [keptRoleId, droppedRoleId], EventActor.System, _dateTimeProvider.Now);
        team.ClearDomainEvents();

        // Act
        var result = team.UpdateMemberRoles(employee, [keptRoleId, addedRoleId], EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var raised = team.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<TeamMemberRolesChangedEvent>().Subject;
        raised.AddedRoleIds.Should().Equal(addedRoleId);
        raised.RemovedRoleIds.Should().Equal(droppedRoleId);
        raised.RoleIds.Should().BeEquivalentTo([keptRoleId, addedRoleId]);
    }

    [Fact]
    public void UpdateMemberRoles_WhenRolesAreUnchanged_RaisesNoEvent()
    {
        // Arrange
        var team = _teamFaker.Generate();
        var employee = _employeeFaker.Generate();
        Guid[] roleIds = [Guid.NewGuid(), Guid.NewGuid()];
        team.AddMember(employee, roleIds, EventActor.System, _dateTimeProvider.Now);
        team.ClearDomainEvents();

        // Act
        var result = team.UpdateMemberRoles(employee, [roleIds[1], roleIds[0]], EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        team.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void RemoveMember_RaisesRemovedWithTheRolesHeld()
    {
        // Arrange
        var team = _teamFaker.Generate();
        var employee = _employeeFaker.Generate();
        Guid[] roleIds = [Guid.NewGuid(), Guid.NewGuid()];
        team.AddMember(employee, roleIds, EventActor.System, _dateTimeProvider.Now);
        team.ClearDomainEvents();

        // Act
        var result = team.RemoveMember(employee.Id, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var raised = team.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<TeamMemberRemovedEvent>().Subject;
        raised.EmployeeId.Should().Be(employee.Id);
        raised.RoleIds.Should().BeEquivalentTo(roleIds);
    }

    [Fact]
    public void RemoveMember_WhenNotAMember_RaisesNoEvent()
    {
        // Arrange
        var team = _teamFaker.Generate();

        // Act
        var result = team.RemoveMember(Guid.NewGuid(), EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        team.DomainEvents.Should().BeEmpty();
    }

    #endregion Members


    #region OperatingModels

    [Fact]
    public void SetOperatingModel_WhenCurrentModelExists_ClosesCurrentAndCreatesNew()
    {
        // Arrange
        var teamActiveDate = LocalDate.FromDateTime(_dateTimeProvider.Now.ToDateTimeUtc());
        var secondStartDate = teamActiveDate.PlusMonths(6);
        var methodology1 = Methodology.Scrum;
        var methodology2 = Methodology.Kanban;
        var sizingMethod1 = SizingMethod.StoryPoints;
        var sizingMethod2 = SizingMethod.Count;

        var operatingModelFaker = _operatingModelFaker
            .WithMethodology(methodology1)
            .WithSizingMethod(sizingMethod1);

        var team = _teamFaker.WithOperatingModel(operatingModelFaker, teamActiveDate).Generate();

        // Act - Create second operating model
        var setResult = team.SetOperatingModel(secondStartDate, methodology2, sizingMethod2, "UTC", 1, WorkingWeek.MondayToFriday, null, null, EventActor.System, _dateTimeProvider.Now);

        // Assert
        setResult.IsSuccess.Should().BeTrue();
        team.OperatingModels.Should().HaveCount(2);

        // First model should be closed
        var firstModel = team.OperatingModels.OrderBy(m => m.DateRange.Start).First();
        firstModel.IsCurrent.Should().BeFalse();
        firstModel.DateRange.Start.Should().Be(teamActiveDate);
        firstModel.DateRange.End.Should().Be(secondStartDate.PlusDays(-1));
        firstModel.Methodology.Should().Be(methodology1);
        firstModel.SizingMethod.Should().Be(sizingMethod1);

        // Second model should be current
        var secondModel = team.OperatingModels.OrderBy(m => m.DateRange.Start).Last();
        secondModel.IsCurrent.Should().BeTrue();
        secondModel.DateRange.Start.Should().Be(secondStartDate);
        secondModel.DateRange.End.Should().BeNull();
        secondModel.Methodology.Should().Be(methodology2);
        secondModel.SizingMethod.Should().Be(sizingMethod2);
    }

    [Fact]
    public void SetOperatingModel_WithStartDateBeforeCurrentStart_ReturnsFailure()
    {
        // Arrange
        var operatingModelFaker = _operatingModelFaker
            .WithMethodology(Methodology.Kanban)
            .WithSizingMethod(SizingMethod.Count);

        var team = _teamFaker.WithOperatingModel(operatingModelFaker).Generate();

        var secondStartDate = team.ActiveDate.PlusMonths(-1); // Before first

        // Act - Try to create second operating model with earlier start date
        var result = team.SetOperatingModel(secondStartDate, Methodology.Scrum, SizingMethod.Count, "UTC", 1, WorkingWeek.MondayToFriday, null, null, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("New operating model start date must be after the current model's start date.");
        team.OperatingModels.Should().HaveCount(1); // Only the initial model should exist
    }

    [Fact]
    public void SetOperatingModel_WithMultipleModelsOverTime_Success()
    {
        // Arrange
        var date1 = LocalDate.FromDateTime(_dateTimeProvider.Now.ToDateTimeUtc());
        var date2 = date1.PlusMonths(6);
        var date3 = date2.PlusMonths(4);
        var methodology1 = Methodology.Kanban;
        var methodology2 = Methodology.Scrum;
        var methodology3 = Methodology.Scrum;
        var sizingMethod1 = SizingMethod.Count;
        var sizingMethod2 = SizingMethod.Count;
        var sizingMethod3 = SizingMethod.StoryPoints;

        var operatingModelFaker = _operatingModelFaker
            .WithMethodology(methodology1)
            .WithSizingMethod(sizingMethod1);

        var team = _teamFaker.WithOperatingModel(operatingModelFaker, date1).Generate();

        // Act - Create additional operating models over time
        var result2 = team.SetOperatingModel(date2, methodology2, sizingMethod2, "UTC", 1, WorkingWeek.MondayToFriday, null, null, EventActor.System, _dateTimeProvider.Now);
        var result3 = team.SetOperatingModel(date3, methodology3, sizingMethod3, "UTC", 1, WorkingWeek.MondayToFriday, null, null, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result2.IsSuccess.Should().BeTrue();
        result3.IsSuccess.Should().BeTrue();
        team.OperatingModels.Should().HaveCount(3);

        // All but the last should be closed
        var models = team.OperatingModels.OrderBy(m => m.DateRange.Start).ToList();

        models[0].IsCurrent.Should().BeFalse();
        models[0].DateRange.Start.Should().Be(date1);
        models[0].DateRange.End.Should().Be(date2.PlusDays(-1));

        models[1].IsCurrent.Should().BeFalse();
        models[1].DateRange.Start.Should().Be(date2);
        models[1].DateRange.End.Should().Be(date3.PlusDays(-1));

        models[2].IsCurrent.Should().BeTrue();
        models[2].DateRange.Start.Should().Be(date3);
        models[2].DateRange.End.Should().BeNull();
    }

    [Fact]
    public void RemoveOperatingModel_WhenLastModel_ReturnsFailure()
    {
        // Arrange
        var operatingModelFaker = _operatingModelFaker
            .WithMethodology(Methodology.Kanban)
            .WithSizingMethod(SizingMethod.Count);

        var team = _teamFaker.WithOperatingModel(operatingModelFaker).Generate();
        var operatingModel = team.OperatingModels.First();

        // Act
        var result = team.RemoveOperatingModel(operatingModel.Id, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Cannot remove the last operating model. At least one operating model must remain.");
        team.OperatingModels.Should().HaveCount(1);
    }

    [Fact]
    public void RemoveOperatingModel_WhenModelDoesNotExist_ReturnsFailure()
    {
        // Arrange
        var operatingModelFaker = _operatingModelFaker
            .WithMethodology(Methodology.Kanban)
            .WithSizingMethod(SizingMethod.Count);

        var team = _teamFaker.WithOperatingModel(operatingModelFaker).Generate();
        var nonExistentId = Guid.NewGuid();

        // Act
        var result = team.RemoveOperatingModel(nonExistentId, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be($"Operating model with Id {nonExistentId} not found.");
    }

    [Fact]
    public void RemoveOperatingModel_WhenCurrentModelWithHistoricalModels_RestoresPreviousModel()
    {
        // Arrange
        var team = _teamFaker.Generate();
        var date1 = new LocalDate(2023, 1, 1);
        var date2 = new LocalDate(2024, 1, 1);

        var result1 = team.SetOperatingModel(date1, Methodology.Scrum, SizingMethod.StoryPoints, "UTC", 1, WorkingWeek.MondayToFriday, null, null, EventActor.System, _dateTimeProvider.Now);
        var result2 = team.SetOperatingModel(date2, Methodology.Kanban, SizingMethod.Count, "UTC", 1, WorkingWeek.MondayToFriday, null, null, EventActor.System, _dateTimeProvider.Now);

        // Set unique IDs for the models (simulating what EF Core would do)
        var model1Id = Guid.NewGuid();
        var model2Id = Guid.NewGuid();
        result1.Value.SetPrivate(m => m.Id, model1Id);
        result2.Value.SetPrivate(m => m.Id, model2Id);

        // Act
        var removeResult = team.RemoveOperatingModel(model2Id, EventActor.System, _dateTimeProvider.Now);

        // Assert
        removeResult.IsSuccess.Should().BeTrue();
        team.OperatingModels.Should().HaveCount(1);

        var restoredModel = team.OperatingModels.First();
        restoredModel.Id.Should().Be(model1Id);
        restoredModel.IsCurrent.Should().BeTrue(); // End date should be cleared
        restoredModel.DateRange.End.Should().BeNull();
        restoredModel.DateRange.Start.Should().Be(date1);
        restoredModel.Methodology.Should().Be(Methodology.Scrum);
        restoredModel.SizingMethod.Should().Be(SizingMethod.StoryPoints);
    }

    [Fact]
    public void RemoveOperatingModel_WhenRemovingCurrentModelWithMultipleHistoricalModels_RestoresMostRecentModel()
    {
        // Arrange
        var team = _teamFaker.Generate();
        var date1 = new LocalDate(2023, 1, 1);
        var date2 = new LocalDate(2023, 7, 1);
        var date3 = new LocalDate(2024, 1, 1);

        var result1 = team.SetOperatingModel(date1, Methodology.Scrum, SizingMethod.StoryPoints, "UTC", 1, WorkingWeek.MondayToFriday, null, null, EventActor.System, _dateTimeProvider.Now);
        var result2 = team.SetOperatingModel(date2, Methodology.Kanban, SizingMethod.Count, "UTC", 1, WorkingWeek.MondayToFriday, null, null, EventActor.System, _dateTimeProvider.Now);
        var result3 = team.SetOperatingModel(date3, Methodology.Scrum, SizingMethod.Count, "UTC", 1, WorkingWeek.MondayToFriday, null, null, EventActor.System, _dateTimeProvider.Now);

        // Set unique IDs for the models (simulating what EF Core would do)
        var model1Id = Guid.NewGuid();
        var model2Id = Guid.NewGuid();
        var model3Id = Guid.NewGuid();
        result1.Value.SetPrivate(m => m.Id, model1Id);
        result2.Value.SetPrivate(m => m.Id, model2Id);
        result3.Value.SetPrivate(m => m.Id, model3Id);

        // Act
        var removeResult = team.RemoveOperatingModel(model3Id, EventActor.System, _dateTimeProvider.Now);

        // Assert
        removeResult.IsSuccess.Should().BeTrue();
        team.OperatingModels.Should().HaveCount(2);
        team.OperatingModels.Should().Contain(m => m.Id == model1Id);
        team.OperatingModels.Should().Contain(m => m.Id == model2Id);
        team.OperatingModels.Should().NotContain(m => m.Id == model3Id);

        // The most recent historical model (model2) should be restored as current
        var restoredModel = team.OperatingModels.Single(m => m.Id == model2Id);
        restoredModel.IsCurrent.Should().BeTrue();
        restoredModel.DateRange.End.Should().BeNull();
        restoredModel.DateRange.Start.Should().Be(date2);
        restoredModel.Methodology.Should().Be(Methodology.Kanban);
        restoredModel.SizingMethod.Should().Be(SizingMethod.Count);

        // The first model should remain historical
        var firstModel = team.OperatingModels.Single(m => m.Id == model1Id);
        firstModel.IsCurrent.Should().BeFalse();
        firstModel.DateRange.Start.Should().Be(date1);
        firstModel.DateRange.End.Should().Be(date2.PlusDays(-1));
    }

    [Fact]
    public void Create_RaisesTheFirstOperatingModelAfterTheTeam()
    {
        // Arrange
        var fakeTeam = _teamFaker.Generate();

        // Act
        var team = Team.Create(fakeTeam.Name, fakeTeam.Code, fakeTeam.Description, fakeTeam.ActiveDate, Methodology.Kanban, SizingMethod.Count, "America/Chicago", 2, WorkingWeek.MondayToFriday, EventActor.System, _dateTimeProvider.Now);

        // Assert
        team.DomainEvents.Should().BeEmpty();
        team.SetPrivate(t => t.Key, 42);
        team.ExecutePostPersistenceActions();
        team.DomainEvents.Select(e => e.GetType()).Should().Equal(typeof(TeamCreatedEvent), typeof(TeamOperatingModelSetEvent));
        var raised = team.DomainEvents.OfType<TeamOperatingModelSetEvent>().Single();
        raised.Key.Should().Be(42);
        raised.Period.Should().Be(new FlexibleDateRange(fakeTeam.ActiveDate, null));
        raised.Settings.Should().Be(new TeamOperatingModelSettings(Methodology.Kanban, SizingMethod.Count, "America/Chicago", 2, WorkingWeek.MondayToFriday.Days));
        raised.SupersededPeriod.Should().BeNull();
    }

    [Fact]
    public void SetOperatingModel_WhenACurrentModelExists_RaisesEventCarryingTheModelItEnded()
    {
        // Arrange
        var team = _teamFaker.Generate();
        var date1 = new LocalDate(2023, 1, 1);
        var date2 = new LocalDate(2024, 1, 1);
        team.SetOperatingModel(date1, Methodology.Scrum, SizingMethod.StoryPoints, "UTC", 1, WorkingWeek.MondayToFriday, null, null, EventActor.System, _dateTimeProvider.Now);
        team.ClearDomainEvents();

        // Act
        team.SetOperatingModel(date2, Methodology.Kanban, SizingMethod.Count, "Europe/London", 3, WorkingWeek.MondayToFriday, null, null, EventActor.System, _dateTimeProvider.Now);

        // Assert
        var raised = team.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<TeamOperatingModelSetEvent>().Subject;
        raised.Id.Should().Be(team.Id);
        raised.Key.Should().Be(team.Key);
        raised.Period.Should().Be(new FlexibleDateRange(date2, null));
        raised.Settings.Should().Be(new TeamOperatingModelSettings(Methodology.Kanban, SizingMethod.Count, "Europe/London", 3, WorkingWeek.MondayToFriday.Days));
        raised.SupersededPeriod.Should().Be(new FlexibleDateRange(date1, date2.PlusDays(-1)));
    }

    [Fact]
    public void SetOperatingModel_WhenItFails_RaisesNoEvent()
    {
        // Arrange
        var team = _teamFaker.Generate();
        var date1 = new LocalDate(2023, 1, 1);
        team.SetOperatingModel(date1, Methodology.Scrum, SizingMethod.StoryPoints, "UTC", 1, WorkingWeek.MondayToFriday, null, null, EventActor.System, _dateTimeProvider.Now);
        team.ClearDomainEvents();

        // Act
        var result = team.SetOperatingModel(date1, Methodology.Kanban, SizingMethod.Count, "UTC", 1, WorkingWeek.MondayToFriday, null, null, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        team.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void CorrectOperatingModel_WhenChanged_RaisesEventCarryingBothEnds()
    {
        // Arrange
        var team = _teamFaker.Generate();
        var date1 = new LocalDate(2023, 1, 1);
        var date2 = new LocalDate(2024, 1, 1);
        var first = team.SetOperatingModel(date1, Methodology.Scrum, SizingMethod.StoryPoints, "UTC", 1, WorkingWeek.MondayToFriday, null, null, EventActor.System, _dateTimeProvider.Now).Value;
        team.SetOperatingModel(date2, Methodology.Kanban, SizingMethod.Count, "UTC", 1, WorkingWeek.MondayToFriday, null, null, EventActor.System, _dateTimeProvider.Now);
        first.SetPrivate(m => m.Id, Guid.NewGuid());
        team.ClearDomainEvents();

        // Act
        var result = team.CorrectOperatingModel(first.Id, Methodology.Scrum, SizingMethod.Count, "America/Denver", 2, WorkingWeek.MondayToFriday, null, null, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        first.TimeZone.Should().Be("America/Denver");
        var raised = team.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<TeamOperatingModelCorrectedEvent>().Subject;
        raised.Period.Should().Be(new FlexibleDateRange(date1, date2.PlusDays(-1)));
        raised.Settings.Should().Be(new TeamOperatingModelSettings(Methodology.Scrum, SizingMethod.Count, "America/Denver", 2, WorkingWeek.MondayToFriday.Days));
        raised.Previous.Should().Be(new TeamOperatingModelSettings(Methodology.Scrum, SizingMethod.StoryPoints, "UTC", 1, WorkingWeek.MondayToFriday.Days));
    }

    [Fact]
    public void CorrectOperatingModel_WhenNothingChanged_RaisesNoEvent()
    {
        // Arrange
        var team = _teamFaker.Generate();
        var model = team.SetOperatingModel(new LocalDate(2023, 1, 1), Methodology.Scrum, SizingMethod.StoryPoints, "UTC", 1, WorkingWeek.MondayToFriday, null, null, EventActor.System, _dateTimeProvider.Now).Value;
        model.SetPrivate(m => m.Id, Guid.NewGuid());
        team.ClearDomainEvents();

        // Act
        var result = team.CorrectOperatingModel(model.Id, Methodology.Scrum, SizingMethod.StoryPoints, "UTC", 1, WorkingWeek.MondayToFriday, null, null, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        team.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void CorrectOperatingModel_WithAnEqualButNewCadence_RaisesNoEvent()
    {
        // Arrange
        var team = _teamFaker.Generate();
        var anchor = new LocalDate(2023, 1, 2);
        var model = team.SetOperatingModel(new LocalDate(2023, 1, 1), Methodology.Kanban, SizingMethod.Count, "UTC", 1, WorkingWeek.MondayToFriday, null, ReportingCadence.Create(2, anchor).Value, EventActor.System, _dateTimeProvider.Now).Value;
        model.SetPrivate(m => m.Id, Guid.NewGuid());
        team.ClearDomainEvents();

        // Act
        var result = team.CorrectOperatingModel(model.Id, Methodology.Kanban, SizingMethod.Count, "UTC", 1, WorkingWeek.MondayToFriday, null, ReportingCadence.Create(2, anchor).Value, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        team.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void CorrectOperatingModel_WhenOnlyTheCadenceChanged_RaisesEventCarryingBothCadences()
    {
        // Arrange
        var team = _teamFaker.Generate();
        var anchor = new LocalDate(2023, 1, 2);
        var model = team.SetOperatingModel(new LocalDate(2023, 1, 1), Methodology.Kanban, SizingMethod.Count, "UTC", 1, WorkingWeek.MondayToFriday, null, ReportingCadence.Create(2, anchor).Value, EventActor.System, _dateTimeProvider.Now).Value;
        model.SetPrivate(m => m.Id, Guid.NewGuid());
        team.ClearDomainEvents();

        // Act
        var result = team.CorrectOperatingModel(model.Id, Methodology.Kanban, SizingMethod.Count, "UTC", 1, WorkingWeek.MondayToFriday, null, ReportingCadence.Create(3, anchor).Value, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        model.Cadence!.Weeks.Should().Be(3);
        var raised = team.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<TeamOperatingModelCorrectedEvent>().Subject;
        raised.Settings.CadenceWeeks.Should().Be(3);
        raised.Settings.CadenceAnchor.Should().Be(anchor);
        raised.Previous.CadenceWeeks.Should().Be(2);
    }

    [Fact]
    public void CorrectOperatingModel_WhenOnlyTheWorkingWeekChanged_RaisesEventCarryingBothWeeks()
    {
        // Arrange
        var team = _teamFaker.Generate();
        var model = team.SetOperatingModel(new LocalDate(2023, 1, 1), Methodology.Scrum, SizingMethod.StoryPoints, "UTC", 1, WorkingWeek.MondayToFriday, null, null, EventActor.System, _dateTimeProvider.Now).Value;
        model.SetPrivate(m => m.Id, Guid.NewGuid());
        team.ClearDomainEvents();
        var sundayToThursday = WorkingWeek.Create([IsoDayOfWeek.Sunday, IsoDayOfWeek.Monday, IsoDayOfWeek.Tuesday, IsoDayOfWeek.Wednesday, IsoDayOfWeek.Thursday]).Value;

        // Act
        var result = team.CorrectOperatingModel(model.Id, Methodology.Scrum, SizingMethod.StoryPoints, "UTC", 1, sundayToThursday, null, null, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        model.WorkingWeek.Should().Be(sundayToThursday);
        var raised = team.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<TeamOperatingModelCorrectedEvent>().Subject;
        raised.Settings.WorkingDays.Should().Equal(IsoDayOfWeek.Monday, IsoDayOfWeek.Tuesday, IsoDayOfWeek.Wednesday, IsoDayOfWeek.Thursday, IsoDayOfWeek.Sunday);
        raised.Previous.WorkingDays.Should().Equal(WorkingWeek.MondayToFriday.Days);
    }

    [Fact]
    public void CorrectOperatingModel_WithTheSameWorkingWeekGivenAgain_RaisesNoEvent()
    {
        // Arrange
        var team = _teamFaker.Generate();
        var model = team.SetOperatingModel(new LocalDate(2023, 1, 1), Methodology.Scrum, SizingMethod.StoryPoints, "UTC", 1, WorkingWeek.MondayToFriday, null, null, EventActor.System, _dateTimeProvider.Now).Value;
        model.SetPrivate(m => m.Id, Guid.NewGuid());
        team.ClearDomainEvents();
        var sameDaysInAnotherOrder = WorkingWeek.Create([IsoDayOfWeek.Friday, IsoDayOfWeek.Thursday, IsoDayOfWeek.Wednesday, IsoDayOfWeek.Tuesday, IsoDayOfWeek.Monday]).Value;

        // Act
        var result = team.CorrectOperatingModel(model.Id, Methodology.Scrum, SizingMethod.StoryPoints, "UTC", 1, sameDaysInAnotherOrder, null, null, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        team.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void CorrectOperatingModel_WithAnInvalidTimeZone_FailsAndRaisesNoEvent()
    {
        // Arrange
        var team = _teamFaker.Generate();
        var model = team.SetOperatingModel(new LocalDate(2023, 1, 1), Methodology.Scrum, SizingMethod.StoryPoints, "UTC", 1, WorkingWeek.MondayToFriday, null, null, EventActor.System, _dateTimeProvider.Now).Value;
        model.SetPrivate(m => m.Id, Guid.NewGuid());
        team.ClearDomainEvents();

        // Act
        var result = team.CorrectOperatingModel(model.Id, Methodology.Kanban, SizingMethod.StoryPoints, "Not/AZone", 1, WorkingWeek.MondayToFriday, null, null, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        model.Methodology.Should().Be(Methodology.Scrum);
        team.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void RemoveOperatingModel_RaisesEventCarryingTheReinstatedModel()
    {
        // Arrange
        var team = _teamFaker.Generate();
        var date1 = new LocalDate(2023, 1, 1);
        var date2 = new LocalDate(2024, 1, 1);
        team.SetOperatingModel(date1, Methodology.Scrum, SizingMethod.StoryPoints, "UTC", 1, WorkingWeek.MondayToFriday, null, null, EventActor.System, _dateTimeProvider.Now);
        var second = team.SetOperatingModel(date2, Methodology.Kanban, SizingMethod.Count, "Europe/London", 3, WorkingWeek.MondayToFriday, null, null, EventActor.System, _dateTimeProvider.Now).Value;
        second.SetPrivate(m => m.Id, Guid.NewGuid());
        team.ClearDomainEvents();

        // Act
        team.RemoveOperatingModel(second.Id, EventActor.System, _dateTimeProvider.Now);

        // Assert
        var raised = team.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<TeamOperatingModelRemovedEvent>().Subject;
        raised.Period.Should().Be(new FlexibleDateRange(date2, null));
        raised.Settings.Should().Be(new TeamOperatingModelSettings(Methodology.Kanban, SizingMethod.Count, "Europe/London", 3, WorkingWeek.MondayToFriday.Days));
        raised.ReinstatedPeriod.Should().Be(new FlexibleDateRange(date1, null));
    }

    [Fact]
    public void RemoveOperatingModel_WhenItFails_RaisesNoEvent()
    {
        // Arrange
        var team = _teamFaker.Generate();
        var model = team.SetOperatingModel(new LocalDate(2023, 1, 1), Methodology.Scrum, SizingMethod.StoryPoints, "UTC", 1, WorkingWeek.MondayToFriday, null, null, EventActor.System, _dateTimeProvider.Now).Value;
        model.SetPrivate(m => m.Id, Guid.NewGuid());
        team.ClearDomainEvents();

        // Act
        var result = team.RemoveOperatingModel(model.Id, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        team.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void OperatingModels_HasDefaultModel_WhenCreatedViaCreate()
    {
        // Arrange & Act
        var fakeTeam = _teamFaker.Generate();
        var team = Team.Create(fakeTeam.Name, fakeTeam.Code, fakeTeam.Description, fakeTeam.ActiveDate, Methodology.Kanban, SizingMethod.Count, "UTC", 1, WorkingWeek.MondayToFriday, EventActor.System, _dateTimeProvider.Now);

        // Assert
        team.OperatingModels.Should().NotBeNull();
        team.OperatingModels.Should().HaveCount(1);
        team.OperatingModels.First().DateRange.Start.Should().Be(team.ActiveDate);
    }

    [Fact]
    public void OperatingModels_IsReadOnly()
    {
        // Arrange
        var team = _teamFaker.Generate();

        // Act & Assert
        team.OperatingModels.Should().BeAssignableTo<IReadOnlyCollection<TeamOperatingModel>>();
    }

    #endregion OperatingModels
}
