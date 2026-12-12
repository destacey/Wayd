using NodaTime;
using Wayd.Common.Domain.Enums.Work;
using Wayd.Common.Domain.StatusWorkflows;
using Wayd.Common.Domain.StatusWorkflows.Enums;
using Wayd.Tests.Shared;
using Wayd.Work.Domain.Interfaces;
using Wayd.Work.Domain.Models;
using Wayd.Work.Domain.Tests.Data;

namespace Wayd.Work.Domain.Tests.Sut.Models;

public class WorkItemTests
{
    private readonly TestingDateTimeProvider _dateTimeProvider;
    private readonly WorkItemFaker _workItemFaker;
    private readonly WorkTypeFaker _workTypeFaker;

    public WorkItemTests()
    {
        _dateTimeProvider = new(new DateTime(2024, 04, 01, 11, 0, 0));
        _workItemFaker = new WorkItemFaker();
        _workTypeFaker = new WorkTypeFaker();
    }

    #region UpdateParent

    [Fact]
    public void UpdateParent_WithNoParent_SetNullParent_ShouldSucceed()
    {
        // Arrange
        var workItem = _workItemFaker.Generate();
        IWorkItemParentInfo? parentInfo = null;

        // Act
        var result = workItem.UpdateParent(parentInfo, workItem.Type);

        // Assert
        result.IsSuccess.Should().BeTrue();
        workItem.ParentId.Should().BeNull();
        workItem.ParentProjectId.Should().BeNull();
    }

    [Fact]
    public void UpdateParent_WithParent_SetNullParent_ShouldSucceed()
    {
        // Arrange
        var workItem = _workItemFaker.WithParentId(Guid.NewGuid()).WithParentProjectId(Guid.NewGuid()).Generate();
        IWorkItemParentInfo? parentInfo = null;

        // Act
        var result = workItem.UpdateParent(parentInfo, workItem.Type);

        // Assert
        result.IsSuccess.Should().BeTrue();
        workItem.ParentId.Should().BeNull();
        workItem.ParentProjectId.Should().BeNull();
    }

    [Fact]
    public void UpdateParent_StoryWithNoParent_SetEpicParent_ShouldSucceed()
    {
        // Arrange
        var storyWorkType = _workTypeFaker.AsStory().Generate();
        var epicWorkType = _workTypeFaker.AsEpic().Generate();
        var workItem = _workItemFaker.WithType(storyWorkType).Generate();
        var parentInfo = new TestParentInfo(Guid.NewGuid(), 123456, epicWorkType.Level!.Tier, epicWorkType.Level.Order);

        // Act
        var result = workItem.UpdateParent(parentInfo, workItem.Type);

        // Assert
        result.IsSuccess.Should().BeTrue();
        workItem.ParentId.Should().Be(parentInfo.Id);
        workItem.ParentProjectId.Should().BeNull();
    }

    [Fact]
    public void UpdateParent_FeatureWithNoParent_SetEpicParent_ShouldSucceed()
    {
        // Arrange
        var featureWorkType = _workTypeFaker.AsFeature().Generate();
        var epicWorkType = _workTypeFaker.AsEpic().Generate();
        var projectId = Guid.NewGuid();
        var workItem = _workItemFaker.WithType(featureWorkType).WithProjectId(projectId).Generate();
        var parentProjectId = Guid.NewGuid();
        var parentInfo = new TestParentInfo(Guid.NewGuid(), 123456, epicWorkType.Level!.Tier, epicWorkType.Level.Order, parentProjectId);

        // Act
        var result = workItem.UpdateParent(parentInfo, workItem.Type);

        // Assert
        result.IsSuccess.Should().BeTrue();
        workItem.ParentId.Should().Be(parentInfo.Id);
        workItem.ParentProjectId.Should().Be(parentProjectId);
        workItem.ProjectId.Should().Be(projectId);
    }

