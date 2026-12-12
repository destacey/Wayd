using AwesomeAssertions;
using Wayd.AppIntegration.Domain.Interfaces;
using Wayd.AppIntegration.Domain.Models;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.AppIntegration;
using Wayd.Common.Domain.Models;
using Wayd.Tests.Shared;

namespace Wayd.AppIntegration.Domain.Tests.Sut.Models;

public class AzureDevOpsBoardsConnectionTests
{
    private static readonly EventActor Actor = EventActor.User(Guid.NewGuid().ToString());

    private readonly TestingDateTimeProvider _dateTimeProvider;

    public AzureDevOpsBoardsConnectionTests()
    {
        _dateTimeProvider = new(new DateTime(2026, 02, 10, 12, 0, 0));
    }

    [Fact]
    public void Create_ShouldImplement_ISyncableConnection()
    {
        // Arrange & Act
        var config = new AzureDevOpsBoardsConnectionConfiguration("TestOrg", "TestPAT");
        var connection = AzureDevOpsBoardsConnection.Create(
            "Test Connection",
            "Test Description",
            "test-system-id",
            config,
            true,
            null,
            Actor, _dateTimeProvider.Now);

        // Assert
        connection.Should().BeAssignableTo<ISyncableConnection>();
    }

    [Fact]
    public void Create_ShouldInitialize_SyncProperties()
    {
        // Arrange
        var config = new AzureDevOpsBoardsConnectionConfiguration("TestOrg", "TestPAT");

        // Act
        var connection = AzureDevOpsBoardsConnection.Create(
            "Test Connection",
            "Test Description",
            "test-system-id",
            config,
            true,
            null,
            Actor, _dateTimeProvider.Now);

        // Assert
        var syncable = connection as ISyncableConnection;
        syncable.Should().NotBeNull();
        syncable!.SystemId.Should().Be("test-system-id");
        // CanSync is false because the connection has no active integration objects yet.
        syncable.CanSync.Should().BeFalse();
    }

    [Fact]
    public void CanSync_ShouldBeFalse_WhenOnlyAProcessIsSetUp()
    {
        // Arrange — a process with no syncing project gives a sync nothing to read
        var workProcess = AzureDevOpsBoardsWorkProcess.Create(Guid.CreateVersion7(), "Agile", null);
        workProcess.AddIntegrationState(IntegrationState<Guid>.Create(Guid.CreateVersion7(), true));

        var config = new AzureDevOpsBoardsConnectionConfiguration("TestOrg", "TestPAT", processes: [workProcess]);

        // Act
        var connection = AzureDevOpsBoardsConnection.Create(
            "Test Connection", null, "test-system-id", config, true, null, Actor, _dateTimeProvider.Now);

        // Assert
        ((ISyncableConnection)connection).CanSync.Should().BeFalse();
    }

    [Fact]
    public void CanSync_ShouldBeFalse_WhenDeactivated()
    {
        // Arrange
        var workspace = AzureDevOpsBoardsWorkspace.Create(Guid.CreateVersion7(), "Project", null, Guid.CreateVersion7());
        workspace.AddIntegrationState(IntegrationState<Guid>.Create(Guid.CreateVersion7(), true));

        var config = new AzureDevOpsBoardsConnectionConfiguration("TestOrg", "TestPAT", workspaces: [workspace]);
        var connection = AzureDevOpsBoardsConnection.Create(
            "Test Connection", null, "test-system-id", config, true, null, Actor, _dateTimeProvider.Now);

        // Sanity: with a syncing project + active connection, CanSync should be true.
        ((ISyncableConnection)connection).CanSync.Should().BeTrue();

        // Act
        connection.Deactivate(ConnectionActivatableArgs.Create(Actor, _dateTimeProvider.Now));

        // Assert
        ((ISyncableConnection)connection).CanSync.Should().BeFalse();
    }

    [Fact]
    public void CanSync_ShouldBeFalse_WhenConfigurationInvalid()
    {
        // Arrange
        var workspace = AzureDevOpsBoardsWorkspace.Create(Guid.CreateVersion7(), "Project", null, Guid.CreateVersion7());
        workspace.AddIntegrationState(IntegrationState<Guid>.Create(Guid.CreateVersion7(), true));

        var config = new AzureDevOpsBoardsConnectionConfiguration("TestOrg", "TestPAT", workspaces: [workspace]);
        var connection = AzureDevOpsBoardsConnection.Create(
            "Test Connection", null, "test-system-id", config, configurationIsValid: false, null, Actor, _dateTimeProvider.Now);

        // Assert
        ((ISyncableConnection)connection).CanSync.Should().BeFalse();
    }

