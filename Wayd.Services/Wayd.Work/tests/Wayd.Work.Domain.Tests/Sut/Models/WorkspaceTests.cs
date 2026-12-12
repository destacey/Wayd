using AwesomeAssertions;
using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.Enums.AppIntegrations;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.WorkManagement.Workspaces;
using Wayd.Common.Domain.Models;
using Wayd.Common.Models;
using Wayd.Tests.Shared;
using Wayd.Work.Domain.Models;
using Wayd.Work.Domain.Tests.Data;

namespace Wayd.Work.Domain.Tests.Sut.Models;

public class WorkspaceTests
{
    private readonly TestingDateTimeProvider _dateTimeProvider;

    public WorkspaceTests()
    {
        _dateTimeProvider = new(new DateTime(2026, 04, 12, 12, 0, 0));
    }

    #region ChangeWorkProcess

    [Fact]
    public void ChangeWorkProcess_WhenManagedWorkspace_Succeeds()
    {
        // Arrange
        var oldProcessId = Guid.CreateVersion7();
        var newProcessId = Guid.CreateVersion7();
        var workspace = new WorkspaceFaker()
            .AsExternal()
            .WithWorkProcessId(oldProcessId)
            .Generate();

        // Act
        var result = workspace.ChangeWorkProcess(newProcessId, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        workspace.WorkProcessId.Should().Be(newProcessId);
    }

    [Fact]
    public void ChangeWorkProcess_WhenSameProcess_ReturnsSuccessWithNoChange()
    {
        // Arrange
        var processId = Guid.CreateVersion7();
        var workspace = new WorkspaceFaker()
            .AsExternal()
            .WithWorkProcessId(processId)
            .Generate();

        // Act
        var result = workspace.ChangeWorkProcess(processId, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        workspace.WorkProcessId.Should().Be(processId);
    }

    [Fact]
    public void ChangeWorkProcess_WhenOwnedWorkspace_ReturnsFailure()
    {
        // Arrange - default WorkspaceFaker creates an owned workspace
        var workspace = new WorkspaceFaker().Generate();

        // Act
        var result = workspace.ChangeWorkProcess(Guid.CreateVersion7(), _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("non-managed");
    }

    #endregion

    #region WorkItemHistoryReadToEnd

    [Fact]
    public void WorkItemHistoryReadToEnd_WhenNotYetRead_RecordsTheInstant()
    {
        // Arrange
        var workspace = new WorkspaceFaker().AsExternal().Generate();

        // Act
        workspace.WorkItemHistoryReadToEnd(_dateTimeProvider.Now);

        // Assert
        workspace.WorkItemHistoryBackfilledOn.Should().Be(_dateTimeProvider.Now);
    }

    [Fact]
    public void WorkItemHistoryReadToEnd_WhenAlreadyRead_KeepsTheFirstInstant()
    {
        // Arrange
        var workspace = new WorkspaceFaker().AsExternal().Generate();
        var first = _dateTimeProvider.Now;
        workspace.WorkItemHistoryReadToEnd(first);

        // Act
        workspace.WorkItemHistoryReadToEnd(first.Plus(NodaTime.Duration.FromDays(1)));

        // Assert
        workspace.WorkItemHistoryBackfilledOn.Should().Be(first);
    }

    #endregion

    #region WorkItemsSynced

    [Fact]
    public void WorkItemsSynced_WhenNoneRecorded_RecordsThePoint()
    {
        // Arrange
        var workspace = new WorkspaceFaker().AsExternal().Generate();
        var through = _dateTimeProvider.Now;

        // Act
        var moved = workspace.WorkItemsSynced(through);

        // Assert
        moved.Should().BeTrue();
        workspace.WorkItemsSyncedThrough.Should().Be(through);
        workspace.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void WorkItemsSynced_WhenLater_MovesThePoint()
    {
        // Arrange
        var earlier = _dateTimeProvider.Now;
        var workspace = new WorkspaceFaker().AsExternal().WithWorkItemsSyncedThrough(earlier).Generate();
        var later = earlier.Plus(NodaTime.Duration.FromMinutes(5));

        // Act
        var moved = workspace.WorkItemsSynced(later);

        // Assert
        moved.Should().BeTrue();
        workspace.WorkItemsSyncedThrough.Should().Be(later);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void WorkItemsSynced_WhenNotLater_KeepsThePoint(int minutesFromRecorded)
    {
        // Arrange
        var recorded = _dateTimeProvider.Now;
        var workspace = new WorkspaceFaker().AsExternal().WithWorkItemsSyncedThrough(recorded).Generate();

        // Act
        var moved = workspace.WorkItemsSynced(recorded.Plus(NodaTime.Duration.FromMinutes(minutesFromRecorded)));

        // Assert
        moved.Should().BeFalse();
        workspace.WorkItemsSyncedThrough.Should().Be(recorded);
    }

    #endregion

    #region Release and Adopt

    private static readonly ExternalReference ProjectReference = new(Connector.AzureDevOps, "org-1", "6f1c2a4e-0b7d-4e38-9a51-2d8c3f7e6b90");

    private static Workspace CreateManagedWorkspace() =>
        new WorkspaceFaker()
            .WithKey(new WorkspaceKey("ATLAS"))
            .WithOwnershipInfo(OwnershipInfo.CreateExternalOwned(ProjectReference.Connector, ProjectReference.SystemId, ProjectReference.ExternalId))
            .Generate();

    [Fact]
    public void Release_WhenManaged_HandsItToWayd_KeepsTheReference_AndRaisesReleased()
    {
        // Arrange
        var workspace = CreateManagedWorkspace();

        // Act
        var result = workspace.Release(EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        workspace.OwnershipInfo.Ownership.Should().Be(Ownership.Owned);
        workspace.OwnershipInfo.GetExternalReference().Should().Be(ProjectReference);

        var released = workspace.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<WorkspaceReleasedEvent>().Subject;
        released.Id.Should().Be(workspace.Id);
        released.Key.Should().Be("ATLAS");
        released.Connector.Should().Be(ProjectReference.Connector);
        released.SystemId.Should().Be(ProjectReference.SystemId);
        released.ExternalId.Should().Be(ProjectReference.ExternalId);
    }

    [Fact]
    public void Release_WhenOwned_ReturnsFailure()
    {
        // Arrange
        var workspace = new WorkspaceFaker().Generate();

        // Act
        var result = workspace.Release(EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        workspace.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Adopt_AfterRelease_ReturnsItToManaged_WithTheSameIdAndKey_AndRaisesAdoptedWithBothEnds()
    {
        // Arrange
        var workspace = CreateManagedWorkspace();
        var id = workspace.Id;
        workspace.Release(EventActor.System, _dateTimeProvider.Now);
        workspace.ClearDomainEvents();

        // Act
        var result = workspace.Adopt(ProjectReference, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        workspace.Id.Should().Be(id);
        workspace.Key.Value.Should().Be("ATLAS");
        workspace.OwnershipInfo.Ownership.Should().Be(Ownership.Managed);
        workspace.OwnershipInfo.GetExternalReference().Should().Be(ProjectReference);

        var adopted = workspace.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<WorkspaceAdoptedEvent>().Subject;
        adopted.PreviousConnector.Should().Be(ProjectReference.Connector);
        adopted.PreviousSystemId.Should().Be(ProjectReference.SystemId);
        adopted.PreviousExternalId.Should().Be(ProjectReference.ExternalId);
        adopted.Connector.Should().Be(ProjectReference.Connector);
        adopted.SystemId.Should().Be(ProjectReference.SystemId);
        adopted.ExternalId.Should().Be(ProjectReference.ExternalId);
    }

    [Fact]
    public void Adopt_AsADifferentProject_ReturnsFailure()
    {
        // Arrange
        var workspace = CreateManagedWorkspace();
        workspace.Release(EventActor.System, _dateTimeProvider.Now);
        workspace.ClearDomainEvents();

        // Act
        var result = workspace.Adopt(ProjectReference with { ExternalId = "0c5e8b1d-7a24-4f69-b3e0-9d1a6c2f8e47" }, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        workspace.OwnershipInfo.Ownership.Should().Be(Ownership.Owned);
        workspace.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Adopt_WhenManaged_ReturnsFailure()
    {
        // Arrange
        var workspace = CreateManagedWorkspace();

        // Act
        var result = workspace.Adopt(ProjectReference, EventActor.System, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        workspace.DomainEvents.Should().BeEmpty();
    }

    #endregion
}