    [Fact]
    public void UpdateParent_StoryWithNoParent_SetStoryParent_ShouldFail()
    {
        // Arrange
        var storyWorkType = _workTypeFaker.AsStory().Generate();
        var workItem = _workItemFaker.WithType(storyWorkType).Generate();
        var parentInfo = new TestParentInfo(Guid.NewGuid(), 123456, storyWorkType.Level!.Tier, storyWorkType.Level.Order);

        // Act
        var result = workItem.UpdateParent(parentInfo, workItem.Type);

        // Assert
        result.IsFailure.Should().BeTrue();
        workItem.ParentId.Should().BeNull();
        workItem.ParentProjectId.Should().BeNull();
        result.Error.Should().Be("Only portfolio tier work items can be parents.");
    }

    [Fact]
    public void UpdateParent_StoryWithNoParent_SetOtherParent_ShouldFail()
    {
        // Arrange
        var storyWorkType = _workTypeFaker.AsStory().Generate();
        var otherWorkType = _workTypeFaker.AsOther().Generate();
        var workItem = _workItemFaker.WithType(storyWorkType).Generate();
        var parentInfo = new TestParentInfo(Guid.NewGuid(), 123456, otherWorkType.Level!.Tier, otherWorkType.Level.Order);

        // Act
        var result = workItem.UpdateParent(parentInfo, workItem.Type);

        // Assert
        result.IsFailure.Should().BeTrue();
        workItem.ParentId.Should().BeNull();
        workItem.ParentProjectId.Should().BeNull();
        result.Error.Should().Be("Only portfolio tier work items can be parents.");
    }

    [Fact]
    public void UpdateParent_FeatureWithNoParent_SetOtherParent_ShouldFail()
    {
        // Arrange
        var featureWorkType = _workTypeFaker.AsFeature().Generate();
        var otherWorkType = _workTypeFaker.AsOther().Generate();
        var workItem = _workItemFaker.WithType(featureWorkType).Generate();
        var parentInfo = new TestParentInfo(Guid.NewGuid(), 123456, otherWorkType.Level!.Tier, otherWorkType.Level.Order);

        // Act
        var result = workItem.UpdateParent(parentInfo, workItem.Type);

        // Assert
        result.IsFailure.Should().BeTrue();
        workItem.ParentId.Should().BeNull();
        workItem.ParentProjectId.Should().BeNull();
        result.Error.Should().Be("Only portfolio tier work items can be parents.");
    }

    [Fact]
    public void UpdateParent_FeatureWithNoParent_SetStoryParent_ShouldFail()
    {
        // Arrange
        var featureWorkType = _workTypeFaker.AsFeature().Generate();
        var storyWorkType = _workTypeFaker.AsStory().Generate();
        var workItem = _workItemFaker.WithType(featureWorkType).Generate();
        var parentInfo = new TestParentInfo(Guid.NewGuid(), 123456, storyWorkType.Level!.Tier, storyWorkType.Level.Order);

        // Act
        var result = workItem.UpdateParent(parentInfo, workItem.Type);

        // Assert
        result.IsFailure.Should().BeTrue();
        workItem.ParentId.Should().BeNull();
        workItem.ParentProjectId.Should().BeNull();
        result.Error.Should().Be("Only portfolio tier work items can be parents.");
    }

    [Fact]
    public void UpdateParent_FeatureWithNoParent_SetFeatureParent_ShouldFail()
    {
        // Arrange
        var featureWorkType = _workTypeFaker.AsFeature().Generate();
        var workItem = _workItemFaker.WithType(featureWorkType).Generate();
        var parentInfo = new TestParentInfo(Guid.NewGuid(), 123456, featureWorkType.Level!.Tier, featureWorkType.Level.Order);

        // Act
        var result = workItem.UpdateParent(parentInfo, workItem.Type);

        // Assert
        result.IsFailure.Should().BeTrue();
        workItem.ParentId.Should().BeNull();
        workItem.ParentProjectId.Should().BeNull();
        result.Error.Should().Be("The parent must be a higher level than the work item.");
    }

    [Fact]
    public void UpdateParent_StoryWithParent_SetEpicParent_ShouldSucceed()
    {
        // Arrange
        var storyWorkType = _workTypeFaker.AsStory().Generate();
        var epicWorkType = _workTypeFaker.AsEpic().Generate();
        var workItem = _workItemFaker.WithType(storyWorkType).WithParentId(Guid.NewGuid()).Generate();
        var parentInfo = new TestParentInfo(Guid.NewGuid(), 123456, epicWorkType.Level!.Tier, epicWorkType.Level.Order, Guid.NewGuid());

        // Act
        var result = workItem.UpdateParent(parentInfo, workItem.Type);

        // Assert
        result.IsSuccess.Should().BeTrue();
        workItem.ParentId.Should().Be(parentInfo.Id);
        workItem.ParentProjectId.Should().Be(parentInfo.ProjectId);
    }

