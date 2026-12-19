using AwesomeAssertions;
using NodaTime;
using NodaTime.Extensions;
using NodaTime.Testing;
using Wayd.Common.Domain.Models.ProjectPortfolioManagement;
using Wayd.Common.Domain.Scoring;
using Wayd.Common.Domain.Tests.Data;
using Wayd.Common.Models;
using Wayd.ProjectPortfolioManagement.Domain.Enums;
using Wayd.ProjectPortfolioManagement.Domain.Models;
using Wayd.ProjectPortfolioManagement.Domain.Models.Authorization;
using Wayd.ProjectPortfolioManagement.Domain.Tests.Data;
using Wayd.ProjectPortfolioManagement.Domain.Tests.Data.Extensions;
using Wayd.Tests.Shared;
using Wayd.Tests.Shared.Extensions;
using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.ProjectPortfolioManagement;
using static Wayd.ProjectPortfolioManagement.Domain.Tests.Data.Extensions.PpmActorDataExtensions;

namespace Wayd.ProjectPortfolioManagement.Domain.Tests.Sut.Models;

public class ProjectTests
{
    private readonly TestingDateTimeProvider _dateTimeProvider;
    private readonly ProjectFaker _projectFaker;
    private readonly StrategicThemeFaker _themeFaker;
    private readonly ScoringModelFaker _scoringModelFaker;

    public ProjectTests()
    {
        _dateTimeProvider = new TestingDateTimeProvider(new FakeClock(DateTime.UtcNow.ToInstant()));
        _projectFaker = new ProjectFaker();
        _themeFaker = new StrategicThemeFaker();
        _scoringModelFaker = new ScoringModelFaker();
    }

    /// <summary>
    /// Creates a project with an assigned lifecycle containing the specified stages.
    /// Returns the project and the list of resulting project stages for easy access.
    /// </summary>
    private (Project Project, List<ProjectStage> Stages) CreateProjectWithLifecycle(params (string Name, string Description)[] stages)
    {
        var project = _projectFaker.Generate();
        var lifecycle = new ProjectLifecycleFaker().AsActiveWithStages(stages);
        project.AssignLifecycle(AnAuthorizedActor(), NoProjectAncestry(), lifecycle, _dateTimeProvider.Now);
        return (project, project.Stages.ToList());
    }

    #region Project Create and Update

