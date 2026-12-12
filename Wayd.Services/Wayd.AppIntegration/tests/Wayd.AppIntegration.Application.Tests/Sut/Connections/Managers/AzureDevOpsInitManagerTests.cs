using CSharpFunctionalExtensions;
using AwesomeAssertions;
using Microsoft.Extensions.Logging;
using Wayd.AppIntegration.Application.Connections.Commands;
using Wayd.AppIntegration.Application.Connections.Commands.AzureDevOps;
using Wayd.AppIntegration.Application.Connections.Dtos.AzureDevOps;
using Wayd.AppIntegration.Application.Connections.Managers;
using Wayd.AppIntegration.Application.Connections.Queries.AzureDevOps;
using Wayd.Common.Application.Dtos;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Interfaces.ExternalWork;
using Wayd.Common.Application.Models;
using Wayd.Common.Application.Requests.WorkManagement.Commands;
using Wayd.Common.Application.Requests.WorkManagement.Queries;
using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.Enums.AppIntegrations;
using Wayd.Common.Domain.Models;
using Moq;
using Wayd.AppIntegration.Application.Interfaces;
using Moq.AutoMock;

namespace Wayd.AppIntegration.Application.Tests.Sut.Connections.Managers;

public class AzureDevOpsInitManagerTests
{
    private readonly AutoMocker _mocker;
    private readonly AzureDevOpsInitManager _sut;

    public AzureDevOpsInitManagerTests()
    {
        _mocker = new AutoMocker();
        _mocker.Use<ILogger<AzureDevOpsInitManager>>(Mock.Of<ILogger<AzureDevOpsInitManager>>());
        _sut = _mocker.CreateInstance<AzureDevOpsInitManager>();
    }

    #region Helpers

    private static AzureDevOpsConnectionDetailsDto CreateConnectionDetails(
        Guid connectionId,
        string? systemId = "test-system-id",
        bool isValidConfiguration = true,
        bool isActive = true,
        List<AzureDevOpsWorkProcessDto>? workProcesses = null,
        List<AzureDevOpsWorkspaceDto>? workspaces = null)
    {
        return new AzureDevOpsConnectionDetailsDto
        {
            Id = connectionId,
            Name = "Test Connection",
            Connector = new Common.Application.Dtos.SimpleNavigationDto { Id = (int)Connector.AzureDevOps, Name = "Azure DevOps" },
            Capabilities = [Connectors.Dtos.ConnectorCapabilityDto.FromEnum(ConnectorCapability.WorkItems)],
            IsActive = isActive,
            IsValidConfiguration = isValidConfiguration,
            SystemId = systemId,
            Configuration = new AzureDevOpsConnectionConfigurationDto
            {
                Organization = "TestOrg",
                PersonalAccessToken = "test-pat",
                OrganizationUrl = "https://dev.azure.com/TestOrg",
                WorkProcesses = workProcesses ?? [],
                Workspaces = workspaces ?? []
            },
            TeamConfiguration = new AzureDevOpsTeamConfigurationDto
            {
                WorkspaceTeams = []
            }
        };
    }