    [Fact]
    public void UpdateParent_FeatureWithParent_SetEpicParent_ShouldSucceed()
    {
        // Arrange
        var featureWorkType = _workTypeFaker.AsFeature().Generate();
        var epicWorkType = _workTypeFaker.AsEpic().Generate();
        var workItem = _workItemFaker.WithType(featureWorkType).WithParentId(Guid.NewGuid()).Generate();
        var parentInfo = new TestParentInfo(Guid.NewGuid(), 123456, epicWorkType.Level!.Tier, epicWorkType.Level.Order, Guid.NewGuid());

        // Act
        var result = workItem.UpdateParent(parentInfo, workItem.Type);

        // Assert
        result.IsSuccess.Should().BeTrue();
        workItem.ParentId.Should().Be(parentInfo.Id);
        workItem.ParentProjectId.Should().Be(parentInfo.ProjectId);
    }

    [Fact]
    public void UpdateParent_FeatureWithProjectId_SetEpicParentWithDifferentProjectId_ShouldSucceed()
    {
        // Arrange
        var featureWorkType = _workTypeFaker.AsFeature().Generate();
        var epicWorkType = _workTypeFaker.AsEpic().Generate();
        var featureProjectId = Guid.NewGuid();
        var workItem = _workItemFaker.WithType(featureWorkType).WithParentId(Guid.NewGuid()).WithProjectId(featureProjectId).Generate();
        var parentInfo = new TestParentInfo(Guid.NewGuid(), 123456, epicWorkType.Level!.Tier, epicWorkType.Level.Order, Guid.NewGuid());

        // Act
        var result = workItem.UpdateParent(parentInfo, workItem.Type);

        // Assert
        result.IsSuccess.Should().BeTrue();
        workItem.ParentId.Should().Be(parentInfo.Id);
        workItem.ParentProjectId.Should().Be(parentInfo.ProjectId);
        workItem.ProjectId.Should().Be(featureProjectId);
    }

    [Fact]
    public void UpdateParent_FeatureWithProjectId_SetEpicParentWithSameProjectId_ShouldSucceed()
    {
        // Arrange
        var featureWorkType = _workTypeFaker.AsFeature().Generate();
        var epicWorkType = _workTypeFaker.AsEpic().Generate();
        var projectId = Guid.NewGuid();
        var workItem = _workItemFaker.WithType(featureWorkType).WithParentId(Guid.NewGuid()).WithProjectId(projectId).Generate();
        var parentInfo = new TestParentInfo(Guid.NewGuid(), 123456, epicWorkType.Level!.Tier, epicWorkType.Level.Order, projectId);

        // Act
        var result = workItem.UpdateParent(parentInfo, workItem.Type);

        // Assert
        result.IsSuccess.Should().BeTrue();
        workItem.ParentId.Should().Be(parentInfo.Id);
        workItem.ParentProjectId.Should().Be(projectId);
        workItem.ProjectId.Should().BeNull();
    }

    [Fact]
    public void UpdateParent_StoryWithParent_SetStoryParent_ShouldFail()
    {
        // Arrange
        var storyWorkType = _workTypeFaker.AsStory().Generate();
        var expectedParentId = Guid.NewGuid();
        var expectedParentProjectId = Guid.NewGuid();
        var workItem = _workItemFaker.WithType(storyWorkType).WithParentId(expectedParentId).WithParentProjectId(expectedParentProjectId).Generate();
        var parentInfo = new TestParentInfo(Guid.NewGuid(), 123456, storyWorkType.Level!.Tier, storyWorkType.Level.Order);

        // Act
        var result = workItem.UpdateParent(parentInfo, workItem.Type);

        // Assert
        result.IsFailure.Should().BeTrue();
        workItem.ParentId.Should().Be(expectedParentId);
        workItem.ParentProjectId.Should().Be(expectedParentProjectId);
        result.Error.Should().Be("Only portfolio tier work items can be parents.");
    }