    [Fact]
    public void UpdateWorkProcessIntegrationState_WhenInternalIdDiffers_RebindsToNewState()
    {
        // The underlying Wayd.Work.WorkProcess was deleted and recreated with a new InternalId.
        // The connection should rebind to the live registration rather than keep the stale id.
        var externalId = Guid.CreateVersion7();
        var staleInternalId = Guid.CreateVersion7();
        var workProcess = AzureDevOpsBoardsWorkProcess.Create(externalId, "Agile", null);
        workProcess.AddIntegrationState(IntegrationState<Guid>.Create(staleInternalId, true));

        var config = new AzureDevOpsBoardsConnectionConfiguration("TestOrg", "TestPAT", processes: [workProcess]);
        var connection = AzureDevOpsBoardsConnection.Create(
            "Test Connection", null, "test-system-id", config, true, null, Actor, _dateTimeProvider.Now);

        var liveInternalId = Guid.CreateVersion7();
        var registration = new IntegrationRegistration<Guid, Guid>(
            externalId,
            IntegrationState<Guid>.Create(liveInternalId, true));

        var result = connection.UpdateWorkProcessIntegrationState(registration, _dateTimeProvider.Now);

        result.IsSuccess.Should().BeTrue();
        connection.Configuration.WorkProcesses.Single().IntegrationState!.InternalId.Should().Be(liveInternalId);
    }

    [Fact]
    public void SetWorkspaceSync_WhenSetUp_TurnsSyncOffAndOn()
    {
        // Arrange
        var externalId = Guid.CreateVersion7();
        var workspace = AzureDevOpsBoardsWorkspace.Create(externalId, "Project", null, Guid.CreateVersion7());
        workspace.AddIntegrationState(IntegrationState<Guid>.Create(Guid.CreateVersion7(), true));

        var config = new AzureDevOpsBoardsConnectionConfiguration("TestOrg", "TestPAT", workspaces: [workspace]);
        var connection = AzureDevOpsBoardsConnection.Create(
            "Test Connection", null, "test-system-id", config, true, null, Actor, _dateTimeProvider.Now);

        // Act
        var offResult = connection.SetWorkspaceSync(externalId, false);
        var isActiveAfterOff = workspace.IntegrationIsActive;
        var onResult = connection.SetWorkspaceSync(externalId, true);

        // Assert
        offResult.IsSuccess.Should().BeTrue();
        isActiveAfterOff.Should().BeFalse();
        onResult.IsSuccess.Should().BeTrue();
        workspace.IntegrationIsActive.Should().BeTrue();
    }

    [Fact]
    public void SetWorkspaceSync_WhenNotSetUp_ShouldFail()
    {
        // Arrange
        var externalId = Guid.CreateVersion7();
        var workspace = AzureDevOpsBoardsWorkspace.Create(externalId, "Project", null, Guid.CreateVersion7());

        var config = new AzureDevOpsBoardsConnectionConfiguration("TestOrg", "TestPAT", workspaces: [workspace]);
        var connection = AzureDevOpsBoardsConnection.Create(
            "Test Connection", null, "test-system-id", config, true, null, Actor, _dateTimeProvider.Now);

        // Act
        var result = connection.SetWorkspaceSync(externalId, true);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("has not been set up");
        workspace.HasIntegration.Should().BeFalse();
    }

    [Fact]
    public void SetWorkspaceSync_WhenWorkspaceNotFound_ShouldFail()
    {
        // Arrange
        var config = new AzureDevOpsBoardsConnectionConfiguration("TestOrg", "TestPAT");
        var connection = AzureDevOpsBoardsConnection.Create(
            "Test Connection", null, "test-system-id", config, true, null, Actor, _dateTimeProvider.Now);

        // Act
        var result = connection.SetWorkspaceSync(Guid.CreateVersion7(), true);

        // Assert
        result.IsFailure.Should().BeTrue();
    }