    private void SetupConnectionQuery(Guid connectionId, AzureDevOpsConnectionDetailsDto? details)
    {
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.Is<GetAzureDevOpsConnectionQuery>(q => q.ConnectionId == connectionId), It.IsAny<CancellationToken>()))
            .ReturnsAsync(details);
    }

    private void SetupOrganizationRefresh()
    {
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.TestConnection(It.IsAny<AzureDevOpsConnectionContext>()))
            .ReturnsAsync(Result.Success());
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetWorkProcesses(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new List<IExternalWorkProcess>()));
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetWorkspaces(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new List<IExternalWorkspace>()));
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<GetIntegrationRegistrationsForWorkProcessesQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<IntegrationRegistration<Guid, Guid>>());
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<SyncAzureDevOpsConnectionConfigurationCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());
    }

    private void SetupWorkspaceCreation(Guid wsExternalId, Guid wsInternalId)
    {
        SetupExistingWorkspaces();
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<WorkspaceKeyExistsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetWorkspace(It.IsAny<AzureDevOpsConnectionContext>(), wsExternalId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new Mock<IExternalWorkspaceConfiguration>().Object));
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<CreateExternalWorkspaceCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(IntegrationState<Guid>.Create(wsInternalId, true)));
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<UpdateAzureDevOpsWorkspaceIntegrationStateCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<SyncExternalWorkspaceWorkflowAssignmentCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());
    }

    private void SetupExistingWorkspaces(params ExternalWorkspaceDto[] workspaces)
    {
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<GetExternalWorkspacesQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(workspaces);
    }

    private static ExternalWorkspaceDto ExistingWorkspace(Guid wsInternalId, Guid wsExternalId, Guid workProcessId, string? systemId = "test-system-id", Ownership ownership = Ownership.Managed) =>
        new(wsInternalId, "OLDWS", "Old Workspace", wsExternalId.ToString(), systemId, ownership, workProcessId, true);

    #endregion

    #region SyncOrganizationConfiguration

    [Fact]
    public async Task SyncOrganizationConfiguration_WhenConnectionNotFound_ReturnsFailure()
    {
        // Arrange
        var connectionId = Guid.CreateVersion7();
        SetupConnectionQuery(connectionId, null);

        // Act
        var result = await _sut.SyncOrganizationConfiguration(connectionId, CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain(connectionId.ToString());
    }

    [Fact]
    public async Task SyncOrganizationConfiguration_WhenInvalidConfiguration_ReturnsFailure()
    {
        // Arrange
        var connectionId = Guid.CreateVersion7();
        var details = CreateConnectionDetails(connectionId, isValidConfiguration: false);
        SetupConnectionQuery(connectionId, details);

        // Act
        var result = await _sut.SyncOrganizationConfiguration(connectionId, CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("not valid");
    }

    [Fact]
    public async Task SyncOrganizationConfiguration_WhenTestConnectionFails_ReturnsFailure()
    {
        // Arrange
        var connectionId = Guid.CreateVersion7();
        var details = CreateConnectionDetails(connectionId);
        SetupConnectionQuery(connectionId, details);

        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.TestConnection(It.IsAny<AzureDevOpsConnectionContext>()))
            .ReturnsAsync(Result.Failure("Connection refused"));

        // Act
        var result = await _sut.SyncOrganizationConfiguration(connectionId, CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("Unable to connect");
    }

    [Fact]
    public async Task SyncOrganizationConfiguration_WhenGetWorkProcessesFails_ReturnsFailure()
    {
        // Arrange
        var connectionId = Guid.CreateVersion7();
        var details = CreateConnectionDetails(connectionId);
        SetupConnectionQuery(connectionId, details);

        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.TestConnection(It.IsAny<AzureDevOpsConnectionContext>()))
            .ReturnsAsync(Result.Success());

        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetWorkProcesses(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<List<IExternalWorkProcess>>("Failed to get processes"));

        // Act
        var result = await _sut.SyncOrganizationConfiguration(connectionId, CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
    }

    [Fact]
    public async Task SyncOrganizationConfiguration_WhenGetWorkspacesFails_ReturnsFailure()
    {
        // Arrange
        var connectionId = Guid.CreateVersion7();
        var details = CreateConnectionDetails(connectionId);
        SetupConnectionQuery(connectionId, details);

        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.TestConnection(It.IsAny<AzureDevOpsConnectionContext>()))
            .ReturnsAsync(Result.Success());

        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetWorkProcesses(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new List<IExternalWorkProcess>()));

        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetWorkspaces(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<List<IExternalWorkspace>>("Failed to get workspaces"));

        // Act
        var result = await _sut.SyncOrganizationConfiguration(connectionId, CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
    }

    [Fact]
    public async Task SyncOrganizationConfiguration_WhenGetTeamsFails_ReturnsFailure()
    {
        // Arrange
        var connectionId = Guid.CreateVersion7();
        var details = CreateConnectionDetails(connectionId);
        SetupConnectionQuery(connectionId, details);

        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.TestConnection(It.IsAny<AzureDevOpsConnectionContext>()))
            .ReturnsAsync(Result.Success());

        var mockProcess = new Mock<IExternalWorkProcess>();
        mockProcess.Setup(p => p.Id).Returns(Guid.CreateVersion7());
        mockProcess.Setup(p => p.Name).Returns("Agile");
        mockProcess.Setup(p => p.WorkspaceIds).Returns([Guid.CreateVersion7()]);

        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetWorkProcesses(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new List<IExternalWorkProcess> { mockProcess.Object }));

        var wsId = mockProcess.Object.WorkspaceIds.First();
        var mockWorkspace = new Mock<IExternalWorkspace>();
        mockWorkspace.Setup(w => w.Id).Returns(wsId);
        mockWorkspace.Setup(w => w.Name).Returns("TestProject");

        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetWorkspaces(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new List<IExternalWorkspace> { mockWorkspace.Object }));

        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<GetIntegrationRegistrationsForWorkProcessesQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<IntegrationRegistration<Guid, Guid>>());

        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetTeams(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<Guid[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<List<IExternalTeam>>("Failed to get teams"));

        // Act
        var result = await _sut.SyncOrganizationConfiguration(connectionId, CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
    }

    [Fact]
    public async Task SyncOrganizationConfiguration_HappyPath_Succeeds()
    {
        // Arrange
        var connectionId = Guid.CreateVersion7();
        var details = CreateConnectionDetails(connectionId);
        SetupConnectionQuery(connectionId, details);

        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.TestConnection(It.IsAny<AzureDevOpsConnectionContext>()))
            .ReturnsAsync(Result.Success());

        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetWorkProcesses(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new List<IExternalWorkProcess>()));

        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetWorkspaces(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new List<IExternalWorkspace>()));

        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<GetIntegrationRegistrationsForWorkProcessesQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<IntegrationRegistration<Guid, Guid>>());

        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<SyncAzureDevOpsConnectionConfigurationCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        // Act
        var result = await _sut.SyncOrganizationConfiguration(connectionId, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _mocker.GetMock<IDispatcher>()
            .Verify(s => s.Send(It.IsAny<SyncAzureDevOpsConnectionConfigurationCommand>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SyncOrganizationConfiguration_WithNoWorkspaces_SkipsTeamLoading()
    {
        // Arrange
        var connectionId = Guid.CreateVersion7();
        var details = CreateConnectionDetails(connectionId);
        SetupConnectionQuery(connectionId, details);

        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.TestConnection(It.IsAny<AzureDevOpsConnectionContext>()))
            .ReturnsAsync(Result.Success());

        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetWorkProcesses(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new List<IExternalWorkProcess>()));

        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetWorkspaces(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new List<IExternalWorkspace>()));

        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<GetIntegrationRegistrationsForWorkProcessesQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<IntegrationRegistration<Guid, Guid>>());

        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<SyncAzureDevOpsConnectionConfigurationCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        // Act
        var result = await _sut.SyncOrganizationConfiguration(connectionId, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _mocker.GetMock<IAzureDevOpsService>()
            .Verify(s => s.GetTeams(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<Guid[]>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SyncOrganizationConfiguration_WhenExceptionThrown_Propagates()
    {
        // Arrange
        var connectionId = Guid.CreateVersion7();
        var details = CreateConnectionDetails(connectionId);
        SetupConnectionQuery(connectionId, details);

        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.TestConnection(It.IsAny<AzureDevOpsConnectionContext>()))
            .ThrowsAsync(new InvalidOperationException("Unexpected error"));

        // Act
        var act = () => _sut.SyncOrganizationConfiguration(connectionId, TestContext.Current.CancellationToken);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("Unexpected error");
    }

    #endregion

    #region EnsureWorkProcessIntegration

    [Fact]
    public async Task EnsureWorkProcessIntegration_WhenConnectionNotFound_ReturnsFailure()
    {
        // Arrange
        var connectionId = Guid.CreateVersion7();
        var wpExternalId = Guid.CreateVersion7();
        SetupConnectionQuery(connectionId, null);

        // Act
        var result = await _sut.EnsureWorkProcessIntegration(connectionId, wpExternalId, CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
    }

    [Fact]
    public async Task EnsureWorkProcessIntegration_WhenInvalidConnection_ReturnsFailure()
    {
        // Arrange
        var connectionId = Guid.CreateVersion7();
        var wpExternalId = Guid.CreateVersion7();
        var details = CreateConnectionDetails(connectionId, isValidConfiguration: false);
        SetupConnectionQuery(connectionId, details);

        // Act
        var result = await _sut.EnsureWorkProcessIntegration(connectionId, wpExternalId, CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
    }

    [Fact]
    public async Task EnsureWorkProcessIntegration_WhenWorkProcessNotLinked_ReturnsFailure()
    {
        // Arrange
        var connectionId = Guid.CreateVersion7();
        var wpExternalId = Guid.CreateVersion7();
        var details = CreateConnectionDetails(connectionId,
            workProcesses: [new AzureDevOpsWorkProcessDto
            {
                ExternalId = Guid.CreateVersion7(), // different from wpExternalId
                Name = "Other Process"
            }]);
        SetupConnectionQuery(connectionId, details);

        // Act
        var result = await _sut.EnsureWorkProcessIntegration(connectionId, wpExternalId, CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("not linked");
    }

    [Fact]
    public async Task EnsureWorkProcessIntegration_WhenAlreadyIntegratedOnThisConnection_ReturnsItWithoutCreating()
    {
        // Arrange - the connection already has an IntegrationState for this process
        var connectionId = Guid.CreateVersion7();
        var wpExternalId = Guid.CreateVersion7();
        var wpInternalId = Guid.CreateVersion7();
        var details = CreateConnectionDetails(connectionId,
            workProcesses: [new AzureDevOpsWorkProcessDto
            {
                ExternalId = wpExternalId,
                Name = "Agile",
                IntegrationState = new IntegrationStateDto { InternalId = wpInternalId, IsActive = true }
            }]);
        SetupConnectionQuery(connectionId, details);

        // Act
        var result = await _sut.EnsureWorkProcessIntegration(connectionId, wpExternalId, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(new WorkProcessIntegration(wpInternalId, ReadFromSource: false));
        _mocker.GetMock<IDispatcher>()
            .Verify(s => s.Send(It.IsAny<CreateExternalWorkProcessCommand>(), It.IsAny<CancellationToken>()), Times.Never);
        _mocker.GetMock<IDispatcher>()
            .Verify(s => s.Send(It.IsAny<UpdateAzureDevOpsWorkProcessIntegrationStateCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task EnsureWorkProcessIntegration_WhenDeactivatedInWayd_ReturnsFailure()
    {
        // Arrange
        var connectionId = Guid.CreateVersion7();
        var wpExternalId = Guid.CreateVersion7();
        var details = CreateConnectionDetails(connectionId,
            workProcesses: [new AzureDevOpsWorkProcessDto
            {
                ExternalId = wpExternalId,
                Name = "Agile",
                IntegrationState = new IntegrationStateDto { InternalId = Guid.CreateVersion7(), IsActive = false }
            }]);
        SetupConnectionQuery(connectionId, details);

        // Act
        var result = await _sut.EnsureWorkProcessIntegration(connectionId, wpExternalId, CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("Agile is deactivated");
        _mocker.GetMock<IDispatcher>()
            .Verify(s => s.Send(It.IsAny<CreateExternalWorkProcessCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task EnsureWorkProcessIntegration_WhenProcessExistsOnAnotherConnection_ReusesExistingWorkProcess()
    {
        // Arrange - Process exists globally (another connection initialized it)
        // but this connection does NOT have an IntegrationState for it yet
        var connectionId = Guid.CreateVersion7();
        var wpExternalId = Guid.CreateVersion7();
        var wpInternalId = Guid.CreateVersion7();

        var details = CreateConnectionDetails(connectionId,
            workProcesses: [new AzureDevOpsWorkProcessDto { ExternalId = wpExternalId, Name = "Agile" }]);
        SetupConnectionQuery(connectionId, details);

        // ExternalWorkProcessExistsQuery - returns true (another connection has it)
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<ExternalWorkProcessExistsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        // GetIntegrationRegistrationsForWorkProcessesQuery - returns the existing registration
        var existingIntegrationState = IntegrationState<Guid>.Create(wpInternalId, true);
        var existingRegistration = new IntegrationRegistration<Guid, Guid>(wpExternalId, existingIntegrationState);
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.Is<GetIntegrationRegistrationsForWorkProcessesQuery>(q => q.ExternalId == wpExternalId), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<IntegrationRegistration<Guid, Guid>> { existingRegistration });

        // UpdateAzureDevOpsWorkProcessIntegrationStateCommand - links this connection
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<UpdateAzureDevOpsWorkProcessIntegrationStateCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        // Act
        var result = await _sut.EnsureWorkProcessIntegration(connectionId, wpExternalId, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(new WorkProcessIntegration(wpInternalId, ReadFromSource: false));

        // Should NOT create a new work process
        _mocker.GetMock<IDispatcher>()
            .Verify(s => s.Send(It.IsAny<CreateExternalWorkProcessCommand>(), It.IsAny<CancellationToken>()), Times.Never);

        // Should NOT call Azure DevOps to get the process details (no need to sync types/statuses/workflows)
        _mocker.GetMock<IAzureDevOpsService>()
            .Verify(s => s.GetWorkProcess(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);

        // Should link this connection to the existing work process
        _mocker.GetMock<IDispatcher>()
            .Verify(s => s.Send(It.Is<UpdateAzureDevOpsWorkProcessIntegrationStateCommand>(c =>
                c.ConnectionId == connectionId), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task EnsureWorkProcessIntegration_WhenTheSharedProcessIsDeactivated_ReturnsFailureWithoutLinking()
    {
        // Arrange - another connection created the work process, and it has since been deactivated
        var connectionId = Guid.CreateVersion7();
        var wpExternalId = Guid.CreateVersion7();
        var details = CreateConnectionDetails(connectionId,
            workProcesses: [new AzureDevOpsWorkProcessDto { ExternalId = wpExternalId, Name = "Agile" }]);
        SetupConnectionQuery(connectionId, details);

        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<ExternalWorkProcessExistsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        var deactivated = new IntegrationRegistration<Guid, Guid>(wpExternalId, IntegrationState<Guid>.Create(Guid.CreateVersion7(), false));
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.Is<GetIntegrationRegistrationsForWorkProcessesQuery>(q => q.ExternalId == wpExternalId), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<IntegrationRegistration<Guid, Guid>> { deactivated });

        // Act
        var result = await _sut.EnsureWorkProcessIntegration(connectionId, wpExternalId, CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("Agile is deactivated");
        _mocker.GetMock<IDispatcher>()
            .Verify(s => s.Send(It.IsAny<UpdateAzureDevOpsWorkProcessIntegrationStateCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task EnsureWorkProcessIntegration_HappyPath_Succeeds()
    {
        // Arrange
        var connectionId = Guid.CreateVersion7();
        var wpExternalId = Guid.CreateVersion7();
        var wpInternalId = Guid.CreateVersion7();

        var details = CreateConnectionDetails(connectionId,
            workProcesses: [new AzureDevOpsWorkProcessDto { ExternalId = wpExternalId, Name = "Agile" }]);
        SetupConnectionQuery(connectionId, details);

        // ExternalWorkProcessExistsQuery
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<ExternalWorkProcessExistsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        // GetWorkProcess (external)
        var mockWpConfig = new Mock<IExternalWorkProcessConfiguration>();
        mockWpConfig.Setup(p => p.Name).Returns("Agile");
        mockWpConfig.Setup(p => p.WorkTypes).Returns(new List<IExternalWorkTypeWorkflow>());
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetWorkProcess(It.IsAny<AzureDevOpsConnectionContext>(), wpExternalId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(mockWpConfig.Object));

        // CreateExternalWorkProcessCommand
        var integrationState = IntegrationState<Guid>.Create(wpInternalId, true);
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<CreateExternalWorkProcessCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(integrationState));

        // UpdateAzureDevOpsWorkProcessIntegrationStateCommand
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<UpdateAzureDevOpsWorkProcessIntegrationStateCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        // SyncExternalWorkProcessWorkflowsCommand
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<SyncExternalWorkProcessWorkflowsCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        // Act
        var result = await _sut.EnsureWorkProcessIntegration(connectionId, wpExternalId, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(new WorkProcessIntegration(wpInternalId, ReadFromSource: true));
        _mocker.GetMock<IDispatcher>()
            .Verify(s => s.Send(It.Is<CreateExternalWorkProcessCommand>(c => c.Connector == Connector.AzureDevOps && c.ExternalWorkProcess == mockWpConfig.Object), It.IsAny<CancellationToken>()), Times.Once);
        // The process is mirrored in the status workflow engine from what was just read.
        _mocker.GetMock<IDispatcher>()
            .Verify(s => s.Send(It.Is<SyncExternalWorkProcessWorkflowsCommand>(c => c.WorkProcess == mockWpConfig.Object), It.IsAny<CancellationToken>()), Times.Once);
        // Callers refresh the organization configuration themselves.
        _mocker.GetMock<IAzureDevOpsService>()
            .Verify(s => s.TestConnection(It.IsAny<AzureDevOpsConnectionContext>()), Times.Never);
    }

    [Fact]
    public async Task EnsureWorkProcessIntegration_WhenTheEngineRefusesTheProcess_Fails()
    {
        // Arrange
        var connectionId = Guid.CreateVersion7();
        var wpExternalId = Guid.CreateVersion7();
        var wpInternalId = Guid.CreateVersion7();

        var details = CreateConnectionDetails(connectionId,
            workProcesses: [new AzureDevOpsWorkProcessDto { ExternalId = wpExternalId, Name = "Agile" }]);
        SetupConnectionQuery(connectionId, details);
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<ExternalWorkProcessExistsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        var mockWpConfig = new Mock<IExternalWorkProcessConfiguration>();
        mockWpConfig.Setup(p => p.Name).Returns("Agile");
        mockWpConfig.Setup(p => p.WorkTypes).Returns(new List<IExternalWorkTypeWorkflow>());
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetWorkProcess(It.IsAny<AzureDevOpsConnectionContext>(), wpExternalId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(mockWpConfig.Object));
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<CreateExternalWorkProcessCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(IntegrationState<Guid>.Create(wpInternalId, true)));
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<UpdateAzureDevOpsWorkProcessIntegrationStateCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<SyncExternalWorkProcessWorkflowsCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure("Unable to sync the workflow for Bug: The source lists New twice."));

        // Act
        var result = await _sut.EnsureWorkProcessIntegration(connectionId, wpExternalId, TestContext.Current.CancellationToken);

        // Assert
        // Work items take their statuses from the engine's copy, so none of the process's could sync.
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Unable to sync the workflow for Bug: The source lists New twice.");
    }

    #endregion

    #region InitWorkspaceIntegration

    [Fact]
    public async Task InitWorkspaceIntegration_WhenConnectionNotFound_ReturnsFailure()
    {
        // Arrange
        var connectionId = Guid.CreateVersion7();
        var wsExternalId = Guid.CreateVersion7();
        SetupConnectionQuery(connectionId, null);

        // Act
        var result = await _sut.InitWorkspaceIntegration(connectionId, wsExternalId, "TESTWS", "Test Workspace", CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
    }

    [Fact]
    public async Task InitWorkspaceIntegration_WhenWorkspaceNotLinked_ReturnsFailure()
    {
        // Arrange
        var connectionId = Guid.CreateVersion7();
        var wsExternalId = Guid.CreateVersion7();
        var details = CreateConnectionDetails(connectionId,
            workspaces: [new AzureDevOpsWorkspaceDto
            {
                ExternalId = Guid.CreateVersion7(), // different
                Name = "Other Workspace",
                WorkProcessId = Guid.CreateVersion7()
            }]);
        SetupConnectionQuery(connectionId, details);

        // Act
        var result = await _sut.InitWorkspaceIntegration(connectionId, wsExternalId, "TESTWS", "Test Workspace", CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("not linked");
    }

    [Fact]
    public async Task InitWorkspaceIntegration_WhenTheProjectIsAlreadyInWayd_OffersTakeOverInstead()
    {
        // Arrange
        var connectionId = Guid.CreateVersion7();
        var wsExternalId = Guid.CreateVersion7();
        var wpExternalId = Guid.CreateVersion7();
        var details = CreateConnectionDetails(connectionId,
            workspaces: [new AzureDevOpsWorkspaceDto { ExternalId = wsExternalId, Name = "TestProject", WorkProcessId = wpExternalId }]);
        SetupConnectionQuery(connectionId, details);
        SetupOrganizationRefresh();
        SetupWorkspaceCreation(wsExternalId, Guid.CreateVersion7());
        SetupExistingWorkspaces(ExistingWorkspace(Guid.CreateVersion7(), wsExternalId, Guid.CreateVersion7()));

        // Act
        var result = await _sut.InitWorkspaceIntegration(connectionId, wsExternalId, "TESTWS", "Test Workspace", TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Project TestProject is already in Wayd as workspace OLDWS. Take it over instead of setting it up.");
        _mocker.GetMock<IDispatcher>()
            .Verify(s => s.Send(It.Is<GetExternalWorkspacesQuery>(q =>
                q.Connector == Connector.AzureDevOps
                && q.SystemId == "test-system-id"
                && q.ExternalIds.SequenceEqual(new[] { wsExternalId.ToString() })), It.IsAny<CancellationToken>()), Times.Once);
        _mocker.GetMock<IDispatcher>()
            .Verify(s => s.Send(It.IsAny<CreateExternalWorkspaceCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task InitWorkspaceIntegration_WhenTheProjectsWorkspaceWasReleased_SaysItCannotBeSetUp()
    {
        // Arrange
        var connectionId = Guid.CreateVersion7();
        var wsExternalId = Guid.CreateVersion7();
        var details = CreateConnectionDetails(connectionId,
            workspaces: [new AzureDevOpsWorkspaceDto { ExternalId = wsExternalId, Name = "TestProject", WorkProcessId = Guid.CreateVersion7() }]);
        SetupConnectionQuery(connectionId, details);
        SetupOrganizationRefresh();
        SetupWorkspaceCreation(wsExternalId, Guid.CreateVersion7());
        SetupExistingWorkspaces(ExistingWorkspace(Guid.CreateVersion7(), wsExternalId, Guid.CreateVersion7(), ownership: Ownership.Owned));

        // Act
        var result = await _sut.InitWorkspaceIntegration(connectionId, wsExternalId, "TESTWS", "Test Workspace", TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Workspace OLDWS was released to Wayd. Adopt it to sync it from this connection again.");
        _mocker.GetMock<IDispatcher>()
            .Verify(s => s.Send(It.IsAny<CreateExternalWorkspaceCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task InitWorkspaceIntegration_WhenAlreadySetUpOnThisConnection_ReturnsFailure()
    {
        // Arrange
        var connectionId = Guid.CreateVersion7();
        var wsExternalId = Guid.CreateVersion7();
        var details = CreateConnectionDetails(connectionId,
            workspaces: [new AzureDevOpsWorkspaceDto
            {
                ExternalId = wsExternalId,
                Name = "TestProject",
                WorkProcessId = Guid.CreateVersion7(),
                IntegrationState = new IntegrationStateDto { InternalId = Guid.CreateVersion7(), IsActive = true }
            }]);
        SetupConnectionQuery(connectionId, details);
        SetupOrganizationRefresh();
        SetupWorkspaceCreation(wsExternalId, Guid.CreateVersion7());

        // Act
        var result = await _sut.InitWorkspaceIntegration(connectionId, wsExternalId, "TESTWS", "Test Workspace", TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("already set up on this connection");
        _mocker.GetMock<IDispatcher>()
            .Verify(s => s.Send(It.IsAny<CreateExternalWorkspaceCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task InitWorkspaceIntegration_WhenDuplicateKey_ReturnsFailure()
    {
        // Arrange
        var connectionId = Guid.CreateVersion7();
        var wsExternalId = Guid.CreateVersion7();
        var details = CreateConnectionDetails(connectionId,
            workspaces: [new AzureDevOpsWorkspaceDto { ExternalId = wsExternalId, Name = "TestProject", WorkProcessId = Guid.CreateVersion7() }]);
        SetupConnectionQuery(connectionId, details);

        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<WorkspaceKeyExistsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        // Act
        var result = await _sut.InitWorkspaceIntegration(connectionId, wsExternalId, "TESTWS", "Test Workspace", CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("already in use");
    }

    [Fact]
    public async Task InitWorkspaceIntegration_WhenMissingSystemId_ReturnsFailure()
    {
        // Arrange
        var connectionId = Guid.CreateVersion7();
        var wsExternalId = Guid.CreateVersion7();
        var details = CreateConnectionDetails(connectionId, systemId: null,
            workspaces: [new AzureDevOpsWorkspaceDto { ExternalId = wsExternalId, Name = "TestProject", WorkProcessId = Guid.CreateVersion7() }]);
        SetupConnectionQuery(connectionId, details);

        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<WorkspaceKeyExistsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        // SyncOrganizationConfiguration dependencies
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.TestConnection(It.IsAny<AzureDevOpsConnectionContext>()))
            .ReturnsAsync(Result.Success());
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetWorkProcesses(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new List<IExternalWorkProcess>()));
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetWorkspaces(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new List<IExternalWorkspace>()));
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<GetIntegrationRegistrationsForWorkProcessesQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<IntegrationRegistration<Guid, Guid>>());
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<SyncAzureDevOpsConnectionConfigurationCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        // Act
        var result = await _sut.InitWorkspaceIntegration(connectionId, wsExternalId, "TESTWS", "Test Workspace", CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("systemId");
    }

    [Fact]
    public async Task InitWorkspaceIntegration_HappyPath_Succeeds()
    {
        // Arrange
        var connectionId = Guid.CreateVersion7();
        var wsExternalId = Guid.CreateVersion7();
        var wsInternalId = Guid.CreateVersion7();
        var wpExternalId = Guid.CreateVersion7();
        var details = CreateConnectionDetails(connectionId,
            workProcesses: [new AzureDevOpsWorkProcessDto
            {
                ExternalId = wpExternalId,
                Name = "Agile",
                IntegrationState = new IntegrationStateDto { InternalId = Guid.CreateVersion7(), IsActive = true }
            }],
            workspaces: [new AzureDevOpsWorkspaceDto { ExternalId = wsExternalId, Name = "TestProject", WorkProcessId = wpExternalId }]);
        SetupConnectionQuery(connectionId, details);
        SetupOrganizationRefresh();
        SetupWorkspaceCreation(wsExternalId, wsInternalId);

        // Act
        var result = await _sut.InitWorkspaceIntegration(connectionId, wsExternalId, "TESTWS", "Test Workspace", CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(wsInternalId);
        _mocker.GetMock<IDispatcher>()
            .Verify(s => s.Send(It.IsAny<CreateExternalWorkProcessCommand>(), It.IsAny<CancellationToken>()), Times.Never);
        // Assigned now, the workspace can take items another workspace's sync moves into it before its own first sync.
        _mocker.GetMock<IDispatcher>()
            .Verify(s => s.Send(It.Is<SyncExternalWorkspaceWorkflowAssignmentCommand>(c => c.WorkspaceId == wsInternalId), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task InitWorkspaceIntegration_WhenTheWorkspaceCannotBeAssignedItsScheme_StillSucceeds()
    {
        // Arrange — the workspace is created and linked; its first sync assigns it again before any item
        var connectionId = Guid.CreateVersion7();
        var wsExternalId = Guid.CreateVersion7();
        var wsInternalId = Guid.CreateVersion7();
        var wpExternalId = Guid.CreateVersion7();
        var details = CreateConnectionDetails(connectionId,
            workProcesses: [new AzureDevOpsWorkProcessDto
            {
                ExternalId = wpExternalId,
                Name = "Agile",
                IntegrationState = new IntegrationStateDto { InternalId = Guid.CreateVersion7(), IsActive = true }
            }],
            workspaces: [new AzureDevOpsWorkspaceDto { ExternalId = wsExternalId, Name = "TestProject", WorkProcessId = wpExternalId }]);
        SetupConnectionQuery(connectionId, details);
        SetupOrganizationRefresh();
        SetupWorkspaceCreation(wsExternalId, wsInternalId);
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<SyncExternalWorkspaceWorkflowAssignmentCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure("Workspace not found."));

        // Act
        var result = await _sut.InitWorkspaceIntegration(connectionId, wsExternalId, "TESTWS", "Test Workspace", TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        result.Value.Should().Be(wsInternalId);
        _mocker.GetMock<IDispatcher>()
            .Verify(s => s.Send(It.IsAny<UpdateAzureDevOpsWorkspaceIntegrationStateCommand>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task InitWorkspaceIntegration_WhenWorkProcessNotSetUp_SetsItUpBeforeTheWorkspace()
    {
        // Arrange
        var connectionId = Guid.CreateVersion7();
        var wsExternalId = Guid.CreateVersion7();
        var wsInternalId = Guid.CreateVersion7();
        var wpExternalId = Guid.CreateVersion7();
        var details = CreateConnectionDetails(connectionId,
            workProcesses: [new AzureDevOpsWorkProcessDto { ExternalId = wpExternalId, Name = "Agile" }],
            workspaces: [new AzureDevOpsWorkspaceDto { ExternalId = wsExternalId, Name = "TestProject", WorkProcessId = wpExternalId }]);
        SetupConnectionQuery(connectionId, details);
        SetupOrganizationRefresh();
        SetupWorkspaceCreation(wsExternalId, wsInternalId);

        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<ExternalWorkProcessExistsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var mockWpConfig = new Mock<IExternalWorkProcessConfiguration>();
        mockWpConfig.Setup(p => p.Name).Returns("Agile");
        mockWpConfig.Setup(p => p.WorkTypes).Returns(new List<IExternalWorkTypeWorkflow>());
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetWorkProcess(It.IsAny<AzureDevOpsConnectionContext>(), wpExternalId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(mockWpConfig.Object));

        var sequence = new List<string>();
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<CreateExternalWorkProcessCommand>(), It.IsAny<CancellationToken>()))
            .Callback(() => sequence.Add(nameof(CreateExternalWorkProcessCommand)))
            .ReturnsAsync(Result.Success(IntegrationState<Guid>.Create(Guid.CreateVersion7(), true)));
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<UpdateAzureDevOpsWorkProcessIntegrationStateCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<CreateExternalWorkspaceCommand>(), It.IsAny<CancellationToken>()))
            .Callback(() => sequence.Add(nameof(CreateExternalWorkspaceCommand)))
            .ReturnsAsync(Result.Success(IntegrationState<Guid>.Create(wsInternalId, true)));

        // Act
        var result = await _sut.InitWorkspaceIntegration(connectionId, wsExternalId, "TESTWS", "Test Workspace", CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(wsInternalId);
        sequence.Should().Equal(nameof(CreateExternalWorkProcessCommand), nameof(CreateExternalWorkspaceCommand));
    }

    [Fact]
    public async Task InitWorkspaceIntegration_WhenWorkProcessDeactivated_ReturnsFailureWithoutCreatingTheWorkspace()
    {
        // Arrange
        var connectionId = Guid.CreateVersion7();
        var wsExternalId = Guid.CreateVersion7();
        var wpExternalId = Guid.CreateVersion7();
        var details = CreateConnectionDetails(connectionId,
            workProcesses: [new AzureDevOpsWorkProcessDto
            {
                ExternalId = wpExternalId,
                Name = "Agile",
                IntegrationState = new IntegrationStateDto { InternalId = Guid.CreateVersion7(), IsActive = false }
            }],
            workspaces: [new AzureDevOpsWorkspaceDto { ExternalId = wsExternalId, Name = "TestProject", WorkProcessId = wpExternalId }]);
        SetupConnectionQuery(connectionId, details);
        SetupOrganizationRefresh();
        SetupWorkspaceCreation(wsExternalId, Guid.CreateVersion7());

        // Act
        var result = await _sut.InitWorkspaceIntegration(connectionId, wsExternalId, "TESTWS", "Test Workspace", CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("deactivated");
        _mocker.GetMock<IDispatcher>()
            .Verify(s => s.Send(It.IsAny<CreateExternalWorkspaceCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task InitWorkspaceIntegration_WhenProjectHasNoWorkProcess_ReturnsFailure()
    {
        // Arrange
        var connectionId = Guid.CreateVersion7();
        var wsExternalId = Guid.CreateVersion7();
        var details = CreateConnectionDetails(connectionId,
            workspaces: [new AzureDevOpsWorkspaceDto { ExternalId = wsExternalId, Name = "TestProject", WorkProcessId = Guid.Empty }]);
        SetupConnectionQuery(connectionId, details);
        SetupOrganizationRefresh();
        SetupWorkspaceCreation(wsExternalId, Guid.CreateVersion7());

        // Act
        var result = await _sut.InitWorkspaceIntegration(connectionId, wsExternalId, "TESTWS", "Test Workspace", CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("no work process for project TestProject");
        _mocker.GetMock<IDispatcher>()
            .Verify(s => s.Send(It.IsAny<CreateExternalWorkspaceCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    #endregion

    #region TakeOverWorkspaceIntegration

    private (Guid ConnectionId, Guid WsExternalId, Guid WpExternalId, Guid WpInternalId) ArrangeTakeOver()
    {
        var connectionId = Guid.CreateVersion7();
        var wsExternalId = Guid.CreateVersion7();
        var wpExternalId = Guid.CreateVersion7();
        var wpInternalId = Guid.CreateVersion7();
        var details = CreateConnectionDetails(connectionId,
            workProcesses: [new AzureDevOpsWorkProcessDto
            {
                ExternalId = wpExternalId,
                Name = "Agile",
                IntegrationState = new IntegrationStateDto { InternalId = wpInternalId, IsActive = true }
            }],
            workspaces: [new AzureDevOpsWorkspaceDto { ExternalId = wsExternalId, Name = "TestProject", WorkProcessId = wpExternalId }]);
        SetupConnectionQuery(connectionId, details);
        SetupOrganizationRefresh();

        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<TakeOverAzureDevOpsWorkspaceCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        return (connectionId, wsExternalId, wpExternalId, wpInternalId);
    }

    [Fact]
    public async Task TakeOverWorkspaceIntegration_HappyPath_TakesTheWorkspaceOver()
    {
        // Arrange
        var (connectionId, wsExternalId, _, wpInternalId) = ArrangeTakeOver();
        var wsInternalId = Guid.CreateVersion7();
        SetupExistingWorkspaces(ExistingWorkspace(wsInternalId, wsExternalId, wpInternalId));

        // Act
        var result = await _sut.TakeOverWorkspaceIntegration(connectionId, wsExternalId, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        result.Value.Should().Be(wsInternalId);

        var dispatcher = _mocker.GetMock<IDispatcher>();
        dispatcher.Verify(s => s.Send(It.Is<TakeOverAzureDevOpsWorkspaceCommand>(c =>
            c.ConnectionId == connectionId && c.WorkspaceExternalId == wsExternalId && c.WorkspaceId == wsInternalId && c.WorkspaceKey == "OLDWS"), It.IsAny<CancellationToken>()), Times.Once);
        dispatcher.Verify(s => s.Send(It.IsAny<CreateExternalWorkspaceCommand>(), It.IsAny<CancellationToken>()), Times.Never);
        dispatcher.Verify(s => s.Send(It.IsAny<SetSystemIdOnExternalWorkspacesCommand>(), It.IsAny<CancellationToken>()), Times.Never);
        dispatcher.Verify(s => s.Send(It.IsAny<ChangeExternalWorkspaceWorkProcessCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task TakeOverWorkspaceIntegration_WhenNoWorkspaceInWayd_ReturnsFailure()
    {
        // Arrange
        var (connectionId, wsExternalId, _, _) = ArrangeTakeOver();
        SetupExistingWorkspaces();

        // Act
        var result = await _sut.TakeOverWorkspaceIntegration(connectionId, wsExternalId, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("Set it up instead");
        _mocker.GetMock<IDispatcher>()
            .Verify(s => s.Send(It.IsAny<TakeOverAzureDevOpsWorkspaceCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task TakeOverWorkspaceIntegration_WhenTheWorkspaceWasReleased_ReturnsFailure()
    {
        // Arrange
        var (connectionId, wsExternalId, _, wpInternalId) = ArrangeTakeOver();
        SetupExistingWorkspaces(ExistingWorkspace(Guid.CreateVersion7(), wsExternalId, wpInternalId, ownership: Ownership.Owned));

        // Act
        var result = await _sut.TakeOverWorkspaceIntegration(connectionId, wsExternalId, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Workspace OLDWS was released to Wayd. Adopt it to sync it from this connection again.");
        _mocker.GetMock<IDispatcher>()
            .Verify(s => s.Send(It.IsAny<TakeOverAzureDevOpsWorkspaceCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task TakeOverWorkspaceIntegration_WhenTheProjectMatchesTwoWorkspaces_ReturnsFailure()
    {
        // Arrange
        var (connectionId, wsExternalId, _, wpInternalId) = ArrangeTakeOver();
        SetupExistingWorkspaces(
            ExistingWorkspace(Guid.CreateVersion7(), wsExternalId, wpInternalId),
            ExistingWorkspace(Guid.CreateVersion7(), wsExternalId, wpInternalId, systemId: null));

        // Act
        var result = await _sut.TakeOverWorkspaceIntegration(connectionId, wsExternalId, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("more than one Wayd workspace");
        _mocker.GetMock<IDispatcher>()
            .Verify(s => s.Send(It.IsAny<TakeOverAzureDevOpsWorkspaceCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task TakeOverWorkspaceIntegration_WhenAlreadySetUpOnThisConnection_ReturnsFailure()
    {
        // Arrange
        var connectionId = Guid.CreateVersion7();
        var wsExternalId = Guid.CreateVersion7();
        var details = CreateConnectionDetails(connectionId,
            workspaces: [new AzureDevOpsWorkspaceDto
            {
                ExternalId = wsExternalId,
                Name = "TestProject",
                WorkProcessId = Guid.CreateVersion7(),
                IntegrationState = new IntegrationStateDto { InternalId = Guid.CreateVersion7(), IsActive = true }
            }]);
        SetupConnectionQuery(connectionId, details);
        SetupOrganizationRefresh();

        // Act
        var result = await _sut.TakeOverWorkspaceIntegration(connectionId, wsExternalId, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("already set up on this connection");
    }

    [Fact]
    public async Task TakeOverWorkspaceIntegration_WhenTheWorkspaceHasNoSystemId_RecordsItBeforeTakingOver()
    {
        // Arrange
        var (connectionId, wsExternalId, _, wpInternalId) = ArrangeTakeOver();
        var wsInternalId = Guid.CreateVersion7();
        SetupExistingWorkspaces(ExistingWorkspace(wsInternalId, wsExternalId, wpInternalId, systemId: null));

        var sequence = new List<string>();
        var dispatcher = _mocker.GetMock<IDispatcher>();
        dispatcher
            .Setup(s => s.Send(It.IsAny<SetSystemIdOnExternalWorkspacesCommand>(), It.IsAny<CancellationToken>()))
            .Callback(() => sequence.Add(nameof(SetSystemIdOnExternalWorkspacesCommand)))
            .ReturnsAsync(Result.Success());
        dispatcher
            .Setup(s => s.Send(It.IsAny<TakeOverAzureDevOpsWorkspaceCommand>(), It.IsAny<CancellationToken>()))
            .Callback(() => sequence.Add(nameof(TakeOverAzureDevOpsWorkspaceCommand)))
            .ReturnsAsync(Result.Success());

        // Act
        var result = await _sut.TakeOverWorkspaceIntegration(connectionId, wsExternalId, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        sequence.Should().Equal(nameof(SetSystemIdOnExternalWorkspacesCommand), nameof(TakeOverAzureDevOpsWorkspaceCommand));
        dispatcher.Verify(s => s.Send(It.Is<SetSystemIdOnExternalWorkspacesCommand>(c =>
            c.WorkspaceIds.SequenceEqual(new[] { wsInternalId }) && c.Connector == Connector.AzureDevOps && c.SystemId == "test-system-id"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task TakeOverWorkspaceIntegration_WhenTheProjectChangedProcess_MovesTheWorkspaceBeforeTakingOver()
    {
        // Arrange
        var (connectionId, wsExternalId, wpExternalId, _) = ArrangeTakeOver();
        var wsInternalId = Guid.CreateVersion7();
        SetupExistingWorkspaces(ExistingWorkspace(wsInternalId, wsExternalId, workProcessId: Guid.CreateVersion7()));

        var sequence = new List<string>();
        var dispatcher = _mocker.GetMock<IDispatcher>();
        dispatcher
            .Setup(s => s.Send(It.IsAny<ChangeExternalWorkspaceWorkProcessCommand>(), It.IsAny<CancellationToken>()))
            .Callback(() => sequence.Add(nameof(ChangeExternalWorkspaceWorkProcessCommand)))
            .ReturnsAsync(Result.Success());
        dispatcher
            .Setup(s => s.Send(It.IsAny<TakeOverAzureDevOpsWorkspaceCommand>(), It.IsAny<CancellationToken>()))
            .Callback(() => sequence.Add(nameof(TakeOverAzureDevOpsWorkspaceCommand)))
            .ReturnsAsync(Result.Success());

        // Act
        var result = await _sut.TakeOverWorkspaceIntegration(connectionId, wsExternalId, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        sequence.Should().Equal(nameof(ChangeExternalWorkspaceWorkProcessCommand), nameof(TakeOverAzureDevOpsWorkspaceCommand));
        dispatcher.Verify(s => s.Send(It.Is<ChangeExternalWorkspaceWorkProcessCommand>(c =>
            c.WorkspaceId == wsInternalId && c.NewWorkProcessExternalId == wpExternalId), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task TakeOverWorkspaceIntegration_WhenTheTakeOverFails_ReturnsTheFailure()
    {
        // Arrange
        var (connectionId, wsExternalId, _, wpInternalId) = ArrangeTakeOver();
        SetupExistingWorkspaces(ExistingWorkspace(Guid.CreateVersion7(), wsExternalId, wpInternalId));
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<TakeOverAzureDevOpsWorkspaceCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure("The connection Other reaches another organization and cannot hand over project TestProject."));

        // Act
        var result = await _sut.TakeOverWorkspaceIntegration(connectionId, wsExternalId, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("another organization");
    }

    [Fact]
    public async Task AdoptWorkspaceIntegration_HappyPath_AdoptsThenLinksTheWorkspace()
    {
        // Arrange
        var (connectionId, wsExternalId, _, wpInternalId) = ArrangeTakeOver();
        var wsInternalId = Guid.CreateVersion7();
        SetupExistingWorkspaces(ExistingWorkspace(wsInternalId, wsExternalId, wpInternalId, ownership: Ownership.Owned, systemId: null));

        var sequence = new List<string>();
        var dispatcher = _mocker.GetMock<IDispatcher>();
        dispatcher
            .Setup(s => s.Send(It.IsAny<AdoptExternalWorkspaceCommand>(), It.IsAny<CancellationToken>()))
            .Callback(() => sequence.Add(nameof(AdoptExternalWorkspaceCommand)))
            .ReturnsAsync(Result.Success());
        dispatcher
            .Setup(s => s.Send(It.IsAny<TakeOverAzureDevOpsWorkspaceCommand>(), It.IsAny<CancellationToken>()))
            .Callback(() => sequence.Add(nameof(TakeOverAzureDevOpsWorkspaceCommand)))
            .ReturnsAsync(Result.Success());

        // Act
        var result = await _sut.AdoptWorkspaceIntegration(connectionId, wsExternalId, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        result.Value.Should().Be(wsInternalId);
        sequence.Should().Equal(nameof(AdoptExternalWorkspaceCommand), nameof(TakeOverAzureDevOpsWorkspaceCommand));
        dispatcher.Verify(s => s.Send(It.Is<AdoptExternalWorkspaceCommand>(c =>
            c.WorkspaceId == wsInternalId && c.Connector == Connector.AzureDevOps && c.SystemId == "test-system-id" && c.ExternalId == wsExternalId.ToString()), It.IsAny<CancellationToken>()), Times.Once);
        dispatcher.Verify(s => s.Send(It.IsAny<SetSystemIdOnExternalWorkspacesCommand>(), It.IsAny<CancellationToken>()), Times.Never);
        dispatcher.Verify(s => s.Send(It.IsAny<CreateExternalWorkspaceCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task AdoptWorkspaceIntegration_WhenTheWorkspaceIsStillManaged_ReturnsFailure()
    {
        // Arrange
        var (connectionId, wsExternalId, _, wpInternalId) = ArrangeTakeOver();
        SetupExistingWorkspaces(ExistingWorkspace(Guid.CreateVersion7(), wsExternalId, wpInternalId));

        // Act
        var result = await _sut.AdoptWorkspaceIntegration(connectionId, wsExternalId, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("taken over rather than adopted");
        var dispatcher = _mocker.GetMock<IDispatcher>();
        dispatcher.Verify(s => s.Send(It.IsAny<AdoptExternalWorkspaceCommand>(), It.IsAny<CancellationToken>()), Times.Never);
        dispatcher.Verify(s => s.Send(It.IsAny<TakeOverAzureDevOpsWorkspaceCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task AdoptWorkspaceIntegration_WhenTheAdoptionFails_DoesNotLinkTheWorkspace()
    {
        // Arrange
        var (connectionId, wsExternalId, _, wpInternalId) = ArrangeTakeOver();
        SetupExistingWorkspaces(ExistingWorkspace(Guid.CreateVersion7(), wsExternalId, wpInternalId, ownership: Ownership.Owned));
        var dispatcher = _mocker.GetMock<IDispatcher>();
        dispatcher
            .Setup(s => s.Send(It.IsAny<AdoptExternalWorkspaceCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure("The record was released from a different external record and cannot be adopted as this one."));

        // Act
        var result = await _sut.AdoptWorkspaceIntegration(connectionId, wsExternalId, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("different external record");
        dispatcher.Verify(s => s.Send(It.IsAny<TakeOverAzureDevOpsWorkspaceCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task AdoptWorkspaceIntegration_WhenLinkingFailsAfterTheAdoption_ReturnsFailure_AndATakeOverFinishesIt()
    {
        // Arrange — the adoption saves on its own, so a failed link leaves the workspace managed with no holder
        var (connectionId, wsExternalId, _, wpInternalId) = ArrangeTakeOver();
        var wsInternalId = Guid.CreateVersion7();
        SetupExistingWorkspaces(ExistingWorkspace(wsInternalId, wsExternalId, wpInternalId, ownership: Ownership.Owned));
        var dispatcher = _mocker.GetMock<IDispatcher>();
        dispatcher
            .Setup(s => s.Send(It.IsAny<AdoptExternalWorkspaceCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());
        dispatcher
            .SetupSequence(s => s.Send(It.IsAny<TakeOverAzureDevOpsWorkspaceCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure("The connection changed while the workspace was being taken over. Try again."))
            .ReturnsAsync(Result.Success());

        // Act
        var adoptResult = await _sut.AdoptWorkspaceIntegration(connectionId, wsExternalId, TestContext.Current.CancellationToken);
        SetupExistingWorkspaces(ExistingWorkspace(wsInternalId, wsExternalId, wpInternalId, ownership: Ownership.Managed));
        var retryAsAdopt = await _sut.AdoptWorkspaceIntegration(connectionId, wsExternalId, TestContext.Current.CancellationToken);
        var retryAsTakeOver = await _sut.TakeOverWorkspaceIntegration(connectionId, wsExternalId, TestContext.Current.CancellationToken);

        // Assert
        adoptResult.IsFailure.Should().BeTrue();
        adoptResult.Error.Should().Contain("Try again");
        retryAsAdopt.IsFailure.Should().BeTrue("the workspace is managed again, so the Projects list offers Take Over");
        retryAsTakeOver.IsSuccess.Should().BeTrue(retryAsTakeOver.IsFailure ? retryAsTakeOver.Error : null);
        retryAsTakeOver.Value.Should().Be(wsInternalId);
        dispatcher.Verify(s => s.Send(It.IsAny<AdoptExternalWorkspaceCommand>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    #endregion
}