    [Fact]
    public void UpdateParent_StoryWithParent_SetOtherParent_ShouldFail()
    {
        // Arrange
        var storyWorkType = _workTypeFaker.AsStory().Generate();
        var otherWorkType = _workTypeFaker.AsOther().Generate();
        var expectedParentId = Guid.NewGuid();
        var expectedParentProjectId = Guid.NewGuid();
        var workItem = _workItemFaker.WithType(storyWorkType).WithParentId(expectedParentId).WithParentProjectId(expectedParentProjectId).Generate();
        var parentInfo = new TestParentInfo(Guid.NewGuid(), 123456, otherWorkType.Level!.Tier, otherWorkType.Level.Order);

        // Act
        var result = workItem.UpdateParent(parentInfo, workItem.Type);

        // Assert
        result.IsFailure.Should().BeTrue();
        workItem.ParentId.Should().Be(expectedParentId);
        workItem.ParentProjectId.Should().Be(expectedParentProjectId);
        result.Error.Should().Be("Only portfolio tier work items can be parents.");
    }

    [Fact]
    public void UpdateParent_FeatureWithParent_SetOtherParent_ShouldFail()
    {
        // Arrange
        var featureWorkType = _workTypeFaker.AsFeature().Generate();
        var otherWorkType = _workTypeFaker.AsOther().Generate();
        var expectedParentId = Guid.NewGuid();
        var workItem = _workItemFaker.WithType(featureWorkType).WithParentId(expectedParentId).Generate();
        var parentInfo = new TestParentInfo(Guid.NewGuid(), 123456, otherWorkType.Level!.Tier, otherWorkType.Level.Order, Guid.NewGuid());

        // Act
        var result = workItem.UpdateParent(parentInfo, workItem.Type);

        // Assert
        result.IsFailure.Should().BeTrue();
        workItem.ParentId.Should().Be(expectedParentId);
        workItem.ParentProjectId.Should().BeNull();
        result.Error.Should().Be("Only portfolio tier work items can be parents.");
    }

    [Fact]
    public void UpdateParent_FeatureWithParent_SetStoryParent_ShouldFail()
    {
        // Arrange
        var featureWorkType = _workTypeFaker.AsFeature().Generate();
        var storyWorkType = _workTypeFaker.AsStory().Generate();
        var expectedParentId = Guid.NewGuid();
        var workItem = _workItemFaker.WithType(featureWorkType).WithParentId(expectedParentId).Generate();
        var parentInfo = new TestParentInfo(Guid.NewGuid(), 123456, storyWorkType.Level!.Tier, storyWorkType.Level.Order, Guid.NewGuid());

        // Act
        var result = workItem.UpdateParent(parentInfo, workItem.Type);

        // Assert
        result.IsFailure.Should().BeTrue();
        workItem.ParentId.Should().Be(expectedParentId);
        workItem.ParentProjectId.Should().BeNull();
        result.Error.Should().Be("Only portfolio tier work items can be parents.");
    }

    [Fact]
    public void UpdateParent_FeatureWithParent_SetFeatureParent_ShouldFail()
    {
        // Arrange
        var featureWorkType = _workTypeFaker.AsFeature().Generate();
        var expectedParentId = Guid.NewGuid();
        var workItem = _workItemFaker.WithType(featureWorkType).WithParentId(expectedParentId).Generate();
        var parentInfo = new TestParentInfo(Guid.NewGuid(), 123456, featureWorkType.Level!.Tier, featureWorkType.Level.Order, Guid.NewGuid());

        // Act
        var result = workItem.UpdateParent(parentInfo, workItem.Type);

        // Assert
        result.IsFailure.Should().BeTrue();
        workItem.ParentId.Should().Be(expectedParentId);
        workItem.ParentProjectId.Should().BeNull();
        result.Error.Should().Be("The parent must be a higher level than the work item.");
    }