    [Fact]
    public void ClearWorkProcessIntegrationState_WhenIntegrationExists_ShouldRemoveIt()
    {
        // Arrange
        var externalId = Guid.CreateVersion7();
        var internalId = Guid.CreateVersion7();
        var workProcess = AzureDevOpsBoardsWorkProcess.Create(externalId, "Agile", null);
        workProcess.AddIntegrationState(IntegrationState<Guid>.Create(internalId, true));

        var config = new AzureDevOpsBoardsConnectionConfiguration("TestOrg", "TestPAT", processes: [workProcess]);
        var connection = AzureDevOpsBoardsConnection.Create(
            "Test Connection",
            null,
            "test-system-id",
            config,
            true,
            null,
            Actor, _dateTimeProvider.Now);

        // Act
        var result = connection.ClearWorkProcessIntegrationState(externalId, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var process = connection.Configuration.WorkProcesses.Single();
        process.IntegrationState.Should().BeNull();
        process.HasIntegration.Should().BeFalse();
    }

    [Fact]
    public void ClearWorkProcessIntegrationState_WhenNoIntegration_ShouldNoOp()
    {
        // Arrange
        var externalId = Guid.CreateVersion7();
        var workProcess = AzureDevOpsBoardsWorkProcess.Create(externalId, "Agile", null);

        var config = new AzureDevOpsBoardsConnectionConfiguration("TestOrg", "TestPAT", processes: [workProcess]);
        var connection = AzureDevOpsBoardsConnection.Create(
            "Test Connection",
            null,
            "test-system-id",
            config,
            true,
            null,
            Actor, _dateTimeProvider.Now);

        // Act
        var result = connection.ClearWorkProcessIntegrationState(externalId, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        connection.Configuration.WorkProcesses.Single().IntegrationState.Should().BeNull();
    }

    [Fact]
    public void ClearWorkProcessIntegrationState_WhenWorkProcessNotFound_ShouldFail()
    {
        // Arrange
        var config = new AzureDevOpsBoardsConnectionConfiguration("TestOrg", "TestPAT");
        var connection = AzureDevOpsBoardsConnection.Create(
            "Test Connection",
            null,
            "test-system-id",
            config,
            true,
            null,
            Actor, _dateTimeProvider.Now);

        // Act
        var result = connection.ClearWorkProcessIntegrationState(Guid.CreateVersion7(), _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("Unable to find work process");
    }

    [Fact]
    public void Update_RefusesToKeepTheToken_WhenTheOrganizationChanges()
    {
        // Arrange
        var connection = AzureDevOpsBoardsConnection.Create("Boards", null, "system-id",
            new AzureDevOpsBoardsConnectionConfiguration("TestOrg", "TestPAT"), true, null, Actor, _dateTimeProvider.Now);

        var eventsBefore = connection.DomainEvents.Count;

        // Act
        var result = connection.Update("Renamed", null, "OtherOrg", null, "system-id", true, Actor, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(Connection.CredentialsRequiredMessage("personal access token"));
        connection.Name.Should().Be("Boards");
        connection.Configuration.Organization.Should().Be("TestOrg");
        connection.DomainEvents.Should().HaveCount(eventsBefore);
    }

    [Fact]
    public void Update_KeepsTheToken_WhenTheOrganizationIsUnchanged()
    {
        // Arrange
        var connection = AzureDevOpsBoardsConnection.Create("Boards", null, "system-id",
            new AzureDevOpsBoardsConnectionConfiguration("TestOrg", "TestPAT"), true, null, Actor, _dateTimeProvider.Now);

        // Act
        var result = connection.Update("Renamed", null, "TestOrg", null, "system-id", true, Actor, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        connection.Name.Should().Be("Renamed");
        connection.Configuration.PersonalAccessToken.Should().Be("TestPAT");
    }

    [Fact]
    public void Update_AcceptsANewOrganizationName_WhenItReportsTheSameSystemId()
    {
        // Arrange
        var connection = AzureDevOpsBoardsConnection.Create("Boards", null, "system-id",
            new AzureDevOpsBoardsConnectionConfiguration("TestOrg", "TestPAT"), true, null, Actor, _dateTimeProvider.Now);

        // Act
        var result = connection.Update("Boards", null, "RenamedOrg", "NewPAT", "SYSTEM-ID", true, Actor, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        connection.Configuration.Organization.Should().Be("RenamedOrg");
        connection.SystemId.Should().Be("system-id");
    }

    [Theory]
    [InlineData("other-system-id")]
    [InlineData(null)]
    public void Update_RefusesANewOrganization_WhenItIsNotConfirmedAsTheSameSystem(string? organizationSystemId)
    {
        // Arrange
        var connection = AzureDevOpsBoardsConnection.Create("Boards", null, "system-id",
            new AzureDevOpsBoardsConnectionConfiguration("TestOrg", "TestPAT"), true, null, Actor, _dateTimeProvider.Now);
        var eventsBefore = connection.DomainEvents.Count;

        // Act
        var result = connection.Update("Renamed", null, "OtherOrg", "NewPAT", organizationSystemId, true, Actor, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain(organizationSystemId is null ? "Unable to reach the organization 'OtherOrg'" : "cannot be pointed at another one");
        connection.Name.Should().Be("Boards");
        connection.Configuration.Organization.Should().Be("TestOrg");
        connection.DomainEvents.Should().HaveCount(eventsBefore);
    }

    [Fact]
    public void Update_AcceptsAnOrganizationChange_BeforeTheSystemIdIsKnown()
    {
        // Arrange
        var connection = AzureDevOpsBoardsConnection.Create("Boards", null, null,
            new AzureDevOpsBoardsConnectionConfiguration("TestOrg", "TestPAT"), false, null, Actor, _dateTimeProvider.Now);

        // Act
        var result = connection.Update("Boards", null, "OtherOrg", "NewPAT", null, false, Actor, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        connection.Configuration.Organization.Should().Be("OtherOrg");
    }

    [Fact]
    public void CheckCredentialsFor_AllowsANewOrganization_WhenANewTokenIsSupplied()
    {
        // Arrange
        var connection = AzureDevOpsBoardsConnection.Create("Boards", null, "system-id",
            new AzureDevOpsBoardsConnectionConfiguration("TestOrg", "TestPAT"), true, null, Actor, _dateTimeProvider.Now);

        // Act
        var result = connection.CheckCredentialsFor("OtherOrg", "NewPAT");

        // Assert
        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void TakeOverWorkspace_TakesTheWorkspaceFromEveryHolder()
    {
        // Arrange
        var projectId = Guid.CreateVersion7();
        var workspaceId = Guid.CreateVersion7();
        var taker = CreateConnection("New", "system-id", Project(projectId));
        var liveHolder = CreateConnection("Old", "system-id", Project(projectId, workspaceId));
        var deletedHolder = CreateConnection("Older", "system-id", Project(projectId, workspaceId));
        var eventsBefore = taker.DomainEvents.Count;

        // Act
        var result = taker.TakeOverWorkspace(projectId, workspaceId, "DATA", [liveHolder, deletedHolder], Actor, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();

        var takenState = taker.Configuration.Workspaces.Single().IntegrationState;
        takenState.Should().NotBeNull();
        takenState!.InternalId.Should().Be(workspaceId);
        takenState.IsActive.Should().BeTrue();

        liveHolder.Configuration.Workspaces.Single().HasIntegration.Should().BeFalse();
        deletedHolder.Configuration.Workspaces.Single().HasIntegration.Should().BeFalse();

        taker.DomainEvents.Should().HaveCount(eventsBefore + 1);
        var takenOver = taker.DomainEvents.Last().Should().BeOfType<ConnectionWorkspaceTakenOverEvent>().Subject;
        takenOver.Id.Should().Be(taker.Id);
        takenOver.WorkspaceId.Should().Be(workspaceId);
        takenOver.WorkspaceKey.Should().Be("DATA");
        takenOver.WorkspaceExternalId.Should().Be(projectId);
        takenOver.FromConnectionIds.Should().BeEquivalentTo([liveHolder.Id, deletedHolder.Id]);
        takenOver.RelatedAggregates.Should().BeEquivalentTo([
            new AggregateReference("Connection", liveHolder.Id),
            new AggregateReference("Connection", deletedHolder.Id)]);
    }

    [Fact]
    public void TakeOverWorkspace_WhenThePreviousHolderPausedIt_KeepsItPaused()
    {
        // Arrange
        var projectId = Guid.CreateVersion7();
        var workspaceId = Guid.CreateVersion7();
        var taker = CreateConnection("New", "system-id", Project(projectId));
        var pausedHolder = CreateConnection("Old", "system-id", Project(projectId, workspaceId, isActive: false));

        // Act
        var result = taker.TakeOverWorkspace(projectId, workspaceId, "DATA", [pausedHolder], Actor, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var takenState = taker.Configuration.Workspaces.Single().IntegrationState;
        takenState!.InternalId.Should().Be(workspaceId);
        takenState.IsActive.Should().BeFalse();
    }

    [Fact]
    public void TakeOverWorkspace_WhenNoConnectionHoldsIt_SetsItUp()
    {
        // Arrange
        var projectId = Guid.CreateVersion7();
        var workspaceId = Guid.CreateVersion7();
        var taker = CreateConnection("New", "system-id", Project(projectId));

        // Act
        var result = taker.TakeOverWorkspace(projectId, workspaceId, "DATA", [], Actor, _dateTimeProvider.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var takenState = taker.Configuration.Workspaces.Single().IntegrationState;
        takenState!.InternalId.Should().Be(workspaceId);
        takenState.IsActive.Should().BeTrue();
        taker.DomainEvents.OfType<ConnectionWorkspaceTakenOverEvent>().Single().FromConnectionIds.Should().BeEmpty();
    }

    [Fact]
    public void TakeOverWorkspace_WhenAlreadySetUpHere_ShouldFail()
    {
        // Arrange
        var projectId = Guid.CreateVersion7();
        var workspaceId = Guid.CreateVersion7();
        var taker = CreateConnection("New", "system-id", Project(projectId, workspaceId));
        var eventsBefore = taker.DomainEvents.Count;

        // Act
        var result = taker.TakeOverWorkspace(projectId, workspaceId, "DATA", [], Actor, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("already set up");
        taker.DomainEvents.Should().HaveCount(eventsBefore);
    }

    [Fact]
    public void TakeOverWorkspace_WhenProjectNotListed_ShouldFail()
    {
        // Arrange
        var taker = CreateConnection("New", "system-id");

        // Act
        var result = taker.TakeOverWorkspace(Guid.CreateVersion7(), Guid.CreateVersion7(), "DATA", [], Actor, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
    }

    [Fact]
    public void TakeOverWorkspace_WhenAHolderReachesAnotherOrganization_ChangesNothing()
    {
        // Arrange
        var projectId = Guid.CreateVersion7();
        var workspaceId = Guid.CreateVersion7();
        var taker = CreateConnection("New", "system-id", Project(projectId));
        var sameOrganization = CreateConnection("Old", "system-id", Project(projectId, workspaceId));
        var otherOrganization = CreateConnection("Other", "other-system-id", Project(projectId, workspaceId));

        // Act
        var result = taker.TakeOverWorkspace(projectId, workspaceId, "DATA", [sameOrganization, otherOrganization], Actor, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("another organization");
        taker.Configuration.Workspaces.Single().HasIntegration.Should().BeFalse();
        sameOrganization.Configuration.Workspaces.Single().HasIntegration.Should().BeTrue();
        otherOrganization.Configuration.Workspaces.Single().HasIntegration.Should().BeTrue();
    }

    [Fact]
    public void TakeOverWorkspace_WhenAHolderDoesNotHoldIt_ShouldFail()
    {
        // Arrange
        var projectId = Guid.CreateVersion7();
        var taker = CreateConnection("New", "system-id", Project(projectId));
        var unrelated = CreateConnection("Old", "system-id", Project(projectId, Guid.CreateVersion7()));

        // Act
        var result = taker.TakeOverWorkspace(projectId, Guid.CreateVersion7(), "DATA", [unrelated], Actor, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("does not hold");
        taker.Configuration.Workspaces.Single().HasIntegration.Should().BeFalse();
    }

    [Fact]
    public void TakeOverWorkspace_FromItself_ShouldFail()
    {
        // Arrange
        var projectId = Guid.CreateVersion7();
        var taker = CreateConnection("New", "system-id", Project(projectId));

        // Act
        var result = taker.TakeOverWorkspace(projectId, Guid.CreateVersion7(), "DATA", [taker], Actor, _dateTimeProvider.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
    }

    private AzureDevOpsBoardsConnection CreateConnection(string name, string systemId, params AzureDevOpsBoardsWorkspace[] workspaces) =>
        AzureDevOpsBoardsConnection.Create(name, null, systemId,
            new AzureDevOpsBoardsConnectionConfiguration("TestOrg", "TestPAT", workspaces: [.. workspaces]), true, null, Actor, _dateTimeProvider.Now);

    private static AzureDevOpsBoardsWorkspace Project(Guid projectId, Guid? workspaceId = null, bool isActive = true)
    {
        var workspace = AzureDevOpsBoardsWorkspace.Create(projectId, "Project", null, Guid.CreateVersion7());
        if (workspaceId is not null)
            workspace.AddIntegrationState(IntegrationState<Guid>.Create(workspaceId.Value, isActive));
        return workspace;
    }
}