    [Fact]
    public void UpdateDetails_OnAChangedField_RaisesADetailsUpdatedEvent()
    {
        // Arrange
        var project = _projectFaker.Generate();
        var previous = new ProjectDetails(
            project.Name, project.Description, project.ExpenditureCategoryId, project.BusinessCase, project.ExpectedBenefits);
        project.ClearDomainEvents();

        // Act
        var result = project.UpdateDetails(
            AnAuthorizedActor(), NoProjectAncestry(), "Renamed", project.Description,
            project.BusinessCase, project.ExpectedBenefits, project.ExpenditureCategoryId, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var raised = project.DomainEvents.OfType<ProjectDetailsUpdatedEvent>().Should().ContainSingle().Subject;
        raised.Name.Should().Be("Renamed");
        raised.Previous.Should().Be(previous);
    }

    [Fact]
    public void UpdateDetails_WithTheValuesItAlreadyHas_RaisesNothing()
    {
        // Arrange - the update command sends every field on every save, so most calls change nothing
        var project = _projectFaker.Generate();
        project.ClearDomainEvents();

        // Act
        var result = project.UpdateDetails(
            AnAuthorizedActor(), NoProjectAncestry(), project.Name, project.Description,
            project.BusinessCase, project.ExpectedBenefits, project.ExpenditureCategoryId, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.DomainEvents.Should().BeEmpty("a write that changes nothing is not a business event");
    }

    [Fact]
    public void UpdateDetails_WithOnlyWhitespaceAddedToAValue_RaisesNothing()
    {
        // Arrange - the setters trim, so a guard comparing the arguments rather than the stored values
        // would report a change here and record an event describing no difference at all.
        var project = _projectFaker.Generate();
        project.ClearDomainEvents();

        // Act
        var result = project.UpdateDetails(
            AnAuthorizedActor(), NoProjectAncestry(), $"  {project.Name} ", $" {project.Description}  ",
            project.BusinessCase, project.ExpectedBenefits, project.ExpenditureCategoryId, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.DomainEvents.Should().BeEmpty();
    }


    [Fact]
    public void RecordScore_RaisesAScoreRecordedEventNamingTheModelAndTheHeadlineNumber()
    {
        // Arrange
        var now = _dateTimeProvider.Now;
        var project = _projectFaker.Generate();
        var model = FreeNumericModel();
        var ratings = RatingsByToken(model, ("BV", 10m), ("JS", 2m));
        project.ClearDomainEvents();

        // Act
        var result = project.RecordScore(model, ratings, null, AnAuthorizedActor(), NoProjectAncestry(), now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var raised = project.DomainEvents.OfType<ProjectScoreRecordedEventV2>().Should().ContainSingle().Subject;
        raised.ScoreId.Should().Be(result.Value.Id);
        raised.ScoringModelId.Should().Be(model.Id);
        raised.ScoringModelName.Should().Be(model.Family!.Name, "a score outlives the model version that produced it");
        raised.ScoringModelVersion.Should().Be(1);
        raised.PrimaryValue.Should().Be(5m);
        raised.Sequence.Should().Be(result.Value.Sequence);
    }

    [Fact]
    public void FastForwardingAProjectThroughItsLifecycle_KeepsEveryTransitionAsItsOwnEvent()
    {
        // Arrange — mirrors what ProjectImportDefinition does to a project whose imported status is
        // Completed: create it, give it a lifecycle, then walk it forward, all before a single save.
        var createdOn = _dateTimeProvider.Now;
        var activatedOn = createdOn.Plus(Duration.FromDays(30));
        var closedOn = createdOn.Plus(Duration.FromDays(120));
        var dateRange = new LocalDateRange(_dateTimeProvider.Now.InUtc().Date, _dateTimeProvider.Now.InUtc().Date.PlusDays(120));

        var project = Project.Create(
            "Atlas", "desc", new ProjectKey("ATLAS"), 1, dateRange, Guid.CreateVersion7(), 1000d,
            null, null, null, null, null, createdOn, PpmActor.System);

        // Act
        project.AssignLifecycle(PpmActor.System, ProjectAncestryRoles.None, new ProjectLifecycleFaker().AsActiveWithStages(("Discover", "Framing the problem")), createdOn);
        project.Activate(PpmActor.System, ProjectAncestryRoles.None, activatedOn);
        project.Complete(PpmActor.System, ProjectAncestryRoles.None, closedOn);
        project.ExecutePostPersistenceActions();

        // Assert
        var raised = project.DomainEvents.OfType<ProjectStatusChangedEventV2>().ToList();
        project.DomainEvents.OfType<ProjectCreatedEvent>().Should().ContainSingle()
            .Which.StatusId.Should().Be((int)ProjectStatus.Proposed, "the created event records the project as it was created, not as it was saved");
        raised.Should().HaveCount(3, "a fast-forwarded project reaches its status through real transitions, and each is its own fact");
        raised.Select(e => e.ToStatus).Should().BeEquivalentTo(
            [nameof(ProjectStatus.Proposed), nameof(ProjectStatus.Active), nameof(ProjectStatus.Completed)]);

        // The log has to stay a faithful stand-in for the history table, so the two must agree row for row.
        raised.Select(e => e.EventId).Should().BeEquivalentTo(project.StatusHistory.Select(h => h.Id));
        raised.Select(e => e.Sequence).Should().BeEquivalentTo(project.StatusHistory.Select(h => h.Sequence));

        project.DomainEvents.OfType<ProjectLifecycleAssignedEventV2>().Should().ContainSingle();
    }

    [Fact]
    public void RoleChanges_MadeInOneTransaction_EachRaiseTheirOwnEvent()
    {
        // Arrange
        var project = _projectFaker.Generate();
        var leaving = Guid.CreateVersion7();
        var arriving = Guid.CreateVersion7();
        project.UpdateRoles(AnAuthorizedActor(), NoProjectAncestry(), new Dictionary<ProjectRole, HashSet<Guid>> { { ProjectRole.Owner, [leaving] } }, _dateTimeProvider.Now);
        project.ClearDomainEvents();

        // Act — two replacements before a single save
        project.UpdateRoles(AnAuthorizedActor(), NoProjectAncestry(), new Dictionary<ProjectRole, HashSet<Guid>> { { ProjectRole.Owner, [] } }, _dateTimeProvider.Now);
        project.UpdateRoles(AnAuthorizedActor(), NoProjectAncestry(), new Dictionary<ProjectRole, HashSet<Guid>> { { ProjectRole.Owner, [arriving] } }, _dateTimeProvider.Now);

        // Assert — the aggregate records what it was asked to do, and cannot see the save boundary that
        // would decide how many of these end up in one transaction
        var raised = project.DomainEvents.OfType<ProjectRolesChangedEventV2>().ToList();
        raised.Should().HaveCount(2, "two calls that each changed the roles are two facts");
        raised[0].Removed.Should().Equal(new RoleAssignmentChange((int)ProjectRole.Owner, leaving));
        raised[0].Added.Should().BeEmpty();
        raised[0].Roles.Should().BeEmpty();
        raised[1].Added.Should().Equal(new RoleAssignmentChange((int)ProjectRole.Owner, arriving));
        raised[1].Removed.Should().BeEmpty();
        raised[1].Roles[(int)ProjectRole.Owner].Should().BeEquivalentTo([arriving]);
    }

    [Fact]
    public void StatusTransitions_MadeInOneTransaction_EachRaiseTheirOwnEvent()
    {
        // Arrange
        var project = _projectFaker.Generate();
        project.AssignLifecycle(AnAuthorizedActor(), NoProjectAncestry(), new ProjectLifecycleFaker().AsActiveWithStages(("Discover", "Framing the problem")), _dateTimeProvider.Now);
        project.UpdateTimeline(AnAuthorizedActor(), NoProjectAncestry(), new LocalDateRange(_dateTimeProvider.Now.InUtc().Date, _dateTimeProvider.Now.InUtc().Date.PlusDays(30)), _dateTimeProvider.Now);
        project.ClearDomainEvents();

        // Act
        project.Approve(AnAuthorizedActor(), NoProjectAncestry(), _dateTimeProvider.Now);
        project.Activate(AnAuthorizedActor(), NoProjectAncestry(), _dateTimeProvider.Now);

        // Assert
        var raised = project.DomainEvents.OfType<ProjectStatusChangedEventV2>().ToList();
        raised.Should().HaveCount(2, "a transition is movement, not state, so walking a project through two statuses is two facts");
        raised.Select(e => e.ToStatus).Should().Equal(nameof(ProjectStatus.Approved), nameof(ProjectStatus.Active));
        raised.Select(e => e.Sequence).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void ChangeStatus_OnAForwardTransition_RaisesAStatusChangedEventKeyedToTheHistoryRow()
    {
        // Arrange
        var project = _projectFaker.Generate();
        project.AssignLifecycle(AnAuthorizedActor(), NoProjectAncestry(), new ProjectLifecycleFaker().AsActiveWithStages(("Discover", "Framing the problem")), _dateTimeProvider.Now);
        project.ClearDomainEvents();

        // Act
        var result = project.Approve(AnAuthorizedActor(), NoProjectAncestry(), _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var raised = project.DomainEvents.OfType<ProjectStatusChangedEventV2>().Should().ContainSingle().Subject;
        raised.FromStatus.Should().Be(nameof(ProjectStatus.Proposed));
        raised.ToStatus.Should().Be(nameof(ProjectStatus.Approved));
        raised.IsBackward.Should().BeFalse();

        var entry = project.StatusHistory.Single(h => h.ToStatus == ProjectStatus.Approved);
        raised.EventId.Should().Be(entry.Id, "the event and the history row describe one transition, which is what makes the backfill idempotent");
        raised.Sequence.Should().Be(entry.Sequence);
    }

    [Fact]
    public void RevertStatus_RaisesAStatusChangedEventCarryingTheReasonAndTheBackwardFlag()
    {
        // Arrange
        var project = _projectFaker.Generate();
        project.AssignLifecycle(AnAuthorizedActor(), NoProjectAncestry(), new ProjectLifecycleFaker().AsActiveWithStages(("Discover", "Framing the problem")), _dateTimeProvider.Now);
        project.Approve(AnAuthorizedActor(), NoProjectAncestry(), _dateTimeProvider.Now);
        project.ClearDomainEvents();

        // Act
        var result = project.RevertStatus(AnAuthorizedActor(), NoProjectAncestry(), ProjectStatus.Proposed, "Approved by the wrong committee.", _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var raised = project.DomainEvents.OfType<ProjectStatusChangedEventV2>().Should().ContainSingle().Subject;
        raised.IsBackward.Should().BeTrue();
        raised.Reason.Should().Be("Approved by the wrong committee.");
        raised.ToCategory.Should().Be(LifecycleCategory.NotStarted);
    }

    [Fact]
    public void UpdateTimeline_OnAChangedRange_RaisesATimelineChangedEventCarryingBothEnds()
    {
        // Arrange
        var oldRange = new LocalDateRange(_dateTimeProvider.Now.InUtc().Date, _dateTimeProvider.Now.InUtc().Date.PlusDays(30));
        var newRange = new LocalDateRange(_dateTimeProvider.Now.InUtc().Date, _dateTimeProvider.Now.InUtc().Date.PlusDays(45));
        var project = _projectFaker.WithDateRange(oldRange).Generate();
        project.ClearDomainEvents();

        // Act
        var result = project.UpdateTimeline(AnAuthorizedActor(), NoProjectAncestry(), newRange, _dateTimeProvider.Now);

        // Assert — slipping fifteen days is the fact, so both ends travel with it
        result.IsSuccess.Should().BeTrue();
        var raised = project.DomainEvents.OfType<ProjectTimelineChangedEventV2>().Should().ContainSingle().Subject;
        raised.PreviousDateRange.Should().Be(oldRange);
        raised.DateRange.Should().Be(newRange);
    }

    [Fact]
    public void UpdateTimeline_SettingTheFirstRange_RaisesATimelineChangedEventWithNoPreviousRange()
    {
        // Arrange
        var newRange = new LocalDateRange(_dateTimeProvider.Now.InUtc().Date, _dateTimeProvider.Now.InUtc().Date.PlusDays(45));
        var project = _projectFaker.WithDateRange(null).Generate();
        project.ClearDomainEvents();

        // Act
        var result = project.UpdateTimeline(AnAuthorizedActor(), NoProjectAncestry(), newRange, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var raised = project.DomainEvents.OfType<ProjectTimelineChangedEventV2>().Should().ContainSingle().Subject;
        raised.PreviousDateRange.Should().BeNull();
        raised.DateRange.Should().Be(newRange);
    }

    [Fact]
    public void UpdateStrategicThemes_OnAChangedSet_RaisesWhatWasAddedAndRemovedAlongsideTheWholeSet()
    {
        // Arrange
        var kept = Guid.CreateVersion7();
        var dropped = Guid.CreateVersion7();
        var arriving = Guid.CreateVersion7();
        var project = _projectFaker.Generate();
        project.UpdateStrategicThemes(AnAuthorizedActor(), NoProjectAncestry(), [kept, dropped], _dateTimeProvider.Now);
        project.ClearDomainEvents();

        // Act
        var result = project.UpdateStrategicThemes(AnAuthorizedActor(), NoProjectAncestry(), [kept, arriving], _dateTimeProvider.Now);

        // Assert — the theme it kept is in the set but in neither list
        result.IsSuccess.Should().BeTrue();
        var raised = project.DomainEvents.OfType<ProjectStrategicThemesChangedEventV2>().Should().ContainSingle().Subject;
        raised.Added.Should().Equal(arriving);
        raised.Removed.Should().Equal(dropped);
        raised.StrategicThemes.Should().BeEquivalentTo([kept, arriving]);
    }

    [Fact]
    public void UpdateTimeline_OnAnUnchangedRange_RaisesNothing()
    {
        // Arrange
        var project = _projectFaker.Generate();
        var range = new LocalDateRange(_dateTimeProvider.Now.InUtc().Date, _dateTimeProvider.Now.InUtc().Date.PlusDays(45));
        project.UpdateTimeline(AnAuthorizedActor(), NoProjectAncestry(), range, _dateTimeProvider.Now);
        project.ClearDomainEvents();

        // Act
        var result = project.UpdateTimeline(AnAuthorizedActor(), NoProjectAncestry(), range, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.DomainEvents.OfType<ProjectTimelineChangedEventV2>().Should().BeEmpty("a write that changes nothing is not a business event");
    }

    [Fact]
    public void Create_RaisesAStatusChangedEventForTheOriginRow()
    {
        // Arrange
        var portfolioId = Guid.CreateVersion7();

        // Act
        var project = Project.Create("Atlas", "desc", new ProjectKey("ATLAS"), 1, null, portfolioId, 1000d, null, null, null, null, null, _dateTimeProvider.Now, AnAuthorizedActor());
        project.ExecutePostPersistenceActions();

        // Assert
        var raised = project.DomainEvents.OfType<ProjectStatusChangedEventV2>().Should().ContainSingle().Subject;
        raised.FromStatus.Should().BeNull("the origin row records the project entering its initial state");
        raised.ToStatus.Should().Be(nameof(ProjectStatus.Proposed));
        raised.Sequence.Should().Be(1);
        raised.EventId.Should().Be(project.StatusHistory.Single().Id);
    }

    [Fact]
    public void Create_ShouldCreateProposedProjectSuccessfully()
    {
        // Arrange
        var name = "Test Project";
        var description = "Test Description";
        var key = new ProjectKey("TEST");
        var portfolioId = Guid.NewGuid();
        var expenditureCategoryId = 1;

        // Act
        var project = Project.Create(name, description, key, expenditureCategoryId, null, portfolioId, 1000d, null, null, null, null, null, _dateTimeProvider.Now, AnAuthorizedActor());

        // Assert
        project.Should().NotBeNull();
        project.Name.Should().Be(name);
        project.Description.Should().Be(description);
        project.Key.Value.Should().Be(key);
        project.Status.Should().Be(ProjectStatus.Proposed);
        project.ExpenditureCategoryId.Should().Be(expenditureCategoryId);
        project.PortfolioId.Should().Be(portfolioId);
        project.ProgramId.Should().BeNull();
        project.DateRange.Should().BeNull();
    }

    [Fact]
    public void UpdateDetails_ShouldFail_WhenNameIsEmpty()
    {
        // Arrange
        var project = _projectFaker.Generate();

        // Act
        Action action = () => project.UpdateDetails(AnAuthorizedActor(), NoProjectAncestry(), "", "Valid Description", null, null, project.ExpenditureCategoryId, _dateTimeProvider.Now);

        // Assert
        action.Should().Throw<ArgumentException>().WithMessage("Required input Name was empty. (Parameter 'Name')");
    }

    [Fact]
    public void UpdateDetails_ShouldFail_WhenDescriptionIsEmpty()
    {
        // Arrange
        var project = _projectFaker.Generate();

        // Act
        Action action = () => project.UpdateDetails(AnAuthorizedActor(), NoProjectAncestry(), "Valid Name", "", null, null, project.ExpenditureCategoryId, _dateTimeProvider.Now);

        // Assert
        action.Should().Throw<ArgumentException>().WithMessage("Required input Description was empty. (Parameter 'Description')");
    }

    #endregion Project Create and Update

    #region UpdateTimeline Tests

    [Fact]
    public void UpdateTimeline_ShouldUpdatePlannedDatesSuccessfully_WhenProjectIsProposed()
    {
        // Arrange
        var project = _projectFaker.Generate();
        var startDate = _dateTimeProvider.Now.InUtc().Date;
        var endDate = _dateTimeProvider.Now.InUtc().Date.PlusDays(30);
        var dateRange = new LocalDateRange(startDate, endDate);

        // Act
        var result = project.UpdateTimeline(AnAuthorizedActor(), NoProjectAncestry(), dateRange, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.DateRange.Should().NotBeNull();
        project.DateRange!.Start.Should().Be(startDate);
        project.DateRange.End.Should().Be(endDate);
    }

    [Fact]
    public void UpdateTimeline_ShouldFail_WhenProjectIsActive_AndDatesAreNull()
    {
        // Arrange
        var project = _projectFaker.AsActive(_dateTimeProvider, Guid.NewGuid());

        // Act
        var result = project.UpdateTimeline(AnAuthorizedActor(), NoProjectAncestry(), null, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Active and completed projects must have a start and end date.");
    }

    [Fact]
    public void UpdateTimeline_ShouldFail_WhenProjectIsCompleted_AndDatesAreNull()
    {
        // Arrange
        var project = _projectFaker.AsCompleted(_dateTimeProvider, Guid.NewGuid());

        // Act
        var result = project.UpdateTimeline(AnAuthorizedActor(), NoProjectAncestry(), null, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Active and completed projects must have a start and end date.");
    }

    [Fact]
    public void UpdateTimeline_ShouldUpdateSuccessfully_WhenProjectIsActive_AndDatesAreValid()
    {
        // Arrange
        var project = _projectFaker.AsActive(_dateTimeProvider, Guid.NewGuid());
        var startDate = _dateTimeProvider.Now.InUtc().Date;
        var endDate = _dateTimeProvider.Now.InUtc().Date.PlusDays(60);
        var dateRange = new LocalDateRange(startDate, endDate);

        // Act
        var result = project.UpdateTimeline(AnAuthorizedActor(), NoProjectAncestry(), dateRange, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.DateRange.Should().NotBeNull();
        project.DateRange!.Start.Should().Be(startDate);
        project.DateRange.End.Should().Be(endDate);
    }

    #endregion UpdateTimeline Tests

    #region Roles

    [Fact]
    public void UpdateRoles_ShouldAssignNewRolesSuccessfully()
    {
        // Arrange
        var project = _projectFaker.Generate();
        var employee1 = Guid.NewGuid();
        var employee2 = Guid.NewGuid();
        var updatedRoles = new Dictionary<ProjectRole, HashSet<Guid>>
        {
            { ProjectRole.Manager, new HashSet<Guid> { employee1, employee2 } }
        };

        // Act
        var result = project.UpdateRoles(AnAuthorizedActor(), NoProjectAncestry(), updatedRoles, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.Roles.Should().Contain(role => role.Role == ProjectRole.Manager && role.EmployeeId == employee1);
        project.Roles.Should().Contain(role => role.Role == ProjectRole.Manager && role.EmployeeId == employee2);
    }

    [Fact]
    public void UpdateRoles_ShouldRemoveUnspecifiedRoles()
    {
        // Arrange
        var project = _projectFaker.WithRoles(new Dictionary<ProjectRole, HashSet<Guid>>
        {
            { ProjectRole.Manager, new HashSet<Guid> { Guid.NewGuid(), Guid.NewGuid() } },
            { ProjectRole.Owner, new HashSet<Guid> { Guid.NewGuid() } }
        }).Generate();

        var updatedRoles = new Dictionary<ProjectRole, HashSet<Guid>>
        {
            { ProjectRole.Manager, new HashSet<Guid> { Guid.NewGuid() } }  // Remove Owner role
        };

        // Act
        var result = project.UpdateRoles(AnAuthorizedActor(), NoProjectAncestry(), updatedRoles, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.Roles.Should().Contain(role => role.Role == ProjectRole.Manager);
        project.Roles.Should().NotContain(role => role.Role == ProjectRole.Owner); // Removed role
    }

    [Fact]
    public void UpdateRoles_ShouldNotChange_WhenRolesAreUnchanged()
    {
        // Arrange
        var employeeId = Guid.NewGuid();
        var project = _projectFaker.WithRoles(new Dictionary<ProjectRole, HashSet<Guid>>
        {
            { ProjectRole.Sponsor, new HashSet<Guid> { employeeId } }
        }).Generate();

        var updatedRoles = new Dictionary<ProjectRole, HashSet<Guid>>
        {
            { ProjectRole.Sponsor, new HashSet<Guid> { employeeId } }
        };

        // Act
        var result = project.UpdateRoles(AnAuthorizedActor(), NoProjectAncestry(), updatedRoles, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.Roles.Count.Should().Be(1);
        project.Roles.Should().Contain(role => role.Role == ProjectRole.Sponsor && role.EmployeeId == employeeId);
    }

    [Fact]
    public void UpdateRoles_ShouldFail_WhenInvalidRoleProvided()
    {
        // Arrange
        var project = _projectFaker.Generate();
        var invalidRole = (ProjectRole)999;
        var updatedRoles = new Dictionary<ProjectRole, HashSet<Guid>>
        {
            { invalidRole, new HashSet<Guid> { Guid.NewGuid() } }
        };

        // Act
        var result = project.UpdateRoles(AnAuthorizedActor(), NoProjectAncestry(), updatedRoles, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be($"Role is not a valid {nameof(ProjectRole)} value.");
    }

    #endregion Roles

    #region Lifecycle Tests

    [Fact]
    public void Activate_ShouldActivateProposedProjectSuccessfully()
    {
        // Arrange
        var dateRange = new LocalDateRange(_dateTimeProvider.Now.InUtc().Date, _dateTimeProvider.Now.InUtc().Date.PlusMonths(3));
        var project = _projectFaker.WithDateRange(dateRange).Generate();

        // Act
        var result = project.Activate(AnAuthorizedActor(), NoProjectAncestry(), _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.Status.Should().Be(ProjectStatus.Active);
        project.DateRange.Should().NotBeNull();
        project.DateRange.Should().Be(dateRange);
    }

    [Fact]
    public void Activate_ShouldActivateApprovedProjectSuccessfully()
    {
        // Arrange
        var project = _projectFaker.AsApproved(_dateTimeProvider, Guid.NewGuid());

        // Act
        var result = project.Activate(AnAuthorizedActor(), NoProjectAncestry(), _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.Status.Should().Be(ProjectStatus.Active);
    }

    [Fact]
    public void Activate_ShouldFail_WhenProjectIsNotProposedOrApproved()
    {
        // Arrange
        var project = _projectFaker.AsActive(_dateTimeProvider, Guid.NewGuid());

        // Act
        var result = project.Activate(AnAuthorizedActor(), NoProjectAncestry(), _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Only proposed or approved projects can be activated.");
    }

    [Fact]
    public void Approve_ShouldApproveProposedProjectSuccessfully()
    {
        // Arrange
        var project = _projectFaker.Generate();
        var lifecycle = new ProjectLifecycleFaker().AsActiveWithStages(("Plan", "Plan stage"), ("Execute", "Execute stage"));
        project.AssignLifecycle(AnAuthorizedActor(), NoProjectAncestry(), lifecycle, _dateTimeProvider.Now);

        // Act
        var result = project.Approve(AnAuthorizedActor(), NoProjectAncestry(), _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.Status.Should().Be(ProjectStatus.Approved);
    }

    [Fact]
    public void Approve_ShouldFail_WhenNoLifecycleAssigned()
    {
        // Arrange
        var project = _projectFaker.Generate();

        // Act
        var result = project.Approve(AnAuthorizedActor(), NoProjectAncestry(), _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("lifecycle");
    }

    [Fact]
    public void Approve_ShouldFail_WhenProjectIsNotProposed()
    {
        // Arrange
        var project = _projectFaker.AsActive(_dateTimeProvider, Guid.NewGuid());

        // Act
        var result = project.Approve(AnAuthorizedActor(), NoProjectAncestry(), _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Only proposed projects can be approved.");
    }

    [Fact]
    public void Cancel_ShouldCancelApprovedProjectSuccessfully()
    {
        // Arrange
        var project = _projectFaker.AsApproved(_dateTimeProvider, Guid.NewGuid());

        // Act
        var result = project.Cancel(AnAuthorizedActor(), NoProjectAncestry(), _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.Status.Should().Be(ProjectStatus.Canceled);
    }

    [Fact]
    public void Complete_ShouldCompleteActiveProjectSuccessfully()
    {
        // Arrange
        var project = _projectFaker.AsActive(_dateTimeProvider, Guid.NewGuid());

        // Act
        var result = project.Complete(AnAuthorizedActor(), NoProjectAncestry(), _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.Status.Should().Be(ProjectStatus.Completed);
    }

    [Fact]
    public void Complete_ShouldFail_WhenProjectIsNotActive()
    {
        // Arrange
        var project = _projectFaker.Generate();
        var endDate = _dateTimeProvider.Now.InUtc().Date.PlusDays(10);

        // Act
        var result = project.Complete(AnAuthorizedActor(), NoProjectAncestry(), _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Only active projects can be completed.");
    }

    [Fact]
    public void Complete_ShouldFail_WhenADeliverableIsOpen()
    {
        // Arrange
        var actor = AnAuthorizedActor();
        var statuses = new ProjectDeliverableStatuses();
        var project = _projectFaker.AsActive(_dateTimeProvider, Guid.NewGuid());
        var accepted = project.AddDeliverable(actor, NoProjectAncestry(), "Portal", null, null, null, null, statuses.NotStarted, _dateTimeProvider.Now).Value;
        project.AddDeliverable(actor, NoProjectAncestry(), "Reports", null, null, null, null, statuses.NotStarted, _dateTimeProvider.Now);
        project.ChangeDeliverableStatus(actor, NoProjectAncestry(), accepted.Id, statuses.Accepted, null, _dateTimeProvider.Now);

        // Act
        var result = project.Complete(actor, NoProjectAncestry(), _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("A deliverable is still open. Accept or descope it before completing the project.");
        project.Status.Should().Be(ProjectStatus.Active);
    }

    [Fact]
    public void Complete_ShouldSucceed_WhenEveryDeliverableIsAcceptedOrDescoped()
    {
        // Arrange
        var actor = AnAuthorizedActor();
        var statuses = new ProjectDeliverableStatuses();
        var project = _projectFaker.AsActive(_dateTimeProvider, Guid.NewGuid());
        var accepted = project.AddDeliverable(actor, NoProjectAncestry(), "Portal", null, null, null, null, statuses.NotStarted, _dateTimeProvider.Now).Value;
        var descoped = project.AddDeliverable(actor, NoProjectAncestry(), "Reports", null, null, null, null, statuses.NotStarted, _dateTimeProvider.Now).Value;
        project.ChangeDeliverableStatus(actor, NoProjectAncestry(), accepted.Id, statuses.Accepted, null, _dateTimeProvider.Now);
        project.ChangeDeliverableStatus(actor, NoProjectAncestry(), descoped.Id, statuses.Descoped, "Moved to phase two", _dateTimeProvider.Now);

        // Act
        var result = project.Complete(actor, NoProjectAncestry(), _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.Status.Should().Be(ProjectStatus.Completed);
    }

    [Fact]
    public void Revision_ShouldAdvance_WithEachRecordChangeButNotWithNoOps()
    {
        // Arrange
        var project = _projectFaker.AsActive(_dateTimeProvider, Guid.NewGuid());
        var newRange = new LocalDateRange(project.DateRange!.Start, project.DateRange.End.PlusDays(7));

        // Act
        project.UpdateTimeline(AnAuthorizedActor(), NoProjectAncestry(), newRange, _dateTimeProvider.Now);
        project.UpdateTimeline(AnAuthorizedActor(), NoProjectAncestry(), newRange, _dateTimeProvider.Now);
        project.Cancel(AnAuthorizedActor(), NoProjectAncestry(), _dateTimeProvider.Now);

        // Assert
        project.Revision.Should().Be(2);
        project.IsAtRevision(2).Should().BeTrue();
    }

    [Fact]
    public void Cancel_ShouldCancelActiveProjectSuccessfully()
    {
        // Arrange
        var project = _projectFaker.AsActive(_dateTimeProvider, Guid.NewGuid());

        // Act
        var result = project.Cancel(AnAuthorizedActor(), NoProjectAncestry(), _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.Status.Should().Be(ProjectStatus.Canceled);
    }

    [Fact]
    public void Cancel_ShouldFail_WhenProjectIsAlreadyCompletedOrCanceled()
    {
        // Arrange
        var project = _projectFaker.AsCanceled(_dateTimeProvider, Guid.NewGuid());
        var endDate = _dateTimeProvider.Now.InUtc().Date.PlusDays(10);

        // Act
        var result = project.Cancel(AnAuthorizedActor(), NoProjectAncestry(), _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("The project is already completed or canceled.");
    }

    #endregion Lifecycle Tests

    #region Status History Tests

    [Fact]
    public void Create_ShouldRecordInitialStatusHistoryRow()
    {
        // Arrange
        var actor = Guid.NewGuid().AsActorForUser("user-1");

        // Act
        var project = Project.Create("Apollo", "Apollo description", new ProjectKey("APOLLO"), 1, null, Guid.NewGuid(), 1000d, null, null, null, null, null, _dateTimeProvider.Now, actor);

        // Assert
        var entry = project.StatusHistory.Should().ContainSingle().Subject;
        entry.FromStatus.Should().BeNull();
        entry.ToStatus.Should().Be(ProjectStatus.Proposed);
        entry.ChangedByUserId.Should().Be("user-1");
        entry.ChangedByEmployeeId.Should().Be(actor.EmployeeId);
        entry.ChangedOn.Should().Be(_dateTimeProvider.Now);
        entry.Source.Should().Be(ProjectStatusHistorySource.Recorded);
    }

    [Fact]
    public void Approve_ShouldRecordStatusHistoryRow()
    {
        // Arrange
        var project = _projectFaker.Generate();
        var lifecycle = new ProjectLifecycleFaker().AsActiveWithStages(("Plan", "Plan stage"));
        project.AssignLifecycle(AnAuthorizedActor(), NoProjectAncestry(), lifecycle, _dateTimeProvider.Now);
        var actor = Guid.NewGuid().AsPpmAdministrator();

        // Act
        var result = project.Approve(actor, NoProjectAncestry(), _dateTimeProvider.Now, "Funding secured");

        // Assert
        result.IsSuccess.Should().BeTrue();
        var entry = project.StatusHistory.Should().ContainSingle().Subject;
        entry.FromStatus.Should().Be(ProjectStatus.Proposed);
        entry.ToStatus.Should().Be(ProjectStatus.Approved);
        entry.ChangedByUserId.Should().Be(actor.UserId);
        entry.ChangedByEmployeeId.Should().Be(actor.EmployeeId);
        entry.Reason.Should().Be("Funding secured");
        entry.Source.Should().Be(ProjectStatusHistorySource.Recorded);
    }

    [Fact]
    public void Activate_ShouldRecordStatusHistoryRow()
    {
        // Arrange
        var project = _projectFaker.AsApproved(_dateTimeProvider, Guid.NewGuid());

        // Act
        var result = project.Activate(AnAuthorizedActor(), NoProjectAncestry(), _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var entry = project.StatusHistory.Should().ContainSingle().Subject;
        entry.FromStatus.Should().Be(ProjectStatus.Approved);
        entry.ToStatus.Should().Be(ProjectStatus.Active);
        entry.Reason.Should().BeNull();
    }

    [Fact]
    public void Complete_ShouldRecordStatusHistoryRow()
    {
        // Arrange
        var project = _projectFaker.AsActive(_dateTimeProvider, Guid.NewGuid());

        // Act
        var result = project.Complete(AnAuthorizedActor(), NoProjectAncestry(), _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var entry = project.StatusHistory.Should().ContainSingle().Subject;
        entry.FromStatus.Should().Be(ProjectStatus.Active);
        entry.ToStatus.Should().Be(ProjectStatus.Completed);
    }

    [Fact]
    public void Cancel_ShouldRecordStatusHistoryRow()
    {
        // Arrange
        var project = _projectFaker.AsActive(_dateTimeProvider, Guid.NewGuid());

        // Act
        var result = project.Cancel(AnAuthorizedActor(), NoProjectAncestry(), _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var entry = project.StatusHistory.Should().ContainSingle().Subject;
        entry.FromStatus.Should().Be(ProjectStatus.Active);
        entry.ToStatus.Should().Be(ProjectStatus.Canceled);
    }

    [Fact]
    public void StatusHistory_ShouldRecordEveryTransition_InOrder()
    {
        // Arrange
        var project = _projectFaker.WithDateRange(new LocalDateRange(_dateTimeProvider.Now.InUtc().Date, _dateTimeProvider.Now.InUtc().Date.PlusMonths(3))).Generate();
        var lifecycle = new ProjectLifecycleFaker().AsActiveWithStages(("Plan", "Plan stage"));
        project.AssignLifecycle(AnAuthorizedActor(), NoProjectAncestry(), lifecycle, _dateTimeProvider.Now);

        // Act
        project.Approve(AnAuthorizedActor(), NoProjectAncestry(), _dateTimeProvider.Now);
        project.Activate(AnAuthorizedActor(), NoProjectAncestry(), _dateTimeProvider.Now);
        project.Complete(AnAuthorizedActor(), NoProjectAncestry(), _dateTimeProvider.Now);

        // Assert
        project.StatusHistory.Select(h => (h.FromStatus, h.ToStatus)).Should().Equal(
            (ProjectStatus.Proposed, ProjectStatus.Approved),
            (ProjectStatus.Approved, ProjectStatus.Active),
            (ProjectStatus.Active, ProjectStatus.Completed));
        project.Status.Should().Be(project.StatusHistory.Last().ToStatus);
    }

    [Fact]
    public void StatusHistory_ShouldNotRecord_WhenTransitionIsRejectedByAGuard()
    {
        // Arrange
        var project = _projectFaker.AsActive(_dateTimeProvider, Guid.NewGuid());

        // Act
        var result = project.Approve(AnAuthorizedActor(), NoProjectAncestry(), _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        project.StatusHistory.Should().BeEmpty();
        project.Status.Should().Be(ProjectStatus.Active);
    }

    [Fact]
    public void StatusHistory_ShouldNotRecord_WhenActorIsNotAuthorized()
    {
        // Arrange
        var project = _projectFaker.AsActive(_dateTimeProvider, Guid.NewGuid());

        // Act
        var result = project.Cancel(AnUnauthorizedActor(), NoProjectAncestry(), _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        project.StatusHistory.Should().BeEmpty();
        project.Status.Should().Be(ProjectStatus.Active);
    }

    [Theory]
    [InlineData(ProjectStatus.Approved)]
    [InlineData(ProjectStatus.Active)]
    [InlineData(ProjectStatus.Completed)]
    [InlineData(ProjectStatus.Canceled)]
    public void StatusHistory_ShouldNotRecordANoOpTransition_WhenTheProjectIsAlreadyInTheTargetStatus(
        ProjectStatus status)
    {
        // Arrange
        var project = _projectFaker
            .WithStatus(status)
            .WithDateRange(new LocalDateRange(_dateTimeProvider.Now.InUtc().Date, _dateTimeProvider.Now.InUtc().Date.PlusMonths(3)))
            .Generate();

        // Act
        var result = status switch
        {
            ProjectStatus.Approved => project.Approve(AnAuthorizedActor(), NoProjectAncestry(), _dateTimeProvider.Now),
            ProjectStatus.Active => project.Activate(AnAuthorizedActor(), NoProjectAncestry(), _dateTimeProvider.Now),
            ProjectStatus.Completed => project.Complete(AnAuthorizedActor(), NoProjectAncestry(), _dateTimeProvider.Now),
            _ => project.Cancel(AnAuthorizedActor(), NoProjectAncestry(), _dateTimeProvider.Now),
        };

        // Assert
        result.IsFailure.Should().BeTrue();
        project.StatusHistory.Should().BeEmpty();
        project.Status.Should().Be(status);
        project.StatusTransitionCount.Should().Be(0);
    }

    [Theory]
    [InlineData(ProjectStatus.Proposed)]
    [InlineData(ProjectStatus.Approved)]
    [InlineData(ProjectStatus.Active)]
    [InlineData(ProjectStatus.Completed)]
    [InlineData(ProjectStatus.Canceled)]
    public void StatusTransitionCount_ShouldNotAdvance_WhenRecordingTheTransitionThrows(ProjectStatus status)
    {
        // Arrange
        var project = _projectFaker
            .WithStatus(status)
            .WithDateRange(ADeliveredDateRange())
            .WithProjectLifecycleId(Guid.NewGuid())
            .Generate();

        var countBefore = project.StatusTransitionCount;

        // Act
        var result = project.RevertStatus(
            AnAuthorizedActor(), NoProjectAncestry(), status, ARevertReason, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        project.StatusTransitionCount.Should().Be(countBefore);
        project.StatusTransitionCount.Should().Be(project.StatusHistory.Count);
    }

    [Fact]
    public void StatusTransitionCount_ShouldAlwaysEqualTheHistoryCount_AfterAMixOfAcceptedAndRejectedTransitions()
    {
        // Arrange
        var project = _projectFaker
            .WithStatus(ProjectStatus.Proposed)
            .WithDateRange(ADeliveredDateRange())
            .WithProjectLifecycleId(Guid.NewGuid())
            .Generate();

        // Act
        project.Complete(AnAuthorizedActor(), NoProjectAncestry(), _dateTimeProvider.Now);   // rejected
        project.Approve(AnAuthorizedActor(), NoProjectAncestry(), _dateTimeProvider.Now);    // accepted
        project.Approve(AnAuthorizedActor(), NoProjectAncestry(), _dateTimeProvider.Now);    // rejected
        project.Activate(AnAuthorizedActor(), NoProjectAncestry(), _dateTimeProvider.Now);   // accepted
        project.RevertStatus(AnAuthorizedActor(), NoProjectAncestry(), ProjectStatus.Active,
            ARevertReason, _dateTimeProvider.Now);                                           // rejected
        project.RevertStatus(AnAuthorizedActor(), NoProjectAncestry(), ProjectStatus.Approved,
            ARevertReason, _dateTimeProvider.Now);                                           // accepted

        // Assert
        project.StatusHistory.Should().HaveCount(3);
        project.StatusTransitionCount.Should().Be(project.StatusHistory.Count);
        project.StatusHistory.Select(h => h.Sequence).Should().Equal(1, 2, 3);
    }

    [Fact]
    public void StatusHistory_ShouldRecordNoEmployee_ForTheSystemActor()
    {
        // Arrange
        var project = _projectFaker.AsActive(_dateTimeProvider, Guid.NewGuid());

        // Act
        var result = project.Cancel(PpmActor.System, ProjectAncestryRoles.None, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var entry = project.StatusHistory.Should().ContainSingle().Subject;
        entry.ChangedByEmployeeId.Should().BeNull();
        entry.ChangedByUserId.Should().Be(PpmActor.System.UserId);
    }

    #endregion Status History Tests

    #region Revert Status Tests

    private const string ARevertReason = "Closed in error; the remaining scope is being finished.";

    /// <summary>
    /// A date range for projects that have already run. Anything that reached Active or Completed has one
    /// in real data — the domain refuses those transitions without it — but the faker defaults it to null,
    /// so reverting back to Active needs it set explicitly.
    /// </summary>
    private LocalDateRange ADeliveredDateRange()
    {
        var start = _dateTimeProvider.Now.InUtc().Date.PlusDays(-20);

        return new LocalDateRange(start, start.PlusMonths(2));
    }

    [Theory]
    [InlineData(ProjectStatus.Completed, ProjectStatus.Proposed)]
    [InlineData(ProjectStatus.Completed, ProjectStatus.Approved)]
    [InlineData(ProjectStatus.Completed, ProjectStatus.Active)]
    [InlineData(ProjectStatus.Canceled, ProjectStatus.Proposed)]
    [InlineData(ProjectStatus.Canceled, ProjectStatus.Approved)]
    [InlineData(ProjectStatus.Canceled, ProjectStatus.Active)]
    [InlineData(ProjectStatus.Active, ProjectStatus.Proposed)]
    [InlineData(ProjectStatus.Active, ProjectStatus.Approved)]
    [InlineData(ProjectStatus.Approved, ProjectStatus.Proposed)]
    public void RevertStatus_ShouldSucceed_ForEveryBackwardTransition(ProjectStatus from, ProjectStatus to)
    {
        // Arrange — a fully specified project, so every target's entry requirements are met and the test
        // exercises the transition table rather than the gates. The gates have their own tests.
        var project = _projectFaker
            .WithStatus(from)
            .WithDateRange(ADeliveredDateRange())
            .WithProjectLifecycleId(Guid.NewGuid())
            .Generate();

        // Act
        var result = project.RevertStatus(AnAuthorizedActor(), NoProjectAncestry(), to, ARevertReason, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.Status.Should().Be(to);
    }

    [Theory]
    [InlineData(ProjectStatus.Proposed, ProjectStatus.Approved)]
    [InlineData(ProjectStatus.Proposed, ProjectStatus.Active)]
    [InlineData(ProjectStatus.Approved, ProjectStatus.Active)]
    [InlineData(ProjectStatus.Active, ProjectStatus.Completed)]
    [InlineData(ProjectStatus.Active, ProjectStatus.Canceled)]
    [InlineData(ProjectStatus.Completed, ProjectStatus.Canceled)]
    public void RevertStatus_ShouldFail_WhenTheTransitionIsNotBackward(ProjectStatus from, ProjectStatus to)
    {
        // Arrange
        var project = _projectFaker.WithStatus(from).Generate();

        // Act
        var result = project.RevertStatus(AnAuthorizedActor(), NoProjectAncestry(), to, ARevertReason, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        project.Status.Should().Be(from);
    }

    [Theory]
    [InlineData(ProjectStatus.Proposed)]
    [InlineData(ProjectStatus.Approved)]
    [InlineData(ProjectStatus.Active)]
    [InlineData(ProjectStatus.Completed)]
    [InlineData(ProjectStatus.Canceled)]
    public void RevertStatus_ShouldFail_WhenTheTargetIsTheCurrentStatus(ProjectStatus status)
    {
        // Arrange
        var project = _projectFaker.WithStatus(status).Generate();

        // Act
        var result = project.RevertStatus(AnAuthorizedActor(), NoProjectAncestry(), status, ARevertReason, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        project.StatusHistory.Should().BeEmpty();
    }

    [Fact]
    public void RevertStatus_ShouldFail_WhenTheProjectIsProposed()
    {
        // Arrange
        var project = _projectFaker.WithStatus(ProjectStatus.Proposed).Generate();

        // Act
        var result = project.RevertStatus(AnAuthorizedActor(), NoProjectAncestry(), ProjectStatus.Approved, ARevertReason, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("already at the start of its lifecycle");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void RevertStatus_ShouldFail_WhenNoReasonIsGiven(string? reason)
    {
        // Arrange
        var project = _projectFaker.WithStatus(ProjectStatus.Completed).Generate();

        // Act
        var result = project.RevertStatus(AnAuthorizedActor(), NoProjectAncestry(), ProjectStatus.Active, reason!, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("A reason is required to revert a project's status.");
        project.Status.Should().Be(ProjectStatus.Completed);
    }

    [Fact]
    public void RevertStatus_ShouldRecordTheReason_OnTheStatusHistory()
    {
        // Arrange
        var project = _projectFaker
            .WithStatus(ProjectStatus.Completed)
            .WithDateRange(ADeliveredDateRange())
            .Generate();

        // Act
        var result = project.RevertStatus(AnAuthorizedActor(), NoProjectAncestry(), ProjectStatus.Active, "  Funding restored  ", _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var entry = project.StatusHistory.Should().ContainSingle().Subject;
        entry.FromStatus.Should().Be(ProjectStatus.Completed);
        entry.ToStatus.Should().Be(ProjectStatus.Active);
        entry.Reason.Should().Be("Funding restored");
        entry.Source.Should().Be(ProjectStatusHistorySource.Recorded);
    }

    [Fact]
    public void RevertStatus_ShouldFail_WhenTheParentProgramIsClosed()
    {
        // Arrange
        var program = new ProgramFaker().WithStatus(ProgramStatus.Completed).Generate();
        var project = _projectFaker
            .WithStatus(ProjectStatus.Completed)
            .WithProgram(program)
            .Generate();

        // Act
        var result = project.RevertStatus(AnAuthorizedActor(), NoProjectAncestry(), ProjectStatus.Active, ARevertReason, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("closed program");
        project.Status.Should().Be(ProjectStatus.Completed);
    }

    [Theory]
    [InlineData(ProjectPortfolioStatus.Closed)]
    [InlineData(ProjectPortfolioStatus.Archived)]
    public void RevertStatus_ShouldFail_WhenTheParentPortfolioIsClosed(ProjectPortfolioStatus portfolioStatus)
    {
        // Arrange
        var portfolio = new ProjectPortfolioFaker().WithStatus(portfolioStatus).Generate();
        var project = _projectFaker
            .WithStatus(ProjectStatus.Completed)
            .WithPortfolio(portfolio)
            .Generate();

        // Act
        var result = project.RevertStatus(AnAuthorizedActor(), NoProjectAncestry(), ProjectStatus.Active, ARevertReason, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("closed portfolio");
        project.Status.Should().Be(ProjectStatus.Completed);
    }

    // A status has the same entry requirements however it is reached. Cancelling straight from Proposed is
    // legal, so a canceled project may never have had a lifecycle or a timeline — and reverting it must not
    // become a way around the gates Approve and Activate enforce.

    [Fact]
    public void RevertStatus_ShouldFail_WhenRevertingToActiveWithoutDates()
    {
        // Arrange
        var project = _projectFaker
            .WithStatus(ProjectStatus.Canceled)
            .WithDateRange(null)
            .Generate();

        // Act
        var result = project.RevertStatus(AnAuthorizedActor(), NoProjectAncestry(), ProjectStatus.Active, ARevertReason, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("start and end date");
        project.Status.Should().Be(ProjectStatus.Canceled);
    }

    [Fact]
    public void RevertStatus_ShouldFail_WhenRevertingToApprovedWithoutALifecycle()
    {
        // Arrange — the faker assigns no lifecycle, matching a project cancelled straight from Proposed.
        var project = _projectFaker
            .WithStatus(ProjectStatus.Canceled)
            .WithDateRange(ADeliveredDateRange())
            .Generate();

        // Act
        var result = project.RevertStatus(AnAuthorizedActor(), NoProjectAncestry(), ProjectStatus.Approved, ARevertReason, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("lifecycle");
        project.Status.Should().Be(ProjectStatus.Canceled);
    }

    [Fact]
    public void RevertStatus_ShouldSucceed_WhenRevertingToProposedWithNeitherLifecycleNorDates()
    {
        // Arrange — Proposed has no entry requirements, so it stays available to a bare canceled project.
        var project = _projectFaker
            .WithStatus(ProjectStatus.Canceled)
            .WithDateRange(null)
            .Generate();

        // Act
        var result = project.RevertStatus(AnAuthorizedActor(), NoProjectAncestry(), ProjectStatus.Proposed, ARevertReason, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.Status.Should().Be(ProjectStatus.Proposed);
    }

    [Fact]
    public void RevertableStatuses_ShouldOfferOnlyProposed_ForAProjectCancelledFromProposed()
    {
        // Arrange
        var project = _projectFaker
            .WithStatus(ProjectStatus.Canceled)
            .WithDateRange(null)
            .Generate();

        // Act
        var targets = project.RevertableStatuses();

        // Assert — the UI offers this list, so it must not include a target the aggregate would reject.
        targets.Should().Equal(ProjectStatus.Proposed);
    }

    [Fact]
    public void RevertableStatuses_ShouldOfferEveryTargetTheProjectQualifiesFor()
    {
        // Arrange
        var project = _projectFaker
            .WithStatus(ProjectStatus.Completed)
            .WithDateRange(ADeliveredDateRange())
            .WithProjectLifecycleId(Guid.NewGuid())
            .Generate();

        // Act
        var targets = project.RevertableStatuses();

        // Assert
        targets.Should().Equal(ProjectStatus.Proposed, ProjectStatus.Approved, ProjectStatus.Active);
    }

    [Fact]
    public void RevertableStatuses_ShouldOnlyOfferTargetsThatActuallySucceed()
    {
        // Arrange — a canceled project with a timeline but no lifecycle: Active qualifies, Approved does not.
        var project = _projectFaker
            .WithStatus(ProjectStatus.Canceled)
            .WithDateRange(ADeliveredDateRange())
            .Generate();

        var offered = project.RevertableStatuses();

        // Act / Assert — every offered target must be accepted, and the excluded one must be rejected.
        offered.Should().Equal(ProjectStatus.Proposed, ProjectStatus.Active);

        foreach (var target in offered)
        {
            var candidate = _projectFaker
                .WithStatus(ProjectStatus.Canceled)
                .WithDateRange(ADeliveredDateRange())
                .Generate();

            candidate.RevertStatus(AnAuthorizedActor(), NoProjectAncestry(), target, ARevertReason, _dateTimeProvider.Now)
                .IsSuccess.Should().BeTrue($"{target} was offered as revertable");
        }

        var notOffered = _projectFaker
            .WithStatus(ProjectStatus.Canceled)
            .WithDateRange(ADeliveredDateRange())
            .Generate();

        notOffered.RevertStatus(AnAuthorizedActor(), NoProjectAncestry(), ProjectStatus.Approved, ARevertReason, _dateTimeProvider.Now)
            .IsFailure.Should().BeTrue("Approved was not offered, so it must be rejected");
    }

    [Fact]
    public void RevertStatus_ShouldContinueTheStatusHistorySequence()
    {
        // Arrange
        var project = _projectFaker
            .WithStatus(ProjectStatus.Proposed)
            .WithDateRange(ADeliveredDateRange())
            .Generate();
        var lifecycle = new ProjectLifecycleFaker().AsActiveWithStages(("Delivery", "Delivery stage"));
        project.AssignLifecycle(AnAuthorizedActor(), NoProjectAncestry(), lifecycle, _dateTimeProvider.Now);
        project.Approve(AnAuthorizedActor(), NoProjectAncestry(), _dateTimeProvider.Now);
        project.Activate(AnAuthorizedActor(), NoProjectAncestry(), _dateTimeProvider.Now);
        project.Complete(AnAuthorizedActor(), NoProjectAncestry(), _dateTimeProvider.Now);

        // Act
        var result = project.RevertStatus(AnAuthorizedActor(), NoProjectAncestry(), ProjectStatus.Active, ARevertReason, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.StatusHistory.Select(h => h.Sequence).Should().Equal(1, 2, 3, 4);
        // A revisited status must not restart or reuse a sequence — that is what lets the history be
        // ordered once a project can enter the same status twice.
        project.StatusHistory.Select(h => h.Sequence).Should().OnlyHaveUniqueItems();
        // The counter is what supplies the next sequence, so it has to keep pace with the rows.
        project.StatusTransitionCount.Should().Be(project.StatusHistory.Count);
    }

    [Fact]
    public void StatusTransitionCount_ShouldMatchTheHistory_AcrossEveryTransitionPath()
    {
        // Arrange — Create writes the origin row outside ChangeStatus, so it is included here to pin that
        // both paths maintain the count.
        var project = Project.Create(
            "Counted", "Keeps its transition count in step", new ProjectKey("COUNT"), 1,
            new LocalDateRange(_dateTimeProvider.Now.InUtc().Date.PlusDays(-20), _dateTimeProvider.Now.InUtc().Date.PlusMonths(2)),
            Guid.NewGuid(), rank: 1, programId: null, businessCase: null, expectedBenefits: null,
            roles: null, strategicThemes: null, timestamp: _dateTimeProvider.Now, actor: PpmActor.System);

        var lifecycle = new ProjectLifecycleFaker().AsActiveWithStages(("Delivery", "Delivery stage"));
        project.AssignLifecycle(PpmActor.System, NoProjectAncestry(), lifecycle, _dateTimeProvider.Now);

        project.StatusTransitionCount.Should().Be(project.StatusHistory.Count);

        // Act — walk forward through every transition, then back, then forward again.
        project.Approve(PpmActor.System, NoProjectAncestry(), _dateTimeProvider.Now);
        project.Activate(PpmActor.System, NoProjectAncestry(), _dateTimeProvider.Now);
        project.Complete(PpmActor.System, NoProjectAncestry(), _dateTimeProvider.Now);
        project.RevertStatus(PpmActor.System, NoProjectAncestry(), ProjectStatus.Active, ARevertReason, _dateTimeProvider.Now);
        project.Cancel(PpmActor.System, NoProjectAncestry(), _dateTimeProvider.Now);

        // Assert — the count is what the next sequence is taken from, so a path that appended a row
        // without incrementing it would hand out a sequence already in use.
        project.StatusTransitionCount.Should().Be(project.StatusHistory.Count);
        project.StatusHistory.Select(h => h.Sequence).Should().Equal(1, 2, 3, 4, 5, 6);
    }

    [Fact]
    public void CanBeDeleted_ShouldBeFalse_WhenTheProjectWasRevertedToProposed()
    {
        // Arrange
        var project = _projectFaker
            .WithStatus(ProjectStatus.Proposed)
            .WithDateRange(ADeliveredDateRange())
            .Generate();
        project.CanBeDeleted().Should().BeTrue();

        var lifecycle = new ProjectLifecycleFaker().AsActiveWithStages(("Delivery", "Delivery stage"));
        project.AssignLifecycle(AnAuthorizedActor(), NoProjectAncestry(), lifecycle, _dateTimeProvider.Now);
        project.Approve(AnAuthorizedActor(), NoProjectAncestry(), _dateTimeProvider.Now);
        project.Activate(AnAuthorizedActor(), NoProjectAncestry(), _dateTimeProvider.Now);

        // Act
        var result = project.RevertStatus(AnAuthorizedActor(), NoProjectAncestry(), ProjectStatus.Proposed, ARevertReason, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.Status.Should().Be(ProjectStatus.Proposed);
        // Deleting would take the status history with it, so a project that has run stays undeletable.
        project.CanBeDeleted().Should().BeFalse();
    }

    [Fact]
    public void RevertStatus_ShouldSucceed_WhenActorIsProjectOwner()
    {
        // Arrange
        var employeeId = Guid.NewGuid();
        var project = _projectFaker
            .WithStatus(ProjectStatus.Completed)
            .WithDateRange(ADeliveredDateRange())
            .WithOwner(employeeId)
            .Generate();

        // Act
        var result = project.RevertStatus(employeeId.AsActor(), NoProjectAncestry(), ProjectStatus.Active, ARevertReason, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.Status.Should().Be(ProjectStatus.Active);
    }

    [Fact]
    public void RevertStatus_ShouldSucceed_WhenActorIsProjectManager()
    {
        // Arrange
        var employeeId = Guid.NewGuid();
        var project = _projectFaker
            .WithStatus(ProjectStatus.Completed)
            .WithDateRange(ADeliveredDateRange())
            .WithRoles(new Dictionary<ProjectRole, HashSet<Guid>> { [ProjectRole.Manager] = [employeeId] })
            .Generate();

        // Act
        var result = project.RevertStatus(employeeId.AsActor(), NoProjectAncestry(), ProjectStatus.Active, ARevertReason, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.Status.Should().Be(ProjectStatus.Active);
    }

    [Fact]
    public void RevertStatus_ShouldFail_WhenActorHoldsNoRole()
    {
        // Arrange
        var project = _projectFaker.WithStatus(ProjectStatus.Completed).Generate();

        // Act
        var result = project.RevertStatus(AnUnauthorizedActor(), NoProjectAncestry(), ProjectStatus.Active, ARevertReason, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        project.Status.Should().Be(ProjectStatus.Completed);
    }

    [Fact]
    public void RevertStatus_ShouldFail_WhenActorIsOnlyASponsor()
    {
        // Arrange
        var employeeId = Guid.NewGuid();
        var project = _projectFaker
            .WithStatus(ProjectStatus.Completed)
            .WithRoles(new Dictionary<ProjectRole, HashSet<Guid>> { [ProjectRole.Sponsor] = [employeeId] })
            .Generate();

        // Act
        var result = project.RevertStatus(employeeId.AsActor(), NoProjectAncestry(), ProjectStatus.Active, ARevertReason, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        project.Status.Should().Be(ProjectStatus.Completed);
    }

    #endregion Revert Status Tests

    #region Authorization Tests

    // Delivery leadership is required to manage a project: Owner/Manager on the project itself, on the
    // parent portfolio, or on the parent program. Sponsors are excluded. The domain-wide PPM administrator
    // grant substitutes for all of it. These tests pin that rule on every gated operation: the Update
    // permission alone is never enough, not even to write yourself in as Owner.

    [Fact]
    public void Cancel_ShouldSucceed_WhenActorIsProjectOwner()
    {
        // Arrange
        var employeeId = Guid.NewGuid();
        var project = _projectFaker
            .WithStatus(ProjectStatus.Active)
            .WithOwner(employeeId)
            .Generate();

        // Act
        var result = project.Cancel(employeeId.AsActor(), NoProjectAncestry(), _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.Status.Should().Be(ProjectStatus.Canceled);
    }

    [Fact]
    public void Cancel_ShouldSucceed_WhenActorIsProjectManager()
    {
        // Arrange
        var employeeId = Guid.NewGuid();
        var project = _projectFaker
            .WithStatus(ProjectStatus.Active)
            .WithRoles(new Dictionary<ProjectRole, HashSet<Guid>> { [ProjectRole.Manager] = [employeeId] })
            .Generate();

        // Act
        var result = project.Cancel(employeeId.AsActor(), NoProjectAncestry(), _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Cancel_ShouldFail_WhenActorHoldsNoRole()
    {
        // Arrange
        var project = _projectFaker.WithStatus(ProjectStatus.Active).Generate();

        // Act
        var result = project.Cancel(AnUnauthorizedActor(), NoProjectAncestry(), _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("not authorized");
        project.Status.Should().Be(ProjectStatus.Active);
    }

    [Fact]
    public void Cancel_ShouldFail_WhenActorIsOnlyASponsor()
    {
        // Arrange — sponsors fund and oversee but do not run delivery.
        var employeeId = Guid.NewGuid();
        var project = _projectFaker
            .WithStatus(ProjectStatus.Active)
            .WithSponsor(employeeId)
            .Generate();

        // Act
        var result = project.Cancel(employeeId.AsActor(), NoProjectAncestry(), _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("not authorized");
        project.Status.Should().Be(ProjectStatus.Active);
    }

    [Fact]
    public void Cancel_ShouldSucceed_WhenActorIsPortfolioOwner()
    {
        // Arrange — leadership inherits downward from the parent portfolio.
        var employeeId = Guid.NewGuid();
        var portfolioId = Guid.NewGuid();
        var project = _projectFaker.WithStatus(ProjectStatus.Active).WithPortfolioId(portfolioId).Generate();
        var ancestry = PpmActorDataExtensions.WithPortfolioRole(portfolioId, employeeId, ProjectPortfolioRole.Owner);

        // Act
        var result = project.Cancel(employeeId.AsActor(), ancestry, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.Status.Should().Be(ProjectStatus.Canceled);
    }

    [Fact]
    public void Cancel_ShouldSucceed_WhenActorIsProgramManager()
    {
        // Arrange — leadership also inherits from the parent program when one is assigned.
        var employeeId = Guid.NewGuid();
        var programId = Guid.NewGuid();
        var project = _projectFaker.WithStatus(ProjectStatus.Active).WithProgramId(programId).Generate();
        var ancestry = PpmActorDataExtensions.WithProgramRole(programId, employeeId, ProgramRole.Manager);

        // Act
        var result = project.Cancel(employeeId.AsActor(), ancestry, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Cancel_ShouldFail_WhenActorIsOnlyAPortfolioSponsor()
    {
        // Arrange
        var employeeId = Guid.NewGuid();
        var portfolioId = Guid.NewGuid();
        var project = _projectFaker.WithStatus(ProjectStatus.Active).WithPortfolioId(portfolioId).Generate();
        var ancestry = PpmActorDataExtensions.WithPortfolioRole(portfolioId, employeeId, ProjectPortfolioRole.Sponsor);

        // Act
        var result = project.Cancel(employeeId.AsActor(), ancestry, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("not authorized");
    }

    [Fact]
    public void Cancel_ShouldSucceed_WhenActorIsPpmAdministratorWithNoMembership()
    {
        // Arrange — the administrator grant is the escape hatch for staff outside the delivery hierarchy.
        var employeeId = Guid.NewGuid();
        var project = _projectFaker.WithStatus(ProjectStatus.Active).Generate();

        // Act
        var result = project.Cancel(employeeId.AsPpmAdministrator(), NoProjectAncestry(), _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.Status.Should().Be(ProjectStatus.Canceled);
    }

    [Fact]
    public void Approve_ShouldFail_WhenActorHoldsNoRole()
    {
        // Arrange
        var project = _projectFaker.Generate();
        project.AssignLifecycle(AnAuthorizedActor(), NoProjectAncestry(), new ProjectLifecycleFaker().AsActiveWithStages(("Plan", "Plan stage")), _dateTimeProvider.Now);

        // Act
        var result = project.Approve(AnUnauthorizedActor(), NoProjectAncestry(), _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("not authorized");
        project.Status.Should().Be(ProjectStatus.Proposed);
    }

    [Fact]
    public void Activate_ShouldFail_WhenActorHoldsNoRole()
    {
        // Arrange
        var dateRange = new LocalDateRange(_dateTimeProvider.Now.InUtc().Date, _dateTimeProvider.Now.InUtc().Date.PlusMonths(3));
        var project = _projectFaker.WithDateRange(dateRange).Generate();

        // Act
        var result = project.Activate(AnUnauthorizedActor(), NoProjectAncestry(), _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("not authorized");
        project.Status.Should().Be(ProjectStatus.Proposed);
    }

    [Fact]
    public void Complete_ShouldFail_WhenActorHoldsNoRole()
    {
        // Arrange
        var project = _projectFaker.AsActive(_dateTimeProvider, Guid.NewGuid());

        // Act
        var result = project.Complete(AnUnauthorizedActor(), NoProjectAncestry(), _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("not authorized");
        project.Status.Should().Be(ProjectStatus.Active);
    }

    [Fact]
    public void UpdateRoles_ShouldFail_WhenActorHoldsNoRole()
    {
        // Arrange — the privilege-escalation case: without this guard, anyone holding the Update permission
        // could write themselves in as Owner and then manage the project freely.
        var attackerId = Guid.NewGuid();
        var project = _projectFaker.WithStatus(ProjectStatus.Active).Generate();
        var grabOwnership = new Dictionary<ProjectRole, HashSet<Guid>> { [ProjectRole.Owner] = [attackerId] };

        // Act
        var result = project.UpdateRoles(attackerId.AsActor(), NoProjectAncestry(), grabOwnership, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("not authorized");
        project.Roles.Should().BeEmpty();
    }

    [Fact]
    public void UpdateDetails_ShouldFail_WhenActorHoldsNoRole()
    {
        // Arrange
        var project = _projectFaker.WithName("Original").Generate();

        // Act
        var result = project.UpdateDetails(
            AnUnauthorizedActor(), NoProjectAncestry(), "Renamed", "New description", null, null, 1, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("not authorized");
        project.Name.Should().Be("Original");
    }

    [Fact]
    public void UpdateTimeline_ShouldFail_WhenActorHoldsNoRole()
    {
        // Arrange — timelines are gated because lifecycle guards read them.
        var project = _projectFaker.WithDateRange(null).Generate();
        var newRange = new LocalDateRange(_dateTimeProvider.Now.InUtc().Date, _dateTimeProvider.Now.InUtc().Date.PlusMonths(1));

        // Act
        var result = project.UpdateTimeline(AnUnauthorizedActor(), NoProjectAncestry(), newRange, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("not authorized");
        project.DateRange.Should().BeNull();
    }

    [Fact]
    public void CanManageProject_ShouldReturnTrue_ForPpmAdministrator()
    {
        // Arrange
        var project = _projectFaker.Generate();

        // Act
        var canManage = project.CanManageProject(Guid.NewGuid().AsPpmAdministrator(), NoProjectAncestry());

        // Assert
        canManage.Should().BeTrue();
    }

    [Fact]
    public void CanManageProject_ShouldReturnFalse_ForNonMember()
    {
        // Arrange
        var project = _projectFaker.Generate();

        // Act
        var canManage = project.CanManageProject(AnUnauthorizedActor(), NoProjectAncestry());

        // Assert
        canManage.Should().BeFalse();
    }

    // The remaining mutating operations carry the same rule. Each gets its own test, since dropping the
    // guard from any one of them would fail no other test.

    [Fact]
    public void UpdateStrategicThemes_ShouldFail_WhenActorHoldsNoRole()
    {
        // Arrange
        var project = _projectFaker.Generate();
        project.ClearDomainEvents();

        // Act
        var result = project.UpdateStrategicThemes(
            AnUnauthorizedActor(), NoProjectAncestry(), [Guid.NewGuid()], _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("not authorized");
        project.StrategicThemeTags.Should().BeEmpty();
        project.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void ChangeKey_ShouldFail_WhenActorHoldsNoRole()
    {
        // Arrange
        var project = _projectFaker.WithKey(new ProjectKey("ORIG")).Generate();

        // Act
        var result = project.ChangeKey(
            AnUnauthorizedActor(), NoProjectAncestry(), new ProjectKey("HIJACK"), _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("not authorized");
        project.Key.Value.Should().Be("ORIG");
    }

    [Fact]
    public void ChangeKey_ShouldSucceed_WhenActorIsProjectOwner()
    {
        // Arrange
        var employeeId = Guid.NewGuid();
        var project = _projectFaker.WithKey(new ProjectKey("ORIG")).WithOwner(employeeId).Generate();

        // Act
        var result = project.ChangeKey(
            employeeId.AsActor(), NoProjectAncestry(), new ProjectKey("NEWKEY"), _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.Key.Value.Should().Be("NEWKEY");
    }

    [Fact]
    public void ChangeKey_ShouldSucceed_WhenActorIsPortfolioOwner()
    {
        // Arrange — leadership inherits downward.
        var employeeId = Guid.NewGuid();
        var portfolioId = Guid.NewGuid();
        var project = _projectFaker.WithKey(new ProjectKey("ORIG")).WithPortfolioId(portfolioId).Generate();
        var ancestry = PpmActorDataExtensions.WithPortfolioRole(portfolioId, employeeId, ProjectPortfolioRole.Owner);

        // Act
        var result = project.ChangeKey(
            employeeId.AsActor(), ancestry, new ProjectKey("NEWKEY"), _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.Key.Value.Should().Be("NEWKEY");
    }

    [Fact]
    public void AssignLifecycle_ShouldFail_WhenActorHoldsNoRole()
    {
        // Arrange
        var project = _projectFaker.Generate();
        var lifecycle = new ProjectLifecycleFaker().AsActiveWithStages(("Plan", "Plan stage"));

        // Act
        var result = project.AssignLifecycle(AnUnauthorizedActor(), NoProjectAncestry(), lifecycle, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("not authorized");
        project.ProjectLifecycleId.Should().BeNull();
        project.Stages.Should().BeEmpty();
    }

    [Fact]
    public void AssignLifecycle_ShouldSucceed_WhenActorIsProjectManager()
    {
        // Arrange
        var employeeId = Guid.NewGuid();
        var project = _projectFaker
            .WithRoles(new Dictionary<ProjectRole, HashSet<Guid>> { [ProjectRole.Manager] = [employeeId] })
            .Generate();
        var lifecycle = new ProjectLifecycleFaker().AsActiveWithStages(("Plan", "Plan stage"));

        // Act
        var result = project.AssignLifecycle(employeeId.AsActor(), NoProjectAncestry(), lifecycle, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.ProjectLifecycleId.Should().Be(lifecycle.Id);
    }

    [Fact]
    public void AssignLifecycle_ShouldSucceed_ForPpmAdministratorWithNoMembership()
    {
        // Arrange
        var project = _projectFaker.Generate();
        var lifecycle = new ProjectLifecycleFaker().AsActiveWithStages(("Plan", "Plan stage"));

        // Act
        var result = project.AssignLifecycle(
            Guid.NewGuid().AsPpmAdministrator(), NoProjectAncestry(), lifecycle, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void ChangeLifecycle_ShouldFail_WhenActorHoldsNoRole()
    {
        // Arrange
        var project = _projectFaker.Generate();
        var original = new ProjectLifecycleFaker().AsActiveWithStages(("Plan", "Plan stage"));
        project.AssignLifecycle(AnAuthorizedActor(), NoProjectAncestry(), original, _dateTimeProvider.Now);

        var replacement = new ProjectLifecycleFaker().AsActiveWithStages(("Discover", "Discovery stage"));
        var stageMapping = project.Stages.ToDictionary(p => p.Id, _ => replacement.Stages.First().Id);

        // Act
        var result = project.ChangeLifecycle(
            AnUnauthorizedActor(), NoProjectAncestry(), replacement, stageMapping, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("not authorized");
        project.ProjectLifecycleId.Should().Be(original.Id);
    }

    [Fact]
    public void ChangeLifecycle_ShouldSucceed_WhenActorIsProjectOwner()
    {
        // Arrange
        var employeeId = Guid.NewGuid();
        var project = _projectFaker.WithOwner(employeeId).Generate();
        var original = new ProjectLifecycleFaker().AsActiveWithStages(("Plan", "Plan stage"));
        project.AssignLifecycle(employeeId.AsActor(), NoProjectAncestry(), original, _dateTimeProvider.Now);

        var replacement = new ProjectLifecycleFaker().AsActiveWithStages(("Discover", "Discovery stage"));
        var stageMapping = project.Stages.ToDictionary(p => p.Id, _ => replacement.Stages.First().Id);

        // Act
        var result = project.ChangeLifecycle(
            employeeId.AsActor(), NoProjectAncestry(), replacement, stageMapping, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.ProjectLifecycleId.Should().Be(replacement.Id);
    }

    #endregion Authorization Tests

    #region Program Association Tests

    [Fact]
    public void UpdateProgram_ShouldAssociateProjectWithProgramSuccessfully()
    {
        // Arrange
        var project = _projectFaker.Generate();
        var program = Program.Create("Test Program", "Description", null, project.PortfolioId, null, null, EventActor.System, _dateTimeProvider.Now);

        // Act
        var result = project.UpdateProgram(program, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.ProgramId.Should().Be(program.Id);
    }

    [Fact]
    public void UpdateProgram_ShouldFail_WhenProgramIsInDifferentPortfolio()
    {
        // Arrange
        var project = _projectFaker.Generate();
        var portfolioId = Guid.NewGuid();
        var program = Program.Create("Test Program", "Description", null, portfolioId, null, null, EventActor.System, _dateTimeProvider.Now);

        // Act
        var result = project.UpdateProgram(program, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("The project must belong to the same portfolio as the program.");
    }

    [Fact]
    public void UpdateProgram_ShouldRemoveProgramAssociation_WhenNullProgramPassed()
    {
        // Arrange
        var project = _projectFaker.WithProgramId(Guid.NewGuid()).Generate();

        // Act
        var result = project.UpdateProgram(null, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.ProgramId.Should().BeNull();
    }

    [Fact]
    public void UpdateProgram_MovingToAnotherProgram_RaisesAReparentedEventNamingBothPrograms()
    {
        // Arrange
        var previousProgramId = Guid.NewGuid();
        var project = _projectFaker.WithProgramId(previousProgramId).Generate();
        var program = Program.Create("Test Program", "Description", null, project.PortfolioId, null, null, EventActor.System, _dateTimeProvider.Now);

        // Act
        project.UpdateProgram(program, EventActor.System, _dateTimeProvider.Now);

        // Assert
        var raised = project.DomainEvents.OfType<ProjectReparentedEventV2>().Should().ContainSingle().Subject;
        raised.PreviousProgramId.Should().Be(previousProgramId);
        raised.ProgramId.Should().Be(program.Id);
    }

    [Fact]
    public void UpdateProgram_DetachingFromAProgram_RaisesAReparentedEventNamingTheProgramLeft()
    {
        // Arrange
        var previousProgramId = Guid.NewGuid();
        var project = _projectFaker.WithProgramId(previousProgramId).Generate();

        // Act
        project.UpdateProgram(null, EventActor.System, _dateTimeProvider.Now);

        // Assert
        var raised = project.DomainEvents.OfType<ProjectReparentedEventV2>().Should().ContainSingle().Subject;
        raised.PreviousProgramId.Should().Be(previousProgramId);
        raised.ProgramId.Should().BeNull();
    }

    #endregion Program Association Tests

    #region Strategic Theme Management

    [Fact]
    public void UpdateStrategicThemes_ShouldUpdateThemesSuccessfully()
    {
        // Arrange
        var project = _projectFaker.Generate();
        var themes = _themeFaker.Generate(3);

        // Act
        var result = project.UpdateStrategicThemes(AnAuthorizedActor(), NoProjectAncestry(), themes.Select(t => t.Id).ToHashSet(), _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.StrategicThemeTags.Should().HaveCount(3);
        project.StrategicThemeTags.Select(t => t.StrategicThemeId).Should().BeEquivalentTo(themes.Select(t => t.Id));
    }

    [Fact]
    public void UpdateStrategicThemes_ShouldRemoveExistingThemes_WhenNewThemesAreAdded()
    {
        // Arrange
        var project = _projectFaker.Generate();
        var initialThemes = _themeFaker.Generate(2);
        project.UpdateStrategicThemes(AnAuthorizedActor(), NoProjectAncestry(), initialThemes.Select(t => t.Id).ToHashSet(), _dateTimeProvider.Now);

        var newThemes = _themeFaker.Generate(3);

        // Act
        var result = project.UpdateStrategicThemes(AnAuthorizedActor(), NoProjectAncestry(), newThemes.Select(t => t.Id).ToHashSet(), _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.StrategicThemeTags.Should().HaveCount(3);
        project.StrategicThemeTags.Select(t => t.StrategicThemeId).Should().BeEquivalentTo(newThemes.Select(t => t.Id));
    }

    [Fact]
    public void UpdateStrategicThemes_ShouldSucceed_WhenNoChangesAreMade()
    {
        // Arrange
        var project = _projectFaker.Generate();
        var themes = _themeFaker.Generate(2);
        project.UpdateStrategicThemes(AnAuthorizedActor(), NoProjectAncestry(), themes.Select(t => t.Id).ToHashSet(), _dateTimeProvider.Now);

        // Act
        var result = project.UpdateStrategicThemes(AnAuthorizedActor(), NoProjectAncestry(), themes.Select(t => t.Id).ToHashSet(), _dateTimeProvider.Now); // Same themes

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.StrategicThemeTags.Should().HaveCount(2);
    }

    [Fact]
    public void UpdateStrategicThemes_ShouldHandleEmptyListCorrectly()
    {
        // Arrange
        var project = _projectFaker.Generate();
        var initialThemes = _themeFaker.Generate(2);
        project.UpdateStrategicThemes(AnAuthorizedActor(), NoProjectAncestry(), initialThemes.Select(t => t.Id).ToHashSet(), _dateTimeProvider.Now);

        // Act
        var result = project.UpdateStrategicThemes(AnAuthorizedActor(), NoProjectAncestry(), [], _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.StrategicThemeTags.Should().BeEmpty();
    }

    #endregion Strategic Theme Management

    #region Key Management

    [Fact]
    public void ChangeKey_ShouldUpdateProjectKeySuccessfully()
    {
        // Arrange
        var project = _projectFaker.Generate();
        var originalKey = project.Key;
        var newKey = new ProjectKey("NEWPROJ");

        // Act
        var result = project.ChangeKey(AnAuthorizedActor(), NoProjectAncestry(), newKey, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.Key.Should().Be(newKey);
        project.Key.Should().NotBe(originalKey);
    }

    [Fact]
    public void ChangeKey_RaisesAKeyChangedEventCarryingBothKeys()
    {
        // Arrange
        var project = _projectFaker.Generate();
        var originalKey = project.Key;
        var newKey = new ProjectKey("NEWPROJ");

        // Act
        project.ChangeKey(AnAuthorizedActor(), NoProjectAncestry(), newKey, _dateTimeProvider.Now);

        // Assert
        var raised = project.DomainEvents.OfType<ProjectKeyChangedEventV2>().Should().ContainSingle().Subject;
        raised.PreviousKey.Should().Be(originalKey);
        raised.Key.Should().Be(newKey);
    }

    [Fact]
    public void ChangeKey_ShouldBeNoOp_WhenKeyIsUnchanged()
    {
        // Arrange
        var project = _projectFaker.Generate();
        var originalKey = project.Key;

        // Act
        var result = project.ChangeKey(AnAuthorizedActor(), NoProjectAncestry(), originalKey, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.Key.Should().Be(originalKey);
        project.DomainEvents.OfType<ProjectKeyChangedEventV2>().Should().BeEmpty();
    }

    [Fact]
    public void ChangeKey_ShouldUpdateAllTaskKeys_WhenProjectHasTasks()
    {
        // Arrange
        var (project, stages) = CreateProjectWithLifecycle(("Plan", "Planning"));
        var stageId = stages[0].Id;

        var task1 = project.CreateTask(AnAuthorizedActor(), NoProjectAncestry(), 
            nextNumber: 1,
            name: "Task 1",
            description: null,
            type: ProjectTaskType.Task,
            status: Enums.TaskStatus.NotStarted,
            priority: TaskPriority.Medium,
            progress: null,
            parentId: stageId,
            plannedDateRange: null,
            plannedDate: null,
            estimatedEffortHours: null,
            roles: null).Value;

        var task2 = project.CreateTask(AnAuthorizedActor(), NoProjectAncestry(), 
            nextNumber: 2,
            name: "Task 2",
            description: null,
            type: ProjectTaskType.Task,
            status: Enums.TaskStatus.NotStarted,
            priority: TaskPriority.Medium,
            progress: null,
            parentId: stageId,
            plannedDateRange: null,
            plannedDate: null,
            estimatedEffortHours: null,
            roles: null).Value;

        var newKey = new ProjectKey("NEWTASKS");

        // Act
        var result = project.ChangeKey(AnAuthorizedActor(), NoProjectAncestry(), newKey, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.Key.Should().Be(newKey);

        task1.Key.Value.Should().Be($"{newKey.Value}-1");
        task2.Key.Value.Should().Be($"{newKey.Value}-2");
    }

    #endregion Key Management

    #region ChangeTaskPlacement Tests

    [Fact]
    public void ChangeTaskPlacement_ShouldFail_WhenTaskNotFound()
    {
        // Arrange
        var (project, stages) = CreateProjectWithLifecycle(("Plan", "Planning"));
        var nonExistentTaskId = Guid.NewGuid();

        // Act
        var result = project.ChangeTaskPlacement(AnAuthorizedActor(), NoProjectAncestry(), nonExistentTaskId, stages[0].Id, null);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Task not found.");
    }

    [Fact]
    public void ChangeTaskPlacement_ShouldFail_WhenOrderIsZero()
    {
        // Arrange
        var (project, stages) = CreateProjectWithLifecycle(("Plan", "Planning"));
        var stageId = stages[0].Id;
        var task = project.CreateTask(AnAuthorizedActor(), NoProjectAncestry(), 1, "Task 1", null, ProjectTaskType.Task, Enums.TaskStatus.NotStarted, TaskPriority.Medium, null, stageId, null, null, null, null).Value;

        // Act
        var result = project.ChangeTaskPlacement(AnAuthorizedActor(), NoProjectAncestry(), task.Id, stageId, 0);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Order must be greater than zero.");
    }

    [Fact]
    public void ChangeTaskPlacement_ShouldFail_WhenOrderIsNegative()
    {
        // Arrange
        var (project, stages) = CreateProjectWithLifecycle(("Plan", "Planning"));
        var stageId = stages[0].Id;
        var task = project.CreateTask(AnAuthorizedActor(), NoProjectAncestry(), 1, "Task 1", null, ProjectTaskType.Task, Enums.TaskStatus.NotStarted, TaskPriority.Medium, null, stageId, null, null, null, null).Value;

        // Act
        var result = project.ChangeTaskPlacement(AnAuthorizedActor(), NoProjectAncestry(), task.Id, stageId, -1);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Order must be greater than zero.");
    }

    [Fact]
    public void ChangeTaskPlacement_ShouldFail_WhenNewParentNotFound()
    {
        // Arrange
        var (project, stages) = CreateProjectWithLifecycle(("Plan", "Planning"));
        var stageId = stages[0].Id;
        var task = project.CreateTask(AnAuthorizedActor(), NoProjectAncestry(), 1, "Task 1", null, ProjectTaskType.Task, Enums.TaskStatus.NotStarted, TaskPriority.Medium, null, stageId, null, null, null, null).Value;
        var nonExistentParentId = Guid.NewGuid();

        // Act
        var result = project.ChangeTaskPlacement(AnAuthorizedActor(), NoProjectAncestry(), task.Id, nonExistentParentId, null);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("not found");
    }

    [Fact]
    public void ChangeTaskPlacement_ShouldFail_WhenNewParentIsMilestone()
    {
        // Arrange
        var (project, stages) = CreateProjectWithLifecycle(("Plan", "Planning"));
        var stageId = stages[0].Id;

        var milestoneTask = project.CreateTask(AnAuthorizedActor(), NoProjectAncestry(), 1, "Milestone", null, ProjectTaskType.Milestone, Enums.TaskStatus.NotStarted, TaskPriority.Medium, null, stageId, null, _dateTimeProvider.Now.InUtc().Date.PlusDays(30), null, null).Value;
        var regularTask = project.CreateTask(AnAuthorizedActor(), NoProjectAncestry(), 2, "Regular Task", null, ProjectTaskType.Task, Enums.TaskStatus.NotStarted, TaskPriority.Medium, null, stageId, null, null, null, null).Value;

        // Act
        var result = project.ChangeTaskPlacement(AnAuthorizedActor(), NoProjectAncestry(), regularTask.Id, milestoneTask.Id, null);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Milestones cannot have child tasks.");
    }

    [Fact]
    public void ChangeTaskPlacement_ShouldSucceed_WhenMovingTaskToNewParent()
    {
        // Arrange
        var (project, stages) = CreateProjectWithLifecycle(("Plan", "Planning"));
        var stageId = stages[0].Id;
        var tasks = project.WithTasks(3, stageId);
        var parentTask = tasks[0];
        var taskToMove = tasks[1];

        // Act
        var result = project.ChangeTaskPlacement(AnAuthorizedActor(), NoProjectAncestry(), taskToMove.Id, parentTask.Id, null);

        // Assert
        result.IsSuccess.Should().BeTrue();
        taskToMove.ParentId.Should().Be(parentTask.Id);
        taskToMove.Order.Should().Be(1); // First child of new parent
    }

    [Fact]
    public void ChangeTaskPlacement_ShouldSucceed_WhenMovingTaskToRoot()
    {
        // Arrange
        var (project, stages) = CreateProjectWithLifecycle(("Plan", "Planning"));
        var stageId = stages[0].Id;

        var parentTask = new ProjectTaskFaker()
            .WithProjectId(project.Id).WithKey(new ProjectTaskKey(project.Key, 1)).WithOrder(1).WithProjectStageId(stageId)
            .Generate();
        project.AddToPrivateList("_tasks", parentTask);

        var childTask = new ProjectTaskFaker()
            .WithProjectId(project.Id).WithKey(new ProjectTaskKey(project.Key, 2)).WithOrder(1).WithParentId(parentTask.Id).WithProjectStageId(stageId)
            .Generate();
        project.AddToPrivateList("_tasks", childTask);
        parentTask.AddChild(childTask);

        // Act - Move child to root of stage
        var result = project.ChangeTaskPlacement(AnAuthorizedActor(), NoProjectAncestry(), childTask.Id, stageId, null);

        // Assert
        result.IsSuccess.Should().BeTrue();
        childTask.ParentId.Should().BeNull();
    }

    [Fact]
    public void ChangeTaskPlacement_ShouldSucceed_WhenChangingOrderWithinSameParent_MovingUp()
    {
        // Arrange
        var (project, stages) = CreateProjectWithLifecycle(("Plan", "Planning"));
        var stageId = stages[0].Id;
        var tasks = project.WithTasks(3, stageId);
        var task1 = tasks[0]; // Order 1
        var task2 = tasks[1]; // Order 2
        var task3 = tasks[2]; // Order 3

        // Act - Move task3 to position 1
        var result = project.ChangeTaskPlacement(AnAuthorizedActor(), NoProjectAncestry(), task3.Id, stageId, 1);

        // Assert
        result.IsSuccess.Should().BeTrue();
        task3.Order.Should().Be(1);
        task1.Order.Should().Be(2); // Shifted down
        task2.Order.Should().Be(3); // Shifted down
    }

    [Fact]
    public void ChangeTaskPlacement_ShouldSucceed_WhenChangingOrderWithinSameParent_MovingDown()
    {
        // Arrange
        var (project, stages) = CreateProjectWithLifecycle(("Plan", "Planning"));
        var stageId = stages[0].Id;
        var tasks = project.WithTasks(3, stageId);
        var task1 = tasks[0]; // Order 1
        var task2 = tasks[1]; // Order 2
        var task3 = tasks[2]; // Order 3

        // Act - Move task1 to position 3
        var result = project.ChangeTaskPlacement(AnAuthorizedActor(), NoProjectAncestry(), task1.Id, stageId, 3);

        // Assert
        result.IsSuccess.Should().BeTrue();
        task1.Order.Should().Be(3);
        task2.Order.Should().Be(1); // Shifted up
        task3.Order.Should().Be(2); // Shifted up
    }

    [Fact]
    public void ChangeTaskPlacement_ShouldSucceed_WhenOrderIsNull_DefaultsToEnd()
    {
        // Arrange
        var (project, stages) = CreateProjectWithLifecycle(("Plan", "Planning"));
        var stageId = stages[0].Id;

        var parentTask = new ProjectTaskFaker()
            .WithProjectId(project.Id).WithKey(new ProjectTaskKey(project.Key, 1)).WithOrder(1).WithProjectStageId(stageId)
            .Generate();
        project.AddToPrivateList("_tasks", parentTask);

        var existingChild = new ProjectTaskFaker()
            .WithProjectId(project.Id).WithKey(new ProjectTaskKey(project.Key, 2)).WithOrder(1).WithParentId(parentTask.Id).WithProjectStageId(stageId)
            .Generate();
        project.AddToPrivateList("_tasks", existingChild);
        parentTask.AddChild(existingChild);

        var taskToMove = new ProjectTaskFaker()
            .WithProjectId(project.Id).WithKey(new ProjectTaskKey(project.Key, 3)).WithOrder(2).WithProjectStageId(stageId)
            .Generate();
        project.AddToPrivateList("_tasks", taskToMove);

        // Act - Move task to parent without specifying order
        var result = project.ChangeTaskPlacement(AnAuthorizedActor(), NoProjectAncestry(), taskToMove.Id, parentTask.Id, null);

        // Assert
        result.IsSuccess.Should().BeTrue();
        taskToMove.ParentId.Should().Be(parentTask.Id);
        taskToMove.Order.Should().Be(2); // Added at the end
    }

    [Fact]
    public void ChangeTaskPlacement_ShouldClampOrder_WhenOrderExceedsChildrenCount()
    {
        // Arrange
        var (project, stages) = CreateProjectWithLifecycle(("Plan", "Planning"));
        var stageId = stages[0].Id;
        var tasks = project.WithTasks(2, stageId);
        var task1 = tasks[0];

        // Act - Try to move task1 to position 10 (only 2 tasks exist)
        var result = project.ChangeTaskPlacement(AnAuthorizedActor(), NoProjectAncestry(), task1.Id, stageId, 10);

        // Assert
        result.IsSuccess.Should().BeTrue();
        task1.Order.Should().Be(2); // Clamped to max valid position
    }

    [Fact]
    public void ChangeTaskPlacement_ShouldReturnSuccess_WhenNoChangeNeeded()
    {
        // Arrange
        var (project, stages) = CreateProjectWithLifecycle(("Plan", "Planning"));
        var stageId = stages[0].Id;
        var tasks = project.WithTasks(3, stageId);
        var task2 = tasks[1]; // Order 2

        // Act - Request same order
        var result = project.ChangeTaskPlacement(AnAuthorizedActor(), NoProjectAncestry(), task2.Id, stageId, 2);

        // Assert
        result.IsSuccess.Should().BeTrue();
        task2.Order.Should().Be(2);
    }

    [Fact]
    public void ChangeTaskPlacement_ShouldUpdateOldParentChildren_WhenMovingToNewParent()
    {
        // Arrange
        var (project, stages) = CreateProjectWithLifecycle(("Plan", "Planning"));
        var stageId = stages[0].Id;

        var oldParent = new ProjectTaskFaker()
            .WithProjectId(project.Id).WithKey(new ProjectTaskKey(project.Key, 1)).WithOrder(1).WithProjectStageId(stageId)
            .Generate();
        project.AddToPrivateList("_tasks", oldParent);

        var child1 = new ProjectTaskFaker()
            .WithProjectId(project.Id).WithKey(new ProjectTaskKey(project.Key, 2)).WithOrder(1).WithParentId(oldParent.Id).WithProjectStageId(stageId)
            .Generate();
        project.AddToPrivateList("_tasks", child1);
        oldParent.AddChild(child1);

        var child2 = new ProjectTaskFaker()
            .WithProjectId(project.Id).WithKey(new ProjectTaskKey(project.Key, 3)).WithOrder(2).WithParentId(oldParent.Id).WithProjectStageId(stageId)
            .Generate();
        project.AddToPrivateList("_tasks", child2);
        oldParent.AddChild(child2);

        var child3 = new ProjectTaskFaker()
            .WithProjectId(project.Id).WithKey(new ProjectTaskKey(project.Key, 4)).WithOrder(3).WithParentId(oldParent.Id).WithProjectStageId(stageId)
            .Generate();
        project.AddToPrivateList("_tasks", child3);
        oldParent.AddChild(child3);

        var newParent = new ProjectTaskFaker()
            .WithProjectId(project.Id).WithKey(new ProjectTaskKey(project.Key, 5)).WithOrder(2).WithProjectStageId(stageId)
            .Generate();
        project.AddToPrivateList("_tasks", newParent);

        // Act - Move child2 from oldParent to newParent
        var result = project.ChangeTaskPlacement(AnAuthorizedActor(), NoProjectAncestry(), child2.Id, newParent.Id, null);

        // Assert
        result.IsSuccess.Should().BeTrue();
        child2.ParentId.Should().Be(newParent.Id);
        child1.Order.Should().Be(1); // Unchanged
        child3.Order.Should().Be(2); // Order reset to be consecutive after child2 was moved
    }

    [Fact]
    public void ChangeTaskPlacement_ShouldMoveTaskToSpecificPosition_WhenMovingToNewParent()
    {
        // Arrange
        var (project, stages) = CreateProjectWithLifecycle(("Plan", "Planning"));
        var stageId = stages[0].Id;

        var newParent = new ProjectTaskFaker()
            .WithProjectId(project.Id).WithKey(new ProjectTaskKey(project.Key, 1)).WithOrder(1).WithProjectStageId(stageId)
            .Generate();
        project.AddToPrivateList("_tasks", newParent);

        var existingChild1 = new ProjectTaskFaker()
            .WithProjectId(project.Id).WithKey(new ProjectTaskKey(project.Key, 2)).WithOrder(1).WithParentId(newParent.Id).WithProjectStageId(stageId)
            .Generate();
        project.AddToPrivateList("_tasks", existingChild1);
        newParent.AddChild(existingChild1);

        var existingChild2 = new ProjectTaskFaker()
            .WithProjectId(project.Id).WithKey(new ProjectTaskKey(project.Key, 3)).WithOrder(2).WithParentId(newParent.Id).WithProjectStageId(stageId)
            .Generate();
        project.AddToPrivateList("_tasks", existingChild2);
        newParent.AddChild(existingChild2);

        var taskToMove = new ProjectTaskFaker()
            .WithProjectId(project.Id).WithKey(new ProjectTaskKey(project.Key, 4)).WithOrder(2).WithProjectStageId(stageId)
            .Generate();
        project.AddToPrivateList("_tasks", taskToMove);

        // Act - Move task to position 1 under newParent
        var result = project.ChangeTaskPlacement(AnAuthorizedActor(), NoProjectAncestry(), taskToMove.Id, newParent.Id, 1);

        // Assert
        result.IsSuccess.Should().BeTrue();
        taskToMove.ParentId.Should().Be(newParent.Id);
        taskToMove.Order.Should().Be(1);
        existingChild1.Order.Should().Be(2); // Shifted
        existingChild2.Order.Should().Be(3); // Shifted
    }

    [Fact]
    public void ChangeTaskPlacement_ShouldFail_WhenTaskIsItsOwnParent()
    {
        // Arrange
        var (project, stages) = CreateProjectWithLifecycle(("Plan", "Planning"));
        var tasks = project.WithTasks(1, stages[0].Id);
        var task = tasks[0];

        // Act
        var result = project.ChangeTaskPlacement(AnAuthorizedActor(), NoProjectAncestry(), task.Id, task.Id, null);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("A task cannot be its own parent.");
    }

    [Fact]
    public void ChangeTaskPlacement_ShouldFail_WhenMovingToDescendant()
    {
        // Arrange
        var (project, stages) = CreateProjectWithLifecycle(("Plan", "Planning"));
        var stageId = stages[0].Id;

        var parentTask = new ProjectTaskFaker()
            .WithProjectId(project.Id).WithKey(new ProjectTaskKey(project.Key, 1)).WithOrder(1).WithProjectStageId(stageId)
            .Generate();
        project.AddToPrivateList("_tasks", parentTask);

        var childTask = new ProjectTaskFaker()
            .WithProjectId(project.Id).WithKey(new ProjectTaskKey(project.Key, 2)).WithOrder(1).WithParentId(parentTask.Id).WithProjectStageId(stageId)
            .Generate();
        project.AddToPrivateList("_tasks", childTask);
        parentTask.AddChild(childTask);

        var grandchildTask = new ProjectTaskFaker()
            .WithProjectId(project.Id).WithKey(new ProjectTaskKey(project.Key, 3)).WithOrder(1).WithParentId(childTask.Id).WithProjectStageId(stageId)
            .Generate();
        project.AddToPrivateList("_tasks", grandchildTask);
        childTask.AddChild(grandchildTask);

        // Act - Try to move parent under its grandchild (circular reference)
        var result = project.ChangeTaskPlacement(AnAuthorizedActor(), NoProjectAncestry(), parentTask.Id, grandchildTask.Id, null);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("A task cannot be moved under one of its descendants.");
    }

    [Fact]
    public void ChangeTaskPlacement_ShouldHandleSingleTask_WhenChangingOrder()
    {
        // Arrange
        var (project, stages) = CreateProjectWithLifecycle(("Plan", "Planning"));
        var stageId = stages[0].Id;
        var tasks = project.WithTasks(1, stageId);
        var task = tasks[0];

        // Act - Try to change order of only task
        var result = project.ChangeTaskPlacement(AnAuthorizedActor(), NoProjectAncestry(), task.Id, stageId, 1);

        // Assert
        result.IsSuccess.Should().BeTrue();
        task.Order.Should().Be(1);
    }

    [Fact]
    public void ChangeTaskPlacement_ShouldMoveToMiddlePosition_WhenMovingUp()
    {
        // Arrange
        var (project, stages) = CreateProjectWithLifecycle(("Plan", "Planning"));
        var stageId = stages[0].Id;
        var tasks = project.WithTasks(5, stageId);
        var task1 = tasks[0]; // Order 1
        var task2 = tasks[1]; // Order 2
        var task3 = tasks[2]; // Order 3
        var task4 = tasks[3]; // Order 4
        var task5 = tasks[4]; // Order 5

        // Act - Move task5 to position 2
        var result = project.ChangeTaskPlacement(AnAuthorizedActor(), NoProjectAncestry(), task5.Id, stageId, 2);

        // Assert
        result.IsSuccess.Should().BeTrue();
        task1.Order.Should().Be(1); // Unchanged
        task5.Order.Should().Be(2); // Moved here
        task2.Order.Should().Be(3); // Shifted down
        task3.Order.Should().Be(4); // Shifted down
        task4.Order.Should().Be(5); // Shifted down
    }

    [Fact]
    public void ChangeTaskPlacement_ShouldMoveToMiddlePosition_WhenMovingDown()
    {
        // Arrange
        var (project, stages) = CreateProjectWithLifecycle(("Plan", "Planning"));
        var stageId = stages[0].Id;
        var tasks = project.WithTasks(5, stageId);
        var task1 = tasks[0]; // Order 1
        var task2 = tasks[1]; // Order 2
        var task3 = tasks[2]; // Order 3
        var task4 = tasks[3]; // Order 4
        var task5 = tasks[4]; // Order 5

        // Act - Move task1 to position 4
        var result = project.ChangeTaskPlacement(AnAuthorizedActor(), NoProjectAncestry(), task1.Id, stageId, 4);

        // Assert
        result.IsSuccess.Should().BeTrue();
        task2.Order.Should().Be(1); // Shifted up
        task3.Order.Should().Be(2); // Shifted up
        task4.Order.Should().Be(3); // Shifted up
        task1.Order.Should().Be(4); // Moved here
        task5.Order.Should().Be(5); // Unchanged
    }

    #endregion ChangeTaskPlacement Tests

    #region AssignLifecycle Tests

    [Fact]
    public void AssignLifecycle_ShouldSucceed_WhenProposedWithActiveLifecycle()
    {
        // Arrange
        var project = _projectFaker.Generate();
        var lifecycle = new ProjectLifecycleFaker().AsActiveWithStages(
            ("Plan", "Define goals"),
            ("Execute", "Perform the work"),
            ("Deliver", "Release outcome"));

        // Act
        var result = project.AssignLifecycle(AnAuthorizedActor(), NoProjectAncestry(), lifecycle, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.ProjectLifecycleId.Should().Be(lifecycle.Id);
        project.Stages.Should().HaveCount(3);
        project.Stages.Select(p => p.Name).Should().ContainInOrder("Plan", "Execute", "Deliver");
        project.Stages.Select(p => p.Order).Should().ContainInOrder(1, 2, 3);
        project.Stages.Should().NotBeEmpty().And.AllSatisfy(p =>
        {
            p.ProjectId.Should().Be(project.Id);
            p.Status.Should().Be(Enums.TaskStatus.NotStarted);
        });
    }

    [Fact]
    public void AssignLifecycle_ShouldFail_WhenLifecycleIsNotActive()
    {
        // Arrange
        var project = _projectFaker.Generate();
        var lifecycle = ProjectLifecycle.Create("Test", "Description", [("Stage 1", "Description")]);

        // Act
        var result = project.AssignLifecycle(AnAuthorizedActor(), NoProjectAncestry(), lifecycle, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("active");
    }

    [Fact]
    public void AssignLifecycle_ShouldFail_WhenLifecycleAlreadyAssigned()
    {
        // Arrange
        var project = _projectFaker.Generate();
        var lifecycle = new ProjectLifecycleFaker().AsActiveWithStages(("Stage 1", "Description"));
        project.AssignLifecycle(AnAuthorizedActor(), NoProjectAncestry(), lifecycle, _dateTimeProvider.Now);

        var anotherLifecycle = new ProjectLifecycleFaker().AsActiveWithStages(("Stage A", "Description"));

        // Act
        var result = project.AssignLifecycle(AnAuthorizedActor(), NoProjectAncestry(), anotherLifecycle, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("already assigned");
    }

    [Fact]
    public void AssignLifecycle_ShouldFail_WhenProjectIsClosed()
    {
        // Arrange
        var project = _projectFaker.AsCompleted(_dateTimeProvider);

        var lifecycle = new ProjectLifecycleFaker().AsActiveWithStages(("Stage 1", "Description"));

        // Act
        var result = project.AssignLifecycle(AnAuthorizedActor(), NoProjectAncestry(), lifecycle, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("closed");
    }

    #endregion AssignLifecycle Tests

    #region CreateTask with Stage Tests

    [Fact]
    public void CreateTask_ShouldSucceed_WhenRootTaskWithStage()
    {
        // Arrange
        var (project, stages) = CreateProjectWithLifecycle(
            ("Plan", "Planning stage"),
            ("Execute", "Execution stage"));
        var executeStage = stages.First(p => p.Name == "Execute");

        // Act
        var result = project.CreateTask(AnAuthorizedActor(), NoProjectAncestry(), 
            nextNumber: 1,
            name: "Task 1",
            description: null,
            type: ProjectTaskType.Task,
            status: Enums.TaskStatus.NotStarted,
            priority: TaskPriority.Medium,
            progress: null,
            parentId: executeStage.Id,
            plannedDateRange: null,
            plannedDate: null,
            estimatedEffortHours: null,
            roles: null);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.ProjectStageId.Should().Be(executeStage.Id);
    }

    [Fact]
    public void CreateTask_ShouldFail_WhenNoLifecycleAssigned()
    {
        // Arrange
        var project = _projectFaker.Generate();

        // Act
        var result = project.CreateTask(AnAuthorizedActor(), NoProjectAncestry(), 
            nextNumber: 1,
            name: "Task 1",
            description: null,
            type: ProjectTaskType.Task,
            status: Enums.TaskStatus.NotStarted,
            priority: TaskPriority.Medium,
            progress: null,
            parentId: Guid.NewGuid(),
            plannedDateRange: null,
            plannedDate: null,
            estimatedEffortHours: null,
            roles: null);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("lifecycle");
    }

    [Fact]
    public void CreateTask_ShouldFail_WhenParentIdDoesNotMatchStageOrTask()
    {
        // Arrange
        var (project, _) = CreateProjectWithLifecycle(("Stage 1", "Description"));

        // Act
        var result = project.CreateTask(AnAuthorizedActor(), NoProjectAncestry(), 
            nextNumber: 1,
            name: "Task 1",
            description: null,
            type: ProjectTaskType.Task,
            status: Enums.TaskStatus.NotStarted,
            priority: TaskPriority.Medium,
            progress: null,
            parentId: Guid.NewGuid(), // Random ID that doesn't match any stage or task
            plannedDateRange: null,
            plannedDate: null,
            estimatedEffortHours: null,
            roles: null);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("not found");
    }

    [Fact]
    public void CreateTask_ShouldInheritStage_WhenChildTask()
    {
        // Arrange
        var (project, stages) = CreateProjectWithLifecycle(("Execute", "Execution stage"));
        var executeStage = stages.First();

        var parentResult = project.CreateTask(AnAuthorizedActor(), NoProjectAncestry(), 
            nextNumber: 1,
            name: "Parent Task",
            description: null,
            type: ProjectTaskType.Task,
            status: Enums.TaskStatus.NotStarted,
            priority: TaskPriority.Medium,
            progress: null,
            parentId: executeStage.Id,
            plannedDateRange: null,
            plannedDate: null,
            estimatedEffortHours: null,
            roles: null);

        // Act
        var childResult = project.CreateTask(AnAuthorizedActor(), NoProjectAncestry(), 
            nextNumber: 2,
            name: "Child Task",
            description: null,
            type: ProjectTaskType.Task,
            status: Enums.TaskStatus.NotStarted,
            priority: TaskPriority.Medium,
            progress: null,
            parentId: parentResult.Value.Id, // Parent task ID — should inherit stage
            plannedDateRange: null,
            plannedDate: null,
            estimatedEffortHours: null,
            roles: null);

        // Assert
        childResult.IsSuccess.Should().BeTrue();
        childResult.Value.ProjectStageId.Should().Be(executeStage.Id);
    }

    [Fact]
    public void CreateTask_ShouldScopeOrderToStage_WhenRootTasks()
    {
        // Arrange
        var (project, stages) = CreateProjectWithLifecycle(
            ("Plan", "Planning"),
            ("Execute", "Execution"));
        var planStage = stages.First(p => p.Name == "Plan");
        var executeStage = stages.First(p => p.Name == "Execute");

        // Create tasks in Plan stage
        project.CreateTask(AnAuthorizedActor(), NoProjectAncestry(), 1, "Plan Task 1", null, ProjectTaskType.Task, Enums.TaskStatus.NotStarted, TaskPriority.Medium, null, planStage.Id, null, null, null, null);
        project.CreateTask(AnAuthorizedActor(), NoProjectAncestry(), 2, "Plan Task 2", null, ProjectTaskType.Task, Enums.TaskStatus.NotStarted, TaskPriority.Medium, null, planStage.Id, null, null, null, null);

        // Act — Create first task in Execute stage
        var result = project.CreateTask(AnAuthorizedActor(), NoProjectAncestry(), 3, "Execute Task 1", null, ProjectTaskType.Task, Enums.TaskStatus.NotStarted, TaskPriority.Medium, null, executeStage.Id, null, null, null, null);

        // Assert — Order should be 1 (scoped to Execute stage), not 3
        result.IsSuccess.Should().BeTrue();
        result.Value.Order.Should().Be(1);
    }

    #endregion CreateTask with Stage Tests

    #region ChangeTaskPlacement Stage Tests

    [Fact]
    public void ChangeTaskPlacement_ShouldSucceed_WhenMovingRootTaskToAnotherStage()
    {
        // Arrange
        var (project, stages) = CreateProjectWithLifecycle(("Plan", "Planning"), ("Execute", "Execution"));
        var planStage = stages.First(p => p.Name == "Plan");
        var executeStage = stages.First(p => p.Name == "Execute");
        var tasks = project.WithTasks(1, planStage.Id);
        var task = tasks[0];

        // Act - Move root task to Execute stage
        var result = project.ChangeTaskPlacement(AnAuthorizedActor(), NoProjectAncestry(), task.Id, executeStage.Id, null);

        // Assert
        result.IsSuccess.Should().BeTrue();
        task.ProjectStageId.Should().Be(executeStage.Id);
        task.ParentId.Should().BeNull();
        task.Order.Should().Be(1);
    }

    [Fact]
    public void ChangeTaskPlacement_ShouldMoveDescendants_WhenMovingRootTaskToAnotherStage()
    {
        // Arrange
        var (project, stages) = CreateProjectWithLifecycle(("Plan", "Planning"), ("Execute", "Execution"));
        var planStage = stages.First(p => p.Name == "Plan");
        var executeStage = stages.First(p => p.Name == "Execute");

        var parent = new ProjectTaskFaker()
            .WithProjectId(project.Id).WithKey(new ProjectTaskKey(project.Key, 1)).WithOrder(1).WithProjectStageId(planStage.Id)
            .Generate();
        project.AddToPrivateList("_tasks", parent);

        var child = new ProjectTaskFaker()
            .WithProjectId(project.Id).WithKey(new ProjectTaskKey(project.Key, 2)).WithOrder(1).WithParentId(parent.Id).WithProjectStageId(planStage.Id)
            .Generate();
        project.AddToPrivateList("_tasks", child);
        parent.AddChild(child);

        // Act - Move parent (and its descendants) to Execute stage
        var result = project.ChangeTaskPlacement(AnAuthorizedActor(), NoProjectAncestry(), parent.Id, executeStage.Id, null);

        // Assert
        result.IsSuccess.Should().BeTrue();
        parent.ProjectStageId.Should().Be(executeStage.Id);
        child.ProjectStageId.Should().Be(executeStage.Id);
    }

    [Fact]
    public void ChangeTaskPlacement_ShouldReorderOldStage_WhenTaskMoved()
    {
        // Arrange
        var (project, stages) = CreateProjectWithLifecycle(("Plan", "Planning"), ("Execute", "Execution"));
        var planStage = stages.First(p => p.Name == "Plan");
        var executeStage = stages.First(p => p.Name == "Execute");
        var tasks = project.WithTasks(3, planStage.Id);
        var task1 = tasks[0];
        var task2 = tasks[1];
        var task3 = tasks[2];

        // Act — Move task2 to Execute stage
        var result = project.ChangeTaskPlacement(AnAuthorizedActor(), NoProjectAncestry(), task2.Id, executeStage.Id, null);

        // Assert
        result.IsSuccess.Should().BeTrue();
        task1.Order.Should().Be(1);
        task3.Order.Should().Be(2); // Reordered to fill gap
        task2.Order.Should().Be(1); // First in new stage
        task2.ProjectStageId.Should().Be(executeStage.Id);
    }

    [Fact]
    public void ChangeTaskPlacement_ShouldBeNoOp_WhenSameStageAndNoOrderChange()
    {
        // Arrange
        var (project, stages) = CreateProjectWithLifecycle(("Plan", "Planning"));
        var stageId = stages[0].Id;
        var tasks = project.WithTasks(1, stageId);

        // Act - Move to same stage with same order
        var result = project.ChangeTaskPlacement(AnAuthorizedActor(), NoProjectAncestry(), tasks[0].Id, stageId, 1);

        // Assert
        result.IsSuccess.Should().BeTrue();
        tasks[0].ProjectStageId.Should().Be(stageId);
    }

    #endregion ChangeTaskPlacement Stage Tests

    #region ChangeLifecycle Tests

    [Fact]
    public void ChangeLifecycle_ShouldSucceed_WhenMappingIsValid()
    {
        // Arrange
        var (project, oldStages) = CreateProjectWithLifecycle(
            ("Plan", "Planning stage"),
            ("Execute", "Execution stage"),
            ("Deliver", "Delivery stage"));

        var oldStage1 = oldStages[0];
        var oldStage2 = oldStages[1];

        // Create tasks in the first two stages
        project.CreateTask(AnAuthorizedActor(), NoProjectAncestry(), 1, "Task 1", null, ProjectTaskType.Task, Enums.TaskStatus.NotStarted, TaskPriority.Medium, null, oldStage1.Id, null, null, null, null);
        project.CreateTask(AnAuthorizedActor(), NoProjectAncestry(), 2, "Task 2", null, ProjectTaskType.Task, Enums.TaskStatus.NotStarted, TaskPriority.Medium, null, oldStage2.Id, null, null, null, null);

        var newLifecycle = new ProjectLifecycleFaker().AsActiveWithStages(
            ("Discovery", "Discovery stage"),
            ("Build", "Build stage"),
            ("Launch", "Launch stage"));

        var newLifecycleStages = newLifecycle.Stages.OrderBy(p => p.Order).ToList();

        var stageMapping = new Dictionary<Guid, Guid>
        {
            { oldStage1.Id, newLifecycleStages[0].Id },
            { oldStage2.Id, newLifecycleStages[1].Id },
        };

        // Act
        var result = project.ChangeLifecycle(AnAuthorizedActor(), NoProjectAncestry(), newLifecycle, stageMapping, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.ProjectLifecycleId.Should().Be(newLifecycle.Id);
        project.Stages.Should().HaveCount(3);
        project.Stages.Select(p => p.Name).Should().BeEquivalentTo("Discovery", "Build", "Launch");

        var tasks = project.Tasks.ToList();
        tasks.Should().HaveCount(2);

        // Task 1 should be in the Discovery stage (mapped from Plan)
        var newDiscoveryStage = project.Stages.First(p => p.Name == "Discovery");
        tasks.First(t => t.Name == "Task 1").ProjectStageId.Should().Be(newDiscoveryStage.Id);

        // Task 2 should be in the Build stage (mapped from Execute)
        var newBuildStage = project.Stages.First(p => p.Name == "Build");
        tasks.First(t => t.Name == "Task 2").ProjectStageId.Should().Be(newBuildStage.Id);
    }

    [Fact]
    public void ChangeLifecycle_RaisesALifecycleChangedEventNamingBothLifecycles()
    {
        // Arrange
        var (project, _) = CreateProjectWithLifecycle(("Plan", "Planning stage"));
        var replaced = project.ProjectLifecycle!;
        var newLifecycle = new ProjectLifecycleFaker().AsActiveWithStages(("Discovery", "Discovery stage"));
        project.ClearDomainEvents();

        // Act
        var result = project.ChangeLifecycle(AnAuthorizedActor(), NoProjectAncestry(), newLifecycle, [], _dateTimeProvider.Now);

        // Assert — the move reads as "from one lifecycle to another" without looking anywhere else
        result.IsSuccess.Should().BeTrue();
        var raised = project.DomainEvents.OfType<ProjectLifecycleChangedEventV2>().Should().ContainSingle().Subject;
        raised.PreviousLifecycleId.Should().Be(replaced.Id);
        raised.PreviousLifecycleName.Should().Be(replaced.Name);
        raised.LifecycleId.Should().Be(newLifecycle.Id);
        raised.LifecycleName.Should().Be(newLifecycle.Name);
        project.ProjectLifecycle.Should().BeSameAs(newLifecycle, "the navigation has to stay in step with the id");
    }

    [Fact]
    public void ChangeLifecycle_OfAProjectLoadedWithoutItsLifecycle_FailsLoudlyWithNothingChanged()
    {
        // Arrange — the lifecycle is assigned but was never loaded, as when a query omits Include(p => p.ProjectLifecycle)
        var (project, stages) = CreateProjectWithLifecycle(("Plan", "Planning stage"));
        var assignedId = project.ProjectLifecycleId;
        project.SetPrivate(p => p.ProjectLifecycle, null);
        project.ClearDomainEvents();
        var newLifecycle = new ProjectLifecycleFaker().AsActiveWithStages(("Discovery", "Discovery stage"));

        // Act
        Action act = () => project.ChangeLifecycle(AnAuthorizedActor(), NoProjectAncestry(), newLifecycle, [], _dateTimeProvider.Now);

        // Assert — thrown before the stages are replaced, so a failed call leaves the project as it was
        act.Should().Throw<InvalidOperationException>().WithMessage("*Include Project.ProjectLifecycle*");
        project.ProjectLifecycleId.Should().Be(assignedId);
        project.Stages.Should().BeEquivalentTo(stages);
        project.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void ChangeLifecycle_ShouldFail_WhenProjectIsClosed()
    {
        // Arrange
        var project = _projectFaker.AsCompleted(_dateTimeProvider);
        var newLifecycle = new ProjectLifecycleFaker().AsActiveWithStages(("Stage 1", "First stage"));

        // Act
        var result = project.ChangeLifecycle(AnAuthorizedActor(), NoProjectAncestry(), newLifecycle, [], _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("closed");
    }

    [Fact]
    public void ChangeLifecycle_ShouldFail_WhenNoLifecycleAssigned()
    {
        // Arrange
        var project = _projectFaker.Generate();
        var newLifecycle = new ProjectLifecycleFaker().AsActiveWithStages(("Stage 1", "First stage"));

        // Act
        var result = project.ChangeLifecycle(AnAuthorizedActor(), NoProjectAncestry(), newLifecycle, [], _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("No lifecycle is currently assigned");
    }

    [Fact]
    public void ChangeLifecycle_ShouldFail_WhenNewLifecycleIsNotActive()
    {
        // Arrange
        var (project, _) = CreateProjectWithLifecycle(("Plan", "Planning stage"));
        var newLifecycle = new ProjectLifecycleFaker().AsProposedWithStages(("Stage 1", "First stage"));

        // Act
        var result = project.ChangeLifecycle(AnAuthorizedActor(), NoProjectAncestry(), newLifecycle, [], _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("active");
    }

    [Fact]
    public void ChangeLifecycle_ShouldFail_WhenSameLifecycle()
    {
        // Arrange
        var lifecycle = new ProjectLifecycleFaker().AsActiveWithStages(("Plan", "Planning stage"), ("Execute", "Execution stage"));
        var project = _projectFaker.Generate();
        project.AssignLifecycle(AnAuthorizedActor(), NoProjectAncestry(), lifecycle, _dateTimeProvider.Now);

        // Act
        var result = project.ChangeLifecycle(AnAuthorizedActor(), NoProjectAncestry(), lifecycle, [], _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("different");
    }

    [Fact]
    public void ChangeLifecycle_ShouldFail_WhenStageWithTasksNotMapped()
    {
        // Arrange
        var (project, oldStages) = CreateProjectWithLifecycle(
            ("Plan", "Planning stage"),
            ("Execute", "Execution stage"));

        // Create a task in the Execute stage
        project.CreateTask(AnAuthorizedActor(), NoProjectAncestry(), 1, "Task 1", null, ProjectTaskType.Task, Enums.TaskStatus.NotStarted, TaskPriority.Medium, null, oldStages[1].Id, null, null, null, null);

        var newLifecycle = new ProjectLifecycleFaker().AsActiveWithStages(("Stage 1", "First stage"));
        var newStages = newLifecycle.Stages.ToList();

        // Only map Plan, but Execute has tasks
        var stageMapping = new Dictionary<Guid, Guid>
        {
            { oldStages[0].Id, newStages[0].Id },
        };

        // Act
        var result = project.ChangeLifecycle(AnAuthorizedActor(), NoProjectAncestry(), newLifecycle, stageMapping, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("Execute");
    }

    [Fact]
    public void ChangeLifecycle_ShouldFail_WhenMappingTargetInvalid()
    {
        // Arrange
        var (project, oldStages) = CreateProjectWithLifecycle(("Plan", "Planning stage"));
        project.CreateTask(AnAuthorizedActor(), NoProjectAncestry(), 1, "Task 1", null, ProjectTaskType.Task, Enums.TaskStatus.NotStarted, TaskPriority.Medium, null, oldStages[0].Id, null, null, null, null);

        var newLifecycle = new ProjectLifecycleFaker().AsActiveWithStages(("Stage 1", "First stage"));

        var stageMapping = new Dictionary<Guid, Guid>
        {
            { oldStages[0].Id, Guid.NewGuid() }, // Invalid target
        };

        // Act
        var result = project.ChangeLifecycle(AnAuthorizedActor(), NoProjectAncestry(), newLifecycle, stageMapping, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("does not exist");
    }

    [Fact]
    public void ChangeLifecycle_ShouldSucceed_WithEmptyStagesNoTasks()
    {
        // Arrange
        var (project, _) = CreateProjectWithLifecycle(("Plan", "Planning stage"), ("Execute", "Execution stage"));

        var newLifecycle = new ProjectLifecycleFaker().AsActiveWithStages(
            ("Discovery", "Discovery stage"),
            ("Build", "Build stage"));

        // No tasks, so no mapping needed for stages with tasks
        var stageMapping = new Dictionary<Guid, Guid>();

        // Act
        var result = project.ChangeLifecycle(AnAuthorizedActor(), NoProjectAncestry(), newLifecycle, stageMapping, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.ProjectLifecycleId.Should().Be(newLifecycle.Id);
        project.Stages.Should().HaveCount(2);
        project.Stages.Select(p => p.Name).Should().BeEquivalentTo("Discovery", "Build");
    }

    [Fact]
    public void ChangeLifecycle_ShouldMapMultipleTasksToSameStage()
    {
        // Arrange
        var (project, oldStages) = CreateProjectWithLifecycle(
            ("Plan", "Planning stage"),
            ("Execute", "Execution stage"),
            ("Deliver", "Delivery stage"));

        project.CreateTask(AnAuthorizedActor(), NoProjectAncestry(), 1, "Task A", null, ProjectTaskType.Task, Enums.TaskStatus.NotStarted, TaskPriority.Medium, null, oldStages[0].Id, null, null, null, null);
        project.CreateTask(AnAuthorizedActor(), NoProjectAncestry(), 2, "Task B", null, ProjectTaskType.Task, Enums.TaskStatus.NotStarted, TaskPriority.Medium, null, oldStages[1].Id, null, null, null, null);
        project.CreateTask(AnAuthorizedActor(), NoProjectAncestry(), 3, "Task C", null, ProjectTaskType.Task, Enums.TaskStatus.NotStarted, TaskPriority.Medium, null, oldStages[2].Id, null, null, null, null);

        var newLifecycle = new ProjectLifecycleFaker().AsActiveWithStages(("Single Stage", "The only stage"));
        var newStages = newLifecycle.Stages.ToList();

        // Map all old stages to the single new stage
        var stageMapping = new Dictionary<Guid, Guid>
        {
            { oldStages[0].Id, newStages[0].Id },
            { oldStages[1].Id, newStages[0].Id },
            { oldStages[2].Id, newStages[0].Id },
        };

        // Act
        var result = project.ChangeLifecycle(AnAuthorizedActor(), NoProjectAncestry(), newLifecycle, stageMapping, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.Stages.Should().HaveCount(1);

        var singleStage = project.Stages.First();
        project.Tasks.Should().NotBeEmpty().And.OnlyContain(t => t.ProjectStageId == singleStage.Id);
    }

    #endregion ChangeLifecycle Tests

    #region Scoring
    // A simple free-numeric model: Score = BV / JS. Lets tests pick exact rating values and assert on
    // the arithmetic without resolving scale levels.
    private ScoringModel FreeNumericModel() =>
        _scoringModelFaker.AsActiveWith(
            scales: [],
            criteria:
            [
                ("Business Value", "BV", null, null),
                ("Job Size", "JS", null, null),
            ],
            outputs:
            [
                ("Score", "Score", "BV / JS", true),
            ]);

    private (Project Project, Guid ActorId) ProjectWithOwner()
    {
        var actorId = Guid.NewGuid();
        var project = _projectFaker
            .WithRoles(new() { [ProjectRole.Owner] = [actorId] })
            .Generate();
        return (project, actorId);
    }

    private static IReadOnlyDictionary<Guid, decimal> RatingsByToken(
        ScoringModel model,
        params (string Token, decimal Value)[] values)
    {
        var byToken = values.ToDictionary(v => v.Token, v => v.Value);
        return model.Criteria.ToDictionary(c => c.Id, c => byToken[c.Token]);
    }

    [Fact]
    public void RecordScore_WhenAuthorizedAndValid_ComputesPrimaryAndAppendsSnapshot()
    {
        // Arrange
        var now = _dateTimeProvider.Now;
        var (project, actorId) = ProjectWithOwner();
        var model = FreeNumericModel();
        var ratings = RatingsByToken(model, ("BV", 10m), ("JS", 2m));

        // Act
        var result = project.RecordScore(model, ratings, null, actorId.AsActor(), NoProjectAncestry(), now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.PrimaryValue.Should().Be(5m); // 10 / 2
        result.Value.ProjectId.Should().Be(project.Id);
        result.Value.ScoringModelId.Should().Be(model.Id);
        result.Value.ScoringModelKey.Should().Be(model.Family!.Key);
        result.Value.ScoringModelName.Should().Be(model.Family.Name);
        result.Value.ScoringModelVersion.Should().Be(1);
        result.Value.ScoredById.Should().Be(actorId);
        result.Value.ScoredOn.Should().Be(now);
        result.Value.Sequence.Should().Be(1);
        project.Scores.Should().ContainSingle().Which.Should().Be(result.Value);
        project.LatestScore.Should().Be(result.Value);
        project.CurrentScore.Should().NotBeNull();
        project.CurrentScore!.Value.Should().Be(5m);
        project.CurrentScore.ScoredOn.Should().Be(now);
        project.CurrentScore.ScoredById.Should().Be(actorId);
        project.CurrentScore.ScoringModelId.Should().Be(model.Id);
        project.CurrentScore.ScoringModelName.Should().Be(model.Family.Name);
    }

    [Fact]
    public void RecordScore_SnapshotsCriteriaAndOutputsFromModel()
    {
        // Arrange
        var now = _dateTimeProvider.Now;
        var (project, actorId) = ProjectWithOwner();
        var model = FreeNumericModel();
        var ratings = RatingsByToken(model, ("BV", 8m), ("JS", 4m));

        // Act
        var result = project.RecordScore(model, ratings, null, actorId.AsActor(), NoProjectAncestry(), now);

        // Assert
        var score = result.Value;
        score.Ratings.Should().HaveCount(2);
        score.Ratings.Select(r => r.CriterionToken).Should().BeEquivalentTo(["BV", "JS"]);
        score.Ratings.Single(r => r.CriterionToken == "BV").RatingValue.Should().Be(8m);

        var output = score.Outputs.Should().ContainSingle().Subject;
        output.Token.Should().Be("Score");
        output.IsPrimary.Should().BeTrue();
        output.Value.Should().Be(2m); // 8 / 4
    }

    [Fact]
    public void RecordScore_WhenScaleBased_CapturesSelectedLevelLabel()
    {
        // Arrange — the WSJF fixture rates all criteria on the "Impact" scale (High=8, Medium=5, Low=1).
        var now = _dateTimeProvider.Now;
        var (project, actorId) = ProjectWithOwner();
        var model = _scoringModelFaker.AsActiveWsjf();
        var scale = model.Scales.Single();
        var high = scale.Levels.Single(l => l.Label == "High");

        var ratings = model.Criteria.ToDictionary(c => c.Id, _ => high.Value);
        var levels = model.Criteria.ToDictionary(
            c => c.Id,
            _ => (high.Id, high.Label));

        // Act
        var result = project.RecordScore(model, ratings, levels, actorId.AsActor(), NoProjectAncestry(), now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Ratings.Should().NotBeEmpty().And.OnlyContain(r => r.RatingLevelId == high.Id);
        result.Value.Ratings.Should().NotBeEmpty().And.OnlyContain(r => r.RatingLevelLabel == "High");
        result.Value.Ratings.Should().NotBeEmpty().And.OnlyContain(r => r.RatingValue == 8m);
        // CoD = BV+TC+RR = 24; WSJF = CoD / JS = 24 / 8 = 3.
        result.Value.PrimaryValue.Should().Be(3m);
        result.Value.Outputs.Should().HaveCount(2);
    }

    [Fact]
    public void RecordScore_WhenScoredMultipleTimes_IncrementsSequenceAndUpdatesCurrent()
    {
        // Arrange
        var now = _dateTimeProvider.Now;
        var (project, actorId) = ProjectWithOwner();
        var model = FreeNumericModel();

        // Act
        var first = project.RecordScore(model, RatingsByToken(model, ("BV", 10m), ("JS", 2m)), null, actorId.AsActor(), NoProjectAncestry(), now);
        var second = project.RecordScore(model, RatingsByToken(model, ("BV", 9m), ("JS", 3m)), null, actorId.AsActor(), NoProjectAncestry(), now.Plus(Duration.FromDays(1)));

        // Assert
        first.Value.Sequence.Should().Be(1);
        second.Value.Sequence.Should().Be(2);
        project.Scores.Should().HaveCount(2);
        project.LatestScore.Should().Be(second.Value);
        project.CurrentScore!.Value.Should().Be(3m); // 9 / 3
    }

    [Fact]
    public void RecordScore_WhenCalculationFails_ReturnsFailureAndDoesNotAppend()
    {
        // Arrange
        var now = _dateTimeProvider.Now;
        var (project, actorId) = ProjectWithOwner();
        var model = FreeNumericModel();
        var ratings = RatingsByToken(model, ("BV", 10m), ("JS", 0m)); // division by zero

        // Act
        var result = project.RecordScore(model, ratings, null, actorId.AsActor(), NoProjectAncestry(), now);

        // Assert
        result.IsFailure.Should().BeTrue();
        project.Scores.Should().BeEmpty();
        project.CurrentScore.Should().BeNull();
    }

    [Fact]
    public void RecordScore_WhenActorNotAuthorized_ReturnsFailureAndDoesNotAppend()
    {
        // Arrange
        var now = _dateTimeProvider.Now;
        var project = _projectFaker.Generate();
        var model = FreeNumericModel();
        var ratings = RatingsByToken(model, ("BV", 10m), ("JS", 2m));
        var unauthorizedActor = Guid.NewGuid();

        // Act
        var result = project.RecordScore(model, ratings, null, unauthorizedActor.AsActor(), NoProjectAncestry(), now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("owner or manager");
        project.Scores.Should().BeEmpty();
    }

    [Fact]
    public void RecordScore_WhenAuthorizedViaPortfolioOwner_Succeeds()
    {
        // Arrange
        var now = _dateTimeProvider.Now;
        var actorId = Guid.NewGuid();
        var project = _projectFaker.Generate();
        var model = FreeNumericModel();
        var ratings = RatingsByToken(model, ("BV", 6m), ("JS", 2m));
        var ancestry = WithPortfolioRole(project.PortfolioId, actorId, ProjectPortfolioRole.Owner);

        // Act
        var result = project.RecordScore(model, ratings, null, actorId.AsActor(), ancestry, now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.ScoredById.Should().Be(actorId);
    }

    [Fact]
    public void RecordScore_WhenAuthorizedViaProgramManager_Succeeds()
    {
        // Arrange
        var now = _dateTimeProvider.Now;
        var actorId = Guid.NewGuid();
        var programId = Guid.NewGuid();
        var project = _projectFaker.WithProgramId(programId).Generate();
        var model = FreeNumericModel();
        var ratings = RatingsByToken(model, ("BV", 6m), ("JS", 2m));
        var ancestry = WithProgramRole(programId, actorId, ProgramRole.Manager);

        // Act
        var result = project.RecordScore(model, ratings, null, actorId.AsActor(), ancestry, now);

        // Assert
        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void RecordScore_WhenSponsor_ReturnsFailure()
    {
        // Arrange
        var now = _dateTimeProvider.Now;
        var sponsorId = Guid.NewGuid();
        var project = _projectFaker
            .WithRoles(new() { [ProjectRole.Sponsor] = [sponsorId] })
            .Generate();
        var model = FreeNumericModel();
        var ratings = RatingsByToken(model, ("BV", 6m), ("JS", 2m));

        // Act
        var result = project.RecordScore(model, ratings, null, sponsorId.AsActor(), NoProjectAncestry(), now);

        // Assert
        result.IsFailure.Should().BeTrue();
        project.Scores.Should().BeEmpty();
    }

    #endregion Scoring

    #region Date Rollup Tests

    [Fact]
    public void CreateTask_ShouldExpandUndatedStage_WhenDatedRootTaskCreated()
    {
        // Arrange
        var (project, stages) = CreateProjectWithLifecycle(("Plan", "Planning stage"));
        var stage = stages[0];
        stage.DateRange.Should().BeNull();

        var plannedRange = new FlexibleDateRange(new LocalDate(2026, 6, 1), new LocalDate(2026, 6, 10));

        // Act
        var result = project.CreateTask(AnAuthorizedActor(), NoProjectAncestry(), 
            nextNumber: 1,
            name: "Dated Root Task",
            description: null,
            type: ProjectTaskType.Task,
            status: Enums.TaskStatus.NotStarted,
            priority: TaskPriority.Medium,
            progress: null,
            parentId: stage.Id,
            plannedDateRange: plannedRange,
            plannedDate: null,
            estimatedEffortHours: null,
            roles: null);

        // Assert
        result.IsSuccess.Should().BeTrue();
        stage.DateRange.Should().NotBeNull();
        stage.DateRange!.Start.Should().Be(plannedRange.Start);
        stage.DateRange.End.Should().Be(plannedRange.End);
    }

    [Fact]
    public void CreateTask_ShouldExpandUndatedParentTaskAndStage_WhenDatedChildTaskCreated()
    {
        // Arrange
        var (project, stages) = CreateProjectWithLifecycle(("Plan", "Planning stage"));
        var stage = stages[0];

        // Create undated parent task
        var parentResult = project.CreateTask(AnAuthorizedActor(), NoProjectAncestry(), 
            nextNumber: 1,
            name: "Parent Task",
            description: null,
            type: ProjectTaskType.Task,
            status: Enums.TaskStatus.NotStarted,
            priority: TaskPriority.Medium,
            progress: null,
            parentId: stage.Id,
            plannedDateRange: null,
            plannedDate: null,
            estimatedEffortHours: null,
            roles: null);
        
        parentResult.IsSuccess.Should().BeTrue();
        var parentTask = parentResult.Value;
        parentTask.PlannedDateRange.Should().BeNull();
        stage.DateRange.Should().BeNull();

        var childRange = new FlexibleDateRange(new LocalDate(2026, 6, 5), new LocalDate(2026, 6, 15));

        // Act - Create dated child task under parent task
        var childResult = project.CreateTask(AnAuthorizedActor(), NoProjectAncestry(), 
            nextNumber: 2,
            name: "Child Task",
            description: null,
            type: ProjectTaskType.Task,
            status: Enums.TaskStatus.NotStarted,
            priority: TaskPriority.Medium,
            progress: null,
            parentId: parentTask.Id,
            plannedDateRange: childRange,
            plannedDate: null,
            estimatedEffortHours: null,
            roles: null);

        // Assert
        childResult.IsSuccess.Should().BeTrue();
        parentTask.PlannedDateRange.Should().NotBeNull();
        parentTask.PlannedDateRange!.Start.Should().Be(childRange.Start);
        parentTask.PlannedDateRange.End.Should().Be(childRange.End);

        stage.DateRange.Should().NotBeNull();
        stage.DateRange!.Start.Should().Be(childRange.Start);
        stage.DateRange.End.Should().Be(childRange.End);
    }

    [Fact]
    public void CreateTask_ShouldExpandAncestors_WhenMilestoneCreatedOutsideParent()
    {
        // Arrange
        var (project, stages) = CreateProjectWithLifecycle(("Plan", "Planning stage"));
        var stage = stages[0];

        var parentRange = new FlexibleDateRange(new LocalDate(2026, 6, 5), new LocalDate(2026, 6, 15));
        var parentResult = project.CreateTask(AnAuthorizedActor(), NoProjectAncestry(), 
            nextNumber: 1,
            name: "Parent Task",
            description: null,
            type: ProjectTaskType.Task,
            status: Enums.TaskStatus.NotStarted,
            priority: TaskPriority.Medium,
            progress: null,
            parentId: stage.Id,
            plannedDateRange: parentRange,
            plannedDate: null,
            estimatedEffortHours: null,
            roles: null);
        
        var parentTask = parentResult.Value;

        // Act - Create milestone on 2026-06-20 (outside parent range)
        var milestoneResult = project.CreateTask(AnAuthorizedActor(), NoProjectAncestry(), 
            nextNumber: 2,
            name: "Milestone",
            description: null,
            type: ProjectTaskType.Milestone,
            status: Enums.TaskStatus.NotStarted,
            priority: TaskPriority.Medium,
            progress: null,
            parentId: parentTask.Id,
            plannedDateRange: null,
            plannedDate: new LocalDate(2026, 6, 20),
            estimatedEffortHours: null,
            roles: null);

        // Assert
        milestoneResult.IsSuccess.Should().BeTrue();
        parentTask.PlannedDateRange.Should().NotBeNull();
        parentTask.PlannedDateRange!.Start.Should().Be(parentRange.Start);
        parentTask.PlannedDateRange.End.Should().Be(new LocalDate(2026, 6, 20));

        stage.DateRange.Should().NotBeNull();
        stage.DateRange!.Start.Should().Be(parentRange.Start);
        stage.DateRange.End.Should().Be(new LocalDate(2026, 6, 20));
    }

    [Fact]
    public void UpdateTaskDates_ShouldShiftDatedDescendants_WhenShiftingParent()
    {
        // Arrange
        var (project, stages) = CreateProjectWithLifecycle(("Plan", "Planning stage"));
        var stage = stages[0];

        var parentRange = new FlexibleDateRange(new LocalDate(2026, 6, 5), new LocalDate(2026, 6, 15));
        var parentTask = project.CreateTask(AnAuthorizedActor(), NoProjectAncestry(), 1, "Parent", null, ProjectTaskType.Task, Enums.TaskStatus.NotStarted, TaskPriority.Medium, null, stage.Id, parentRange, null, null, null).Value;
        
        var childRange = new FlexibleDateRange(new LocalDate(2026, 6, 8), new LocalDate(2026, 6, 12));
        var childTask = project.CreateTask(AnAuthorizedActor(), NoProjectAncestry(), 2, "Child", null, ProjectTaskType.Task, Enums.TaskStatus.NotStarted, TaskPriority.Medium, null, parentTask.Id, childRange, null, null, null).Value;

        var milestone = project.CreateTask(AnAuthorizedActor(), NoProjectAncestry(), 3, "Milestone", null, ProjectTaskType.Milestone, Enums.TaskStatus.NotStarted, TaskPriority.Medium, null, parentTask.Id, null, new LocalDate(2026, 6, 10), null, null).Value;

        var undatedTask = project.CreateTask(AnAuthorizedActor(), NoProjectAncestry(), 4, "Undated Child", null, ProjectTaskType.Task, Enums.TaskStatus.NotStarted, TaskPriority.Medium, null, parentTask.Id, null, null, null, null).Value;

        var shiftedRange = new FlexibleDateRange(new LocalDate(2026, 6, 10), new LocalDate(2026, 6, 20)); // Shift by +5 days

        // Act
        var result = project.UpdateTaskDates(AnAuthorizedActor(), NoProjectAncestry(), parentTask.Id, shiftedRange, null, parentChanging: false);

        // Assert
        result.IsSuccess.Should().BeTrue();
        parentTask.PlannedDateRange!.Start.Should().Be(new LocalDate(2026, 6, 10));
        parentTask.PlannedDateRange.End.Should().Be(new LocalDate(2026, 6, 20));

        childTask.PlannedDateRange!.Start.Should().Be(new LocalDate(2026, 6, 13)); // 8 + 5
        childTask.PlannedDateRange.End.Should().Be(new LocalDate(2026, 6, 17)); // 12 + 5

        milestone.PlannedDate.Should().Be(new LocalDate(2026, 6, 15)); // 10 + 5

        undatedTask.PlannedDateRange.Should().BeNull(); // Preserved null
    }

    [Fact]
    public void UpdateTaskDates_ShouldFail_WhenResizeExcludesDatedChildren()
    {
        // Arrange
        var (project, stages) = CreateProjectWithLifecycle(("Plan", "Planning stage"));
        var stage = stages[0];

        var parentRange = new FlexibleDateRange(new LocalDate(2026, 6, 5), new LocalDate(2026, 6, 15));
        var parentTask = project.CreateTask(AnAuthorizedActor(), NoProjectAncestry(), 1, "Parent", null, ProjectTaskType.Task, Enums.TaskStatus.NotStarted, TaskPriority.Medium, null, stage.Id, parentRange, null, null, null).Value;
        
        var childRange = new FlexibleDateRange(new LocalDate(2026, 6, 8), new LocalDate(2026, 6, 12));
        project.CreateTask(AnAuthorizedActor(), NoProjectAncestry(), 2, "Child", null, ProjectTaskType.Task, Enums.TaskStatus.NotStarted, TaskPriority.Medium, null, parentTask.Id, childRange, null, null, null);

        var resizedRange = new FlexibleDateRange(new LocalDate(2026, 6, 9), new LocalDate(2026, 6, 15)); // Start is 9, excludes child start on 8

        // Act
        var result = project.UpdateTaskDates(AnAuthorizedActor(), NoProjectAncestry(), parentTask.Id, resizedRange, null, parentChanging: false);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("falls outside the selected range");
    }

    [Fact]
    public void UpdateTaskDates_ShouldFail_WhenClearingDatesWithDatedChildren()
    {
        // Arrange
        var (project, stages) = CreateProjectWithLifecycle(("Plan", "Planning stage"));
        var stage = stages[0];

        var parentRange = new FlexibleDateRange(new LocalDate(2026, 6, 5), new LocalDate(2026, 6, 15));
        var parentTask = project.CreateTask(AnAuthorizedActor(), NoProjectAncestry(), 1, "Parent", null, ProjectTaskType.Task, Enums.TaskStatus.NotStarted, TaskPriority.Medium, null, stage.Id, parentRange, null, null, null).Value;
        
        var childRange = new FlexibleDateRange(new LocalDate(2026, 6, 8), new LocalDate(2026, 6, 12));
        project.CreateTask(AnAuthorizedActor(), NoProjectAncestry(), 2, "Child", null, ProjectTaskType.Task, Enums.TaskStatus.NotStarted, TaskPriority.Medium, null, parentTask.Id, childRange, null, null, null);

        // Act
        var result = project.UpdateTaskDates(AnAuthorizedActor(), NoProjectAncestry(), parentTask.Id, null, null, parentChanging: false);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("cannot be updated to null");
    }

    [Fact]
    public void UpdateStage_ShouldUpdateTheStage_WhenActorOwnsThePortfolio()
    {
        // Arrange
        var (project, stages) = CreateProjectWithLifecycle(("Plan", "Planning stage"));
        var stage = stages[0];
        var dates = new FlexibleDateRange(new LocalDate(2026, 6, 1), new LocalDate(2026, 6, 30));
        var assigneeId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();

        // Act
        var result = project.UpdateStage(
            ownerId.AsActor(), WithPortfolioRole(Guid.NewGuid(), ownerId, ProjectPortfolioRole.Owner), stage.Id, "Planning, revised", Enums.TaskStatus.InProgress, dates, new Progress(40m),
            new Dictionary<ProjectStageRole, HashSet<Guid>> { [ProjectStageRole.Assignee] = [assigneeId] });

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        stage.Description.Should().Be("Planning, revised");
        stage.Status.Should().Be(Enums.TaskStatus.InProgress);
        stage.DateRange.Should().Be(dates);
        stage.Progress.Value.Should().Be(40m);
        stage.Roles.Should().ContainSingle().Which.EmployeeId.Should().Be(assigneeId);
    }

    [Fact]
    public void UpdateStage_ByAnActorWithNoLeadership_IsDeniedAndChangesNothing()
    {
        // Arrange
        var (project, stages) = CreateProjectWithLifecycle(("Plan", "Planning stage"));
        var stage = stages[0];
        var description = stage.Description;

        // Act
        var result = project.UpdateStage(
            AnUnauthorizedActor(), NoProjectAncestry(), stage.Id, "Planning, revised", Enums.TaskStatus.InProgress, null, new Progress(40m), null);

        // Assert
        result.IsFailure.Should().BeTrue();
        stage.Description.Should().Be(description);
        stage.Status.Should().Be(Enums.TaskStatus.NotStarted);
    }

    [Fact]
    public void UpdateStageStatus_ByAnActorWithNoLeadership_IsDenied()
    {
        // Arrange
        var (project, stages) = CreateProjectWithLifecycle(("Plan", "Planning stage"));
        var stage = stages[0];

        // Act
        var result = project.UpdateStageStatus(AnUnauthorizedActor(), NoProjectAncestry(), stage.Id, Enums.TaskStatus.Completed);

        // Assert
        result.IsFailure.Should().BeTrue();
        stage.Status.Should().Be(Enums.TaskStatus.NotStarted);
    }

    [Fact]
    public void UpdateStageDates_ShouldFail_WhenClearingDatesWithDatedRootTasks()
    {
        // Arrange
        var (project, stages) = CreateProjectWithLifecycle(("Plan", "Planning stage"));
        var stage = stages[0];

        var childRange = new FlexibleDateRange(new LocalDate(2026, 6, 8), new LocalDate(2026, 6, 12));
        project.CreateTask(AnAuthorizedActor(), NoProjectAncestry(), 1, "Child", null, ProjectTaskType.Task, Enums.TaskStatus.NotStarted, TaskPriority.Medium, null, stage.Id, childRange, null, null, null);

        // Act
        var result = project.UpdateStageDates(stage.Id, null);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("cannot be updated to null");
    }

    [Fact]
    public void ChangeTaskPlacement_ShouldExpandNewParent_WhenMoved()
    {
        // Arrange
        var (project, stages) = CreateProjectWithLifecycle(("Plan", "Planning stage"));
        var stage = stages[0];

        var parent1Range = new FlexibleDateRange(new LocalDate(2026, 6, 5), new LocalDate(2026, 6, 15));
        var parent1 = project.CreateTask(AnAuthorizedActor(), NoProjectAncestry(), 1, "Parent 1", null, ProjectTaskType.Task, Enums.TaskStatus.NotStarted, TaskPriority.Medium, null, stage.Id, parent1Range, null, null, null).Value;

        var parent2Range = new FlexibleDateRange(new LocalDate(2026, 6, 10), new LocalDate(2026, 6, 12));
        var parent2 = project.CreateTask(AnAuthorizedActor(), NoProjectAncestry(), 2, "Parent 2", null, ProjectTaskType.Task, Enums.TaskStatus.NotStarted, TaskPriority.Medium, null, stage.Id, parent2Range, null, null, null).Value;

        var childRange = new FlexibleDateRange(new LocalDate(2026, 6, 5), new LocalDate(2026, 6, 15));
        var child = project.CreateTask(AnAuthorizedActor(), NoProjectAncestry(), 3, "Child", null, ProjectTaskType.Task, Enums.TaskStatus.NotStarted, TaskPriority.Medium, null, parent1.Id, childRange, null, null, null).Value;

        // Act - Move child to parent2 (which expands parent2 to cover 2026-06-05 to 2026-06-15)
        var result = project.ChangeTaskPlacement(AnAuthorizedActor(), NoProjectAncestry(), child.Id, parent2.Id, null);

        // Assert
        result.IsSuccess.Should().BeTrue();
        parent2.PlannedDateRange!.Start.Should().Be(new LocalDate(2026, 6, 5));
        parent2.PlannedDateRange.End.Should().Be(new LocalDate(2026, 6, 15));
    }

    #endregion Date Rollup Tests

    #region DeleteTask Tests

    private static ProjectTask CreateTask(Project project, int number, Guid parentId) =>
        project.CreateTask(AnAuthorizedActor(), NoProjectAncestry(), number, $"Task {number}", null, ProjectTaskType.Task, Enums.TaskStatus.NotStarted, TaskPriority.Medium, null, parentId, null, null, null, null).Value;

    [Fact]
    public void DeleteTask_ShouldFail_WhenTaskNotFound()
    {
        // Arrange
        var (project, _) = CreateProjectWithLifecycle(("Plan", "Planning"));

        // Act
        var result = project.DeleteTask(AnAuthorizedActor(), NoProjectAncestry(), Guid.NewGuid());

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Task not found.");
    }

    [Fact]
    public void DeleteTask_ShouldFail_WhenTaskHasChildren()
    {
        // Arrange
        var (project, stages) = CreateProjectWithLifecycle(("Plan", "Planning"));
        var parent = CreateTask(project, 1, stages[0].Id);
        CreateTask(project, 2, parent.Id);

        // Act
        var result = project.DeleteTask(AnAuthorizedActor(), NoProjectAncestry(), parent.Id);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Cannot delete a task with children. Delete child tasks first.");
        project.Tasks.Should().HaveCount(2);
    }

    [Fact]
    public void DeleteTask_ShouldFail_WhenTaskHasAnActiveDependency()
    {
        // Arrange
        var (project, stages) = CreateProjectWithLifecycle(("Plan", "Planning"));
        var predecessor = CreateTask(project, 1, stages[0].Id);
        var successor = CreateTask(project, 2, stages[0].Id);
        predecessor.AddDependency(successor);

        // Act
        var result = project.DeleteTask(AnAuthorizedActor(), NoProjectAncestry(), predecessor.Id);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Cannot delete a task with active dependencies. Remove dependencies first.");
        project.Tasks.Should().HaveCount(2);
    }

    [Fact]
    public void DeleteTask_ShouldSucceed_WhenTaskHasOnlyRemovedDependencies()
    {
        // Arrange
        var (project, stages) = CreateProjectWithLifecycle(("Plan", "Planning"));
        var predecessor = CreateTask(project, 1, stages[0].Id);
        var successor = CreateTask(project, 2, stages[0].Id);
        predecessor.AddDependency(successor);
        predecessor.RemoveDependency(successor.Id, _dateTimeProvider.Now);

        // Act
        var result = project.DeleteTask(AnAuthorizedActor(), NoProjectAncestry(), predecessor.Id);

        // Assert
        result.IsSuccess.Should().BeTrue();
        project.Tasks.Should().ContainSingle().Which.Id.Should().Be(successor.Id);
    }

    #endregion DeleteTask Tests

    #region Task Authorization Tests

    private (Project Project, ProjectTask Task, Guid StageId) ProjectWithAssignedTask(Guid assigneeId)
    {
        var (project, stages) = CreateProjectWithLifecycle(("Plan", "Planning"));
        var task = project.CreateTask(
            AnAuthorizedActor(), NoProjectAncestry(), 1, "Design", "Sketch it", ProjectTaskType.Task,
            Enums.TaskStatus.NotStarted, TaskPriority.Medium, new Progress(0), stages[0].Id,
            null, null, 8m, new Dictionary<TaskRole, HashSet<Guid>> { [TaskRole.Assignee] = [assigneeId] }).Value;
        return (project, task, stages[0].Id);
    }

    private CSharpFunctionalExtensions.Result UpdateTask(
        Project project,
        ProjectTask task,
        Guid stageId,
        PpmActor actor,
        ProjectAncestryRoles? ancestry = null,
        string? name = null,
        Enums.TaskStatus? status = null,
        decimal? progress = null,
        FlexibleDateRange? dates = null,
        Guid? assignee = null,
        TaskPriority? priority = null,
        decimal? effort = null,
        Guid? parentId = null,
        bool omitAssignees = false,
        bool clearAssignees = false) =>
        project.UpdateTask(
            actor,
            ancestry ?? NoProjectAncestry(),
            task.Id,
            name ?? task.Name,
            task.Description,
            status ?? task.Status,
            priority ?? task.Priority,
            progress.HasValue ? new Progress(progress.Value) : task.Progress,
            parentId ?? stageId,
            dates ?? task.PlannedDateRange,
            task.PlannedDate,
            effort ?? task.EstimatedEffortHours,
            omitAssignees
                ? null
                : clearAssignees
                    ? []
                    : assignee.HasValue
                        ? new Dictionary<TaskRole, HashSet<Guid>> { [TaskRole.Assignee] = [assignee.Value] }
                        : task.Roles.GroupBy(r => r.Role).ToDictionary(g => g.Key, g => g.Select(r => r.EmployeeId).ToHashSet()),
            _dateTimeProvider.Now);

    [Fact]
    public void UpdateTask_ShouldKeepAssignees_WhenAnAssigneeUpdatesStatusAndOmitsTheAssignees()
    {
        // Arrange
        var assigneeId = Guid.NewGuid();
        var (project, task, stageId) = ProjectWithAssignedTask(assigneeId);

        // Act
        var result = UpdateTask(project, task, stageId, assigneeId.AsActor(), status: Enums.TaskStatus.InProgress, omitAssignees: true);

        // Assert
        result.IsSuccess.Should().BeTrue();
        task.Status.Should().Be(Enums.TaskStatus.InProgress);
        task.IsAssignedTo(assigneeId).Should().BeTrue();
    }

    [Fact]
    public void UpdateTask_ShouldKeepAssignees_WhenALeaderOmitsTheAssignees()
    {
        // Arrange
        var assigneeId = Guid.NewGuid();
        var (project, task, stageId) = ProjectWithAssignedTask(assigneeId);

        // Act
        var result = UpdateTask(project, task, stageId, AnAuthorizedActor(), name: "Renamed", omitAssignees: true);

        // Assert
        result.IsSuccess.Should().BeTrue();
        task.Name.Should().Be("Renamed");
        task.IsAssignedTo(assigneeId).Should().BeTrue();
    }

    [Fact]
    public void UpdateTask_ShouldClearAssignees_WhenALeaderSendsAnEmptyList()
    {
        // Arrange
        var assigneeId = Guid.NewGuid();
        var (project, task, stageId) = ProjectWithAssignedTask(assigneeId);

        // Act
        var result = UpdateTask(project, task, stageId, AnAuthorizedActor(), clearAssignees: true);

        // Assert
        result.IsSuccess.Should().BeTrue();
        task.IsAssignedTo(assigneeId).Should().BeFalse();
    }

    [Fact]
    public void UpdateTask_ShouldRefuseAndChangeNothing_WhenAnAssigneeChangesThePriority()
    {
        // Arrange
        var assigneeId = Guid.NewGuid();
        var (project, task, stageId) = ProjectWithAssignedTask(assigneeId);

        // Act
        var result = UpdateTask(project, task, stageId, assigneeId.AsActor(), status: Enums.TaskStatus.InProgress, priority: TaskPriority.High);

        // Assert
        result.IsFailure.Should().BeTrue();
        task.Priority.Should().Be(TaskPriority.Medium);
        task.Status.Should().Be(Enums.TaskStatus.NotStarted);
    }

    [Fact]
    public void UpdateTask_ShouldRefuseAndChangeNothing_WhenAnAssigneeChangesTheEffort()
    {
        // Arrange
        var assigneeId = Guid.NewGuid();
        var (project, task, stageId) = ProjectWithAssignedTask(assigneeId);

        // Act
        var result = UpdateTask(project, task, stageId, assigneeId.AsActor(), status: Enums.TaskStatus.InProgress, effort: 20m);

        // Assert
        result.IsFailure.Should().BeTrue();
        task.EstimatedEffortHours.Should().Be(8m);
        task.Status.Should().Be(Enums.TaskStatus.NotStarted);
    }

    [Fact]
    public void UpdateTask_ShouldRefuseAndChangeNothing_WhenAnAssigneeChangesTheParent()
    {
        // Arrange
        var assigneeId = Guid.NewGuid();
        var (project, task, stageId) = ProjectWithAssignedTask(assigneeId);
        var otherTask = CreateTask(project, 2, stageId);

        // Act
        var result = UpdateTask(project, task, stageId, assigneeId.AsActor(), status: Enums.TaskStatus.InProgress, parentId: otherTask.Id);

        // Assert
        result.IsFailure.Should().BeTrue();
        task.ParentId.Should().BeNull();
        task.Status.Should().Be(Enums.TaskStatus.NotStarted);
    }

    [Fact]
    public void UpdateTask_ShouldChangeEveryField_WhenActorLeadsTheProject()
    {
        // Arrange
        var (project, task, stageId) = ProjectWithAssignedTask(Guid.NewGuid());
        var newAssignee = Guid.NewGuid();
        var dates = new FlexibleDateRange(new LocalDate(2026, 3, 1), new LocalDate(2026, 3, 10));

        // Act
        var result = UpdateTask(project, task, stageId, AnAuthorizedActor(), name: "Build", status: Enums.TaskStatus.InProgress, progress: 40, dates: dates, assignee: newAssignee);

        // Assert
        result.IsSuccess.Should().BeTrue();
        task.Name.Should().Be("Build");
        task.Status.Should().Be(Enums.TaskStatus.InProgress);
        task.Progress.Value.Should().Be(40);
        task.PlannedDateRange.Should().Be(dates);
        task.IsAssignedTo(newAssignee).Should().BeTrue();
    }

    [Fact]
    public void UpdateTask_ShouldChangeStatusAndProgress_WhenActorIsAnAssigneeOfTheTask()
    {
        // Arrange
        var assigneeId = Guid.NewGuid();
        var (project, task, stageId) = ProjectWithAssignedTask(assigneeId);

        // Act
        var result = UpdateTask(project, task, stageId, assigneeId.AsActor(), status: Enums.TaskStatus.InProgress, progress: 50);

        // Assert
        result.IsSuccess.Should().BeTrue();
        task.Status.Should().Be(Enums.TaskStatus.InProgress);
        task.Progress.Value.Should().Be(50);
    }

    [Fact]
    public void UpdateTask_ShouldRefuseAndChangeNothing_WhenAnAssigneeChangesTheName()
    {
        // Arrange
        var assigneeId = Guid.NewGuid();
        var (project, task, stageId) = ProjectWithAssignedTask(assigneeId);

        // Act
        var result = UpdateTask(project, task, stageId, assigneeId.AsActor(), name: "Renamed", status: Enums.TaskStatus.InProgress);

        // Assert
        result.IsFailure.Should().BeTrue();
        task.Name.Should().Be("Design");
        task.Status.Should().Be(Enums.TaskStatus.NotStarted);
    }

    [Fact]
    public void UpdateTask_ShouldRefuseAndChangeNothing_WhenAnAssigneeChangesThePlannedDates()
    {
        // Arrange
        var assigneeId = Guid.NewGuid();
        var (project, task, stageId) = ProjectWithAssignedTask(assigneeId);
        var dates = new FlexibleDateRange(new LocalDate(2026, 3, 1), new LocalDate(2026, 3, 10));

        // Act
        var result = UpdateTask(project, task, stageId, assigneeId.AsActor(), dates: dates);

        // Assert
        result.IsFailure.Should().BeTrue();
        task.PlannedDateRange.Should().BeNull();
    }

    [Fact]
    public void UpdateTask_ShouldRefuse_WhenAnAssigneeChangesTheAssignees()
    {
        // Arrange
        var assigneeId = Guid.NewGuid();
        var (project, task, stageId) = ProjectWithAssignedTask(assigneeId);

        // Act
        var result = UpdateTask(project, task, stageId, assigneeId.AsActor(), assignee: Guid.NewGuid());

        // Assert
        result.IsFailure.Should().BeTrue();
        task.IsAssignedTo(assigneeId).Should().BeTrue();
    }

    [Fact]
    public void UpdateTask_ShouldRefuseStatusChange_WhenActorIsNotAnAssigneeAndDoesNotLead()
    {
        // Arrange
        var (project, task, stageId) = ProjectWithAssignedTask(Guid.NewGuid());

        // Act
        var result = UpdateTask(project, task, stageId, Guid.NewGuid().AsActor(), status: Enums.TaskStatus.InProgress);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("assignees");
        task.Status.Should().Be(Enums.TaskStatus.NotStarted);
    }

    [Fact]
    public void UpdateTask_ShouldSucceed_WhenNothingChangesAndActorIsNeitherAssigneeNorLeader()
    {
        // Arrange
        var (project, task, stageId) = ProjectWithAssignedTask(Guid.NewGuid());

        // Act
        var result = UpdateTask(project, task, stageId, AnUnauthorizedActor());

        // Assert
        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void UpdateTask_ShouldChangeLeaderOnlyFields_WhenActorLeadsThroughThePortfolio()
    {
        // Arrange
        var leaderId = Guid.NewGuid();
        var (project, task, stageId) = ProjectWithAssignedTask(Guid.NewGuid());
        var ancestry = WithPortfolioRole(project.PortfolioId, leaderId, ProjectPortfolioRole.Owner);

        // Act
        var result = UpdateTask(project, task, stageId, leaderId.AsActor(), ancestry, name: "Renamed");

        // Assert
        result.IsSuccess.Should().BeTrue();
        task.Name.Should().Be("Renamed");
    }

    [Fact]
    public void CreateTask_ShouldFail_WhenActorDoesNotLeadTheProject()
    {
        // Arrange
        var (project, stages) = CreateProjectWithLifecycle(("Plan", "Planning"));

        // Act
        var result = project.CreateTask(AnUnauthorizedActor(), NoProjectAncestry(), 1, "Design", null, ProjectTaskType.Task, Enums.TaskStatus.NotStarted, TaskPriority.Medium, new Progress(0), stages[0].Id, null, null, null, null);

        // Assert
        result.IsFailure.Should().BeTrue();
        project.Tasks.Should().BeEmpty();
    }

    [Fact]
    public void DeleteTask_ShouldFail_WhenActorOnlyAssignedToTheTask()
    {
        // Arrange
        var assigneeId = Guid.NewGuid();
        var (project, task, _) = ProjectWithAssignedTask(assigneeId);

        // Act
        var result = project.DeleteTask(assigneeId.AsActor(), NoProjectAncestry(), task.Id);

        // Assert
        result.IsFailure.Should().BeTrue();
        project.Tasks.Should().ContainSingle();
    }

    [Fact]
    public void ChangeTaskPlacement_ShouldFail_WhenActorOnlyAssignedToTheTask()
    {
        // Arrange
        var assigneeId = Guid.NewGuid();
        var (project, task, stageId) = ProjectWithAssignedTask(assigneeId);

        // Act
        var result = project.ChangeTaskPlacement(assigneeId.AsActor(), NoProjectAncestry(), task.Id, stageId, 1);

        // Assert
        result.IsFailure.Should().BeTrue();
    }

    [Fact]
    public void AddTaskDependency_ShouldFailForAnAssigneeAndSucceedForALeader()
    {
        // Arrange
        var assigneeId = Guid.NewGuid();
        var (project, task, stageId) = ProjectWithAssignedTask(assigneeId);
        var other = CreateTask(project, 2, stageId);

        // Act
        var denied = project.AddTaskDependency(assigneeId.AsActor(), NoProjectAncestry(), task.Id, other.Id);
        var allowed = project.AddTaskDependency(AnAuthorizedActor(), NoProjectAncestry(), task.Id, other.Id);
        var removeDenied = project.RemoveTaskDependency(assigneeId.AsActor(), NoProjectAncestry(), task.Id, other.Id, _dateTimeProvider.Now);
        var removed = project.RemoveTaskDependency(AnAuthorizedActor(), NoProjectAncestry(), task.Id, other.Id, _dateTimeProvider.Now);

        // Assert
        denied.IsFailure.Should().BeTrue();
        allowed.IsSuccess.Should().BeTrue();
        removeDenied.IsFailure.Should().BeTrue();
        removed.IsSuccess.Should().BeTrue();
    }

    #endregion Task Authorization Tests

    #region Dependency Loop Tests

    /// <summary>A project with <paramref name="count"/> top-level tasks in its only stage.</summary>
    private (Project Project, Guid StageId, List<ProjectTask> Tasks) ProjectWithPlan(int count)
    {
        var (project, stages) = CreateProjectWithLifecycle(("Plan", "Planning"));
        var stageId = stages[0].Id;
        return (project, stageId, project.WithTasks(count, stageId));
    }

    private static CSharpFunctionalExtensions.Result Depend(Project project, ProjectTask predecessor, ProjectTask successor) =>
        project.AddTaskDependency(PpmActor.System, ProjectAncestryRoles.None, predecessor.Id, successor.Id);

    private static void Nest(Project project, ProjectTask child, ProjectTask parent) =>
        project.ChangeTaskPlacement(PpmActor.System, ProjectAncestryRoles.None, child.Id, parent.Id, null).IsSuccess.Should().BeTrue();

    [Fact]
    public void AddTaskDependency_ShouldFail_WhenItClosesADirectLoop()
    {
        // Arrange
        var (project, _, tasks) = ProjectWithPlan(2);
        Depend(project, tasks[0], tasks[1]).IsSuccess.Should().BeTrue();

        // Act
        var result = Depend(project, tasks[1], tasks[0]);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be($"{tasks[0].Key} already leads back to {tasks[1].Key}, so this dependency would create a loop.");
        tasks[1].Successors.Should().BeEmpty();
    }

    [Fact]
    public void AddTaskDependency_ShouldFail_WhenItClosesAnIndirectLoop()
    {
        // Arrange
        var (project, _, tasks) = ProjectWithPlan(3);
        Depend(project, tasks[0], tasks[1]).IsSuccess.Should().BeTrue();
        Depend(project, tasks[1], tasks[2]).IsSuccess.Should().BeTrue();

        // Act
        var result = Depend(project, tasks[2], tasks[0]);

        // Assert
        result.IsFailure.Should().BeTrue();
    }

    [Fact]
    public void AddTaskDependency_ShouldSucceed_ForADiamond()
    {
        // Arrange
        var (project, _, tasks) = ProjectWithPlan(4);
        Depend(project, tasks[0], tasks[1]).IsSuccess.Should().BeTrue();
        Depend(project, tasks[0], tasks[2]).IsSuccess.Should().BeTrue();
        Depend(project, tasks[1], tasks[3]).IsSuccess.Should().BeTrue();

        // Act
        var result = Depend(project, tasks[2], tasks[3]);

        // Assert
        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void AddTaskDependency_ShouldFail_WhenItClosesALoopThroughASummaryTask()
    {
        // Arrange
        var (project, _, tasks) = ProjectWithPlan(3);
        var (outside, summary, subtask) = (tasks[0], tasks[1], tasks[2]);
        Nest(project, subtask, summary);
        Depend(project, outside, summary).IsSuccess.Should().BeTrue();

        // Act
        var result = Depend(project, subtask, outside);

        // Assert
        result.IsFailure.Should().BeTrue();
    }

    [Fact]
    public void AddTaskDependency_ShouldFail_BetweenATaskAndItsOwnSummaryTask()
    {
        // Arrange
        var (project, _, tasks) = ProjectWithPlan(3);
        var (summary, subtask, nested) = (tasks[0], tasks[1], tasks[2]);
        Nest(project, subtask, summary);
        Nest(project, nested, subtask);

        // Act
        var down = Depend(project, summary, nested);
        var up = Depend(project, nested, summary);

        // Assert
        down.IsFailure.Should().BeTrue();
        down.Error.Should().Be("A task cannot depend on its own summary task or subtask.");
        up.IsFailure.Should().BeTrue();
    }

    [Fact]
    public void AddTaskDependency_ShouldSucceed_WhenThePlanAlreadyHoldsAnUnrelatedLoop()
    {
        // Arrange
        var (project, _, tasks) = ProjectWithPlan(4);
        tasks[0].AddDependency(tasks[1]).IsSuccess.Should().BeTrue();
        tasks[1].AddDependency(tasks[0]).IsSuccess.Should().BeTrue();

        // Act
        var result = Depend(project, tasks[2], tasks[3]);

        // Assert
        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void ChangeTaskPlacement_ShouldFail_WhenTheMoveClosesADependencyLoop()
    {
        // Arrange
        var (project, _, tasks) = ProjectWithPlan(4);
        var (first, second, summary, subtask) = (tasks[0], tasks[1], tasks[2], tasks[3]);
        Nest(project, subtask, summary);
        Depend(project, first, second).IsSuccess.Should().BeTrue();
        Depend(project, second, summary).IsSuccess.Should().BeTrue();

        // Act
        var result = project.ChangeTaskPlacement(PpmActor.System, ProjectAncestryRoles.None, first.Id, summary.Id, null);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be($"Moving {first.Key} there would create a dependency loop.");
        first.ParentId.Should().BeNull();
    }

    [Fact]
    public void ChangeTaskPlacement_ShouldFail_WhenTheMovePutsATaskUnderItsOwnDependency()
    {
        // Arrange
        var (project, _, tasks) = ProjectWithPlan(2);
        Depend(project, tasks[0], tasks[1]).IsSuccess.Should().BeTrue();

        // Act
        var result = project.ChangeTaskPlacement(PpmActor.System, ProjectAncestryRoles.None, tasks[1].Id, tasks[0].Id, null);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be($"Moving {tasks[1].Key} there would leave a task depending on its own summary task or subtask.");
    }

    [Fact]
    public void ChangeTaskPlacement_ShouldSucceed_WhenTheMovedTaskHasDependenciesButNoLoop()
    {
        // Arrange
        var (project, _, tasks) = ProjectWithPlan(3);
        Depend(project, tasks[0], tasks[1]).IsSuccess.Should().BeTrue();

        // Act
        var result = project.ChangeTaskPlacement(PpmActor.System, ProjectAncestryRoles.None, tasks[1].Id, tasks[2].Id, null);

        // Assert
        result.IsSuccess.Should().BeTrue();
        tasks[1].ParentId.Should().Be(tasks[2].Id);
    }

    [Fact]
    public void AddTaskDependency_ShouldSayATaskCannotDependOnItself_ForASummaryTask()
    {
        // Arrange
        var (project, _, tasks) = ProjectWithPlan(3);
        Nest(project, tasks[1], tasks[0]);
        Nest(project, tasks[2], tasks[0]);

        // Act
        var result = Depend(project, tasks[0], tasks[0]);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("A task cannot depend on itself.");
    }

    [Fact]
    public void AddTaskDependency_ShouldFail_WhenItJoinsTwoExistingLoops()
    {
        // Arrange
        var (project, _, tasks) = ProjectWithPlan(4);
        tasks[0].AddDependency(tasks[1]).IsSuccess.Should().BeTrue();
        tasks[1].AddDependency(tasks[0]).IsSuccess.Should().BeTrue();
        tasks[2].AddDependency(tasks[3]).IsSuccess.Should().BeTrue();
        tasks[3].AddDependency(tasks[2]).IsSuccess.Should().BeTrue();
        Depend(project, tasks[1], tasks[2]).IsSuccess.Should().BeTrue();

        // Act
        var result = Depend(project, tasks[3], tasks[0]);

        // Assert
        result.IsFailure.Should().BeTrue();
    }

    [Fact]
    public void UpdateTask_ShouldLeaveTheTaskUnchanged_WhenTheMoveClosesADependencyLoop()
    {
        // Arrange
        var (project, _, tasks) = ProjectWithPlan(4);
        var (first, second, summary, subtask) = (tasks[0], tasks[1], tasks[2], tasks[3]);
        Nest(project, subtask, summary);
        Depend(project, first, second).IsSuccess.Should().BeTrue();
        Depend(project, second, summary).IsSuccess.Should().BeTrue();
        var originalName = first.Name;

        // Act
        var result = project.UpdateTask(PpmActor.System, ProjectAncestryRoles.None, first.Id, "Renamed", first.Description,
            first.Status, first.Priority, first.Progress, summary.Id, first.PlannedDateRange, first.PlannedDate,
            first.EstimatedEffortHours, null, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be($"Moving {first.Key} there would create a dependency loop.");
        first.Name.Should().Be(originalName);
        first.ParentId.Should().BeNull();
    }

    [Fact]
    public void UpdateTask_ShouldSayATaskCannotMoveUnderItsSubtask_WhenItsSubtasksHaveDependencies()
    {
        // Arrange
        var (project, _, tasks) = ProjectWithPlan(3);
        var (summary, first, second) = (tasks[0], tasks[1], tasks[2]);
        Nest(project, first, summary);
        Nest(project, second, summary);
        Depend(project, second, first).IsSuccess.Should().BeTrue();

        // Act
        var result = project.UpdateTask(PpmActor.System, ProjectAncestryRoles.None, summary.Id, summary.Name, summary.Description,
            summary.Status, summary.Priority, summary.Progress, first.Id, summary.PlannedDateRange, summary.PlannedDate,
            summary.EstimatedEffortHours, null, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("A task cannot be moved under one of its descendants.");
    }

    [Fact]
    public void ChangeTaskPlacement_ShouldSucceed_WhenTakingTheLastSubtaskOutOfASummaryOnAnExistingLoop()
    {
        // Arrange
        var (project, stageId, tasks) = ProjectWithPlan(3);
        var (summary, subtask, other) = (tasks[0], tasks[1], tasks[2]);
        Nest(project, subtask, summary);
        summary.AddDependency(other).IsSuccess.Should().BeTrue();
        other.AddDependency(summary).IsSuccess.Should().BeTrue();

        // Act
        var result = project.ChangeTaskPlacement(PpmActor.System, ProjectAncestryRoles.None, subtask.Id, stageId, null);

        // Assert
        result.IsSuccess.Should().BeTrue();
        subtask.ParentId.Should().BeNull();
    }

    [Fact]
    public void ChangeTaskPlacement_ShouldFail_WhenAMovedSubtaskWouldDependOnItsNewSummaryTask()
    {
        // Arrange
        var (project, _, tasks) = ProjectWithPlan(3);
        var (moved, subtask, target) = (tasks[0], tasks[1], tasks[2]);
        Nest(project, subtask, moved);
        Depend(project, subtask, target).IsSuccess.Should().BeTrue();

        // Act
        var result = project.ChangeTaskPlacement(PpmActor.System, ProjectAncestryRoles.None, moved.Id, target.Id, null);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be($"Moving {moved.Key} there would leave a task depending on its own summary task or subtask.");
        moved.ParentId.Should().BeNull();
    }

    [Fact]
    public void ChangeTaskPlacement_ShouldFail_WhenMovingATaskOutFromUnderASummaryItDependsOnClosesALoop()
    {
        // Arrange
        var (project, stageId, tasks) = ProjectWithPlan(3);
        var (summary, linked, sibling) = (tasks[0], tasks[1], tasks[2]);
        Nest(project, linked, summary);
        Nest(project, sibling, summary);
        linked.AddDependency(summary).IsSuccess.Should().BeTrue();
        Depend(project, sibling, linked).IsSuccess.Should().BeTrue();

        // Act
        var result = project.ChangeTaskPlacement(PpmActor.System, ProjectAncestryRoles.None, linked.Id, stageId, null);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be($"Moving {linked.Key} there would create a dependency loop.");
        linked.ParentId.Should().Be(summary.Id);
    }

    [Fact]
    public void AddTaskDependency_ShouldBeRefusedAsUnauthorized_BeforeTheLoopCheck_ForAnActorWithoutLeadership()
    {
        // Arrange
        var (project, _, tasks) = ProjectWithPlan(2);
        Depend(project, tasks[0], tasks[1]).IsSuccess.Should().BeTrue();
        var outsider = new PpmActor(Guid.NewGuid(), false, "outsider");

        // Act
        var result = project.AddTaskDependency(outsider, ProjectAncestryRoles.None, tasks[1].Id, tasks[0].Id);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().NotContain("loop");
        tasks[1].Successors.Should().BeEmpty();
    }

    #endregion Dependency Loop Tests
}