    [Fact]
    public void UpdateParent_FeatureWithParentAndWithoutLevel_SetFeatureParent_ShouldFail()
    {
        // Arrange
        var workItemType = _workTypeFaker.AsFeature().Generate();
        var parentType = _workTypeFaker.AsFeature().Generate();

        workItemType.Level = null;

        var expectedParentId = Guid.NewGuid();
        var workItem = _workItemFaker.WithType(workItemType).WithParentId(expectedParentId).Generate();
        var parentInfo = new TestParentInfo(Guid.NewGuid(), 123456, parentType.Level!.Tier, parentType.Level.Order, Guid.NewGuid());

        // Act
        var result = workItem.UpdateParent(parentInfo, workItem.Type);

        // Assert
        result.IsFailure.Should().BeTrue();
        workItem.ParentId.Should().Be(expectedParentId);
        workItem.ParentProjectId.Should().BeNull();
        result.Error.Should().Be("Unable to set the work item parent without the type and level.");
    }

    #endregion UpdateParent

    #region Estimates

    [Fact]
    public void CreateExternal_WithEstimates_KeepsEachEstimateSeparately()
    {
        // Arrange
        var workspace = new WorkspaceFaker().AsExternal().Generate();
        var workType = _workTypeFaker.AsStory().Generate();
        var now = _dateTimeProvider.Now;

        // Act
        var workItem = WorkItem.CreateExternal(workspace, 1, "Title", workType, WorkItemStatuses.Create(), null, null,
            now, null, now, null, null, null, 0, storyPoints: 3, effort: 8, size: 5, null, null, null, null);

        // Assert
        workItem.StoryPoints.Should().Be(3);
        workItem.Effort.Should().Be(8);
        workItem.Size.Should().Be(5);
    }

    [Fact]
    public void CreateExternal_WithExtendedProps_KeysThemToTheNewItemAndKeepsEveryField()
    {
        // Arrange - the sync builds the row before the item exists, so it carries an empty id
        var workspace = new WorkspaceFaker().AsExternal().Generate();
        var workType = _workTypeFaker.AsStory().Generate();
        var now = _dateTimeProvider.Now;
        var extended = WorkItemExtended.Create(Guid.Empty, "Team", "assignee", "author", "editor",
            description: "Description", acceptanceCriteria: "Criteria", reproSteps: "Steps");

        // Act
        var workItem = WorkItem.CreateExternal(workspace, 1, "Title", workType, WorkItemStatuses.Create(), null, null,
            now, null, now, null, null, null, 0, null, null, null, null, null, null, extended);

        // Assert
        workItem.ExtendedProps.Should().NotBeNull();
        workItem.ExtendedProps!.Id.Should().Be(workItem.Id);
        workItem.ExtendedProps.ExternalTeamIdentifier.Should().Be("Team");
        workItem.ExtendedProps.AssignedToExternalId.Should().Be("assignee");
        workItem.ExtendedProps.CreatedByExternalId.Should().Be("author");
        workItem.ExtendedProps.LastModifiedByExternalId.Should().Be("editor");
        workItem.ExtendedProps.Description.Should().Be("Description");
        workItem.ExtendedProps.AcceptanceCriteria.Should().Be("Criteria");
        workItem.ExtendedProps.ReproSteps.Should().Be("Steps");
    }

    [Fact]
    public void Update_WithEstimates_ReplacesEachEstimate()
    {
        // Arrange
        var workItem = _workItemFaker.Generate();

        // Act
        workItem.Update(workItem.Title, workItem.Type, workItem.CurrentStatus(), null, null,
            _dateTimeProvider.Now, null, null, null, 0, storyPoints: null, effort: 13, size: 2, null, null, null, null);

        // Assert
        workItem.StoryPoints.Should().BeNull();
        workItem.Effort.Should().Be(13);
        workItem.Size.Should().Be(2);
    }

    #endregion Estimates

    #region Update refusals

    [Fact]
    public void Update_WhenTheDoneTimestampPrecedesCreation_ChangesNothing()
    {
        // Arrange
        var workItem = _workItemFaker.Generate();
        var (title, storyPoints, activated, done) = (workItem.Title, workItem.StoryPoints, workItem.ActivatedTimestamp, workItem.DoneTimestamp);
        var beforeCreation = workItem.Created - Duration.FromDays(1);

        // Act
        var act = () => workItem.Update("Renamed", workItem.Type, workItem.CurrentStatus(), null, null,
            _dateTimeProvider.Now, null, null, null, 0, storyPoints: 99, null, null, null,
            activatedTimestamp: workItem.Created, doneTimestamp: beforeCreation, null);

        // Assert
        act.Should().Throw<InvalidOperationException>().WithMessage("The completed timestamp cannot be before the created timestamp.");
        (workItem.Title, workItem.StoryPoints, workItem.ActivatedTimestamp, workItem.DoneTimestamp).Should().Be((title, storyPoints, activated, done));
    }

    [Fact]
    public void Update_WithAParentThatCannotParentIt_ChangesNothing()
    {
        // Arrange
        var storyWorkType = _workTypeFaker.AsStory().Generate();
        var workItem = _workItemFaker.WithType(storyWorkType).Generate();
        var before = (workItem.Title, workItem.StoryPoints, workItem.ActivatedTimestamp, workItem.DoneTimestamp, workItem.ParentId);
        var storyParent = new TestParentInfo(Guid.NewGuid(), 123456, storyWorkType.Level!.Tier, storyWorkType.Level.Order);

        // Act
        var act = () => workItem.Update("Renamed", workItem.Type, workItem.CurrentStatus(), storyParent, null,
            _dateTimeProvider.Now, null, null, null, 0, storyPoints: 99, null, null, null, null, null, null);

        // Assert
        act.Should().Throw<InvalidOperationException>().WithMessage("Only portfolio tier work items can be parents.");
        (workItem.Title, workItem.StoryPoints, workItem.ActivatedTimestamp, workItem.DoneTimestamp, workItem.ParentId).Should().Be(before);
    }

    [Fact]
    public void Update_WithAParentAtItsOwnLevel_ChangesNothing()
    {
        // Arrange
        var featureWorkType = _workTypeFaker.AsFeature().Generate();
        var workItem = _workItemFaker.WithType(featureWorkType).Generate();
        var before = (workItem.Title, workItem.StoryPoints, workItem.ParentId);
        var featureParent = new TestParentInfo(Guid.NewGuid(), 123456, featureWorkType.Level!.Tier, featureWorkType.Level.Order);

        // Act
        var act = () => workItem.Update("Renamed", workItem.Type, workItem.CurrentStatus(), featureParent, null,
            _dateTimeProvider.Now, null, null, null, 0, storyPoints: 99, null, null, null, null, null, null);

        // Assert
        act.Should().Throw<InvalidOperationException>().WithMessage("The parent must be a higher level than the work item.");
        (workItem.Title, workItem.StoryPoints, workItem.ParentId).Should().Be(before);
    }

    #endregion Update refusals

    #region Status

    [Fact]
    public void CreateExternal_TakesTheStatusTheSourceReports()
    {
        // Arrange
        var workspace = new WorkspaceFaker().AsExternal().Generate();
        var workType = _workTypeFaker.AsStory().Generate();
        var status = WorkItemStatuses.Create("Active", StatusCategory.Active);
        var now = _dateTimeProvider.Now;

        // Act
        var workItem = WorkItem.CreateExternal(workspace, 1, "Title", workType, status, null, null,
            now, null, now, null, null, null, 0, null, null, null, null, null, null, null);

        // Assert
        workItem.StatusId.Should().Be(status.StatusId);
        workItem.StatusWorkflowId.Should().Be(status.WorkflowId);
        workItem.StatusName.Should().Be("Active");
        workItem.StatusCategory.Should().Be(StatusCategory.Active);
        workItem.StatusOwnerType.Should().Be(WorkWorkflowOwners.WorkItem.Key);
    }

    [Fact]
    public void Update_WithAStatusOfAnotherWorkflow_TakesItAndItsWorkflow()
    {
        // Arrange — the item's type changed at the source, and its new type follows another workflow
        var workItem = _workItemFaker.WithDoneState().Generate();
        var status = WorkItemStatuses.Create("Investigating", StatusCategory.Active);

        // Act
        workItem.Update(workItem.Title, workItem.Type, status, null, null, _dateTimeProvider.Now, null, null, null, 0,
            null, null, null, null, workItem.ActivatedTimestamp, workItem.DoneTimestamp, null);

        // Assert
        workItem.StatusId.Should().Be(status.StatusId);
        workItem.StatusWorkflowId.Should().Be(status.WorkflowId);
        workItem.StatusName.Should().Be("Investigating");
        workItem.StatusCategory.Should().Be(StatusCategory.Active);
        workItem.DoneTimestamp.Should().BeNull("an item that is not finished has no done date");
    }

    [Fact]
    public void ChangeExternalWorkspace_TakesTheStatusTheTypeFollowsInTheNewWorkspace()
    {
        // Arrange
        var workItem = _workItemFaker.WithExternalId(42).Generate();
        var workspace = new WorkspaceFaker().AsExternal().Generate();
        var status = WorkItemStatuses.Create("Ready", StatusCategory.Proposed);

        // Act
        var result = workItem.ChangeExternalWorkspace(workspace, workItem.Type, status);

        // Assert
        result.IsSuccess.Should().BeTrue();
        workItem.WorkspaceId.Should().Be(workspace.Id);
        workItem.StatusId.Should().Be(status.StatusId);
        workItem.StatusWorkflowId.Should().Be(status.WorkflowId);
        workItem.StatusName.Should().Be("Ready");
        workItem.StatusCategory.Should().Be(StatusCategory.Proposed);
    }

    [Theory]
    [InlineData(StatusCategory.Proposed, false)]
    [InlineData(StatusCategory.Active, false)]
    [InlineData(StatusCategory.Done, true)]
    [InlineData(StatusCategory.Removed, true)]
    public void CountsAsFinished_OnlyDoneAndRemoved(StatusCategory category, bool expected)
    {
        // Act
        var finished = WorkItem.CountsAsFinished(category);

        // Assert
        finished.Should().Be(expected);
    }

    #endregion Status

    #region AddSuccessorLink

    [Fact]
    public void AddSuccessorLink_RecordsTheLinkWithBothEndsPlans()
    {
        // Arrange
        var workItem = _workItemFaker.Generate();
        var lastDay = new LocalDate(2024, 4, 12);
        var source = new DependencyWorkItemInfo { WorkItemId = workItem.Id, StatusCategory = StatusCategory.Proposed, PlannedOn = lastDay };
        var target = new DependencyWorkItemInfo { WorkItemId = Guid.NewGuid(), StatusCategory = StatusCategory.Proposed, PlannedOn = lastDay.PlusDays(14) };

        // Act
        var result = workItem.AddSuccessorLink(source, target, _dateTimeProvider.Now, null, null);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var link = workItem.OutboundDependencies.Should().ContainSingle().Subject;
        link.TargetId.Should().Be(target.WorkItemId);
        link.SourcePlannedOn.Should().Be(lastDay);
        link.TargetPlannedOn.Should().Be(lastDay.PlusDays(14));
        link.Health.Should().Be(DependencyPlanningHealth.Healthy);
    }

    [Fact]
    public void AddSuccessorLink_WithAnotherWorkItemsSourceInfo_Fails()
    {
        // Arrange
        var workItem = _workItemFaker.Generate();
        var source = DependencyWorkItemInfo.Create(Guid.NewGuid(), StatusCategory.Proposed);
        var target = DependencyWorkItemInfo.Create(Guid.NewGuid(), StatusCategory.Proposed);

        // Act
        var result = workItem.AddSuccessorLink(source, target, _dateTimeProvider.Now, null, null);

        // Assert
        result.IsFailure.Should().BeTrue();
        workItem.OutboundDependencies.Should().BeEmpty();
    }

    [Fact]
    public void AddSuccessorLink_ToItself_Fails()
    {
        // Arrange
        var workItem = _workItemFaker.Generate();
        var info = DependencyWorkItemInfo.Create(workItem.Id, StatusCategory.Proposed);

        // Act
        var result = workItem.AddSuccessorLink(info, info, _dateTimeProvider.Now, null, null);

        // Assert
        result.IsFailure.Should().BeTrue();
        workItem.OutboundDependencies.Should().BeEmpty();
    }

    #endregion AddSuccessorLink

    public sealed record TestParentInfo(Guid Id, int? ExternalId, WorkTypeTier Tier, int LevelOrder, Guid? ProjectId = null) : IWorkItemParentInfo;
}