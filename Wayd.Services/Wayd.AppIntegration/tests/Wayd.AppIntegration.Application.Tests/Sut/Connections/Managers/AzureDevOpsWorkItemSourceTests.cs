using CSharpFunctionalExtensions;
using AwesomeAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using Moq.AutoMock;
using NodaTime;
using Wayd.AppIntegration.Application.Connections.Dtos;
using Wayd.AppIntegration.Application.Connections.Dtos.AzureDevOps;
using Wayd.AppIntegration.Application.Connections.Managers;
using Wayd.AppIntegration.Application.Connections.Queries;
using Wayd.AppIntegration.Application.Connections.Queries.AzureDevOps;
using Wayd.AppIntegration.Application.Connectors.Dtos;
using Wayd.AppIntegration.Application.Interfaces;
using Wayd.AppIntegration.Domain.Models;
using Wayd.Common.Application.Dtos;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Interfaces.ExternalWork;
using Wayd.Common.Application.Models;
using Wayd.Common.Application.Requests.WorkManagement.Commands;
using Wayd.Common.Application.Requests.WorkManagement.Interfaces;
using Wayd.Common.Application.Requests.WorkManagement.Queries;
using Wayd.Common.Domain;
using Wayd.Common.Domain.Enums.AppIntegrations;
using Wayd.Common.Domain.Enums.Work;
using Wayd.Integrations.Abstractions;

namespace Wayd.AppIntegration.Application.Tests.Sut.Connections.Managers;

/// <summary>
/// Adapter-level tests for <see cref="AzureDevOpsWorkItemSource"/>. Covers bind validation, plan
/// flattening, work-process dedup, partial-failure semantics, and SyncType branching — the
/// behaviour the source must preserve from the deleted <c>AzureDevOpsSyncManager</c>.
/// </summary>
public class AzureDevOpsWorkItemSourceTests
{
    private readonly AutoMocker _mocker;
    private readonly AzureDevOpsWorkProcessSyncTracker _workProcessSyncTracker = new();
    private readonly AzureDevOpsWorkItemSource _sut;

    public AzureDevOpsWorkItemSourceTests()
    {
        _mocker = new AutoMocker();
        _mocker.Use<ILogger<AzureDevOpsWorkItemSource>>(Mock.Of<ILogger<AzureDevOpsWorkItemSource>>());
        _mocker.Use(_workProcessSyncTracker);
        _sut = _mocker.CreateInstance<AzureDevOpsWorkItemSource>();
    }

    #region Helpers

    private static SyncableConnectionDescriptor BuildDescriptor(
        Guid? connectionId = null,
        string? systemId = "system-1",
        AzureDevOpsBoardsConnectionConfiguration? cfg = null,
        AzureDevOpsBoardsTeamConfiguration? teamCfg = null)
    {
        return new SyncableConnectionDescriptor(
            ConnectionId: connectionId ?? Guid.CreateVersion7(),
            Connector: Connector.AzureDevOps,
            SystemId: systemId,
            Configuration: cfg ?? new AzureDevOpsBoardsConnectionConfiguration("TestOrg", "test-pat"),
            TeamConfiguration: teamCfg);
    }

    private static AzureDevOpsWorkProcessDto Process(Guid? externalId = null, Guid? internalId = null, bool isActive = true) =>
        new()
        {
            ExternalId = externalId ?? Guid.CreateVersion7(),
            Name = "Agile",
            Description = "desc",
            IntegrationState = isActive
                ? new IntegrationStateDto { InternalId = internalId ?? Guid.CreateVersion7(), IsActive = true }
                : null
        };

    private static AzureDevOpsWorkspaceDto Workspace(Guid workProcessExternalId, Guid? externalId = null, Guid? internalId = null, string name = "Project", bool isActive = true) =>
        new()
        {
            ExternalId = externalId ?? Guid.CreateVersion7(),
            Name = name,
            Description = "desc",
            WorkProcessId = workProcessExternalId,
            IntegrationState = isActive
                ? new IntegrationStateDto { InternalId = internalId ?? Guid.CreateVersion7(), IsActive = true }
                : null
        };

    private static AzureDevOpsConnectionDetailsDto BuildConnectionDetails(
        Guid connectionId,
        List<AzureDevOpsWorkProcessDto> processes,
        List<AzureDevOpsWorkspaceDto> workspaces,
        List<AzureDevOpsWorkspaceTeamDto>? teams = null,
        string systemId = "system-1") =>
        new()
        {
            Id = connectionId,
            Name = "Test Connection",
            Connector = new SimpleNavigationDto { Id = (int)Connector.AzureDevOps, Name = "Azure DevOps" },
            Capabilities = [ConnectorCapabilityDto.FromEnum(ConnectorCapability.WorkItems)],
            IsActive = true,
            IsValidConfiguration = true,
            SystemId = systemId,
            Configuration = new AzureDevOpsConnectionConfigurationDto
            {
                Organization = "TestOrg",
                PersonalAccessToken = "test-pat",
                OrganizationUrl = "https://dev.azure.com/TestOrg",
                WorkProcesses = processes,
                Workspaces = workspaces
            },
            TeamConfiguration = new AzureDevOpsTeamConfigurationDto { WorkspaceTeams = teams ?? [] }
        };

    private void StubWorkProcessSync()
    {
        var workProcessConfig = new Mock<IExternalWorkProcessConfiguration>();
        workProcessConfig.Setup(p => p.Name).Returns("Agile");
        workProcessConfig.Setup(p => p.WorkTypes).Returns(new List<IExternalWorkTypeWorkflow>());

        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetWorkProcess(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(workProcessConfig.Object));

        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<UpdateExternalWorkProcessCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        // SyncWorkspace
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetWorkspace(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new Mock<IExternalWorkspaceConfiguration>().Object));

        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<UpdateExternalWorkspaceCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<ChangeExternalWorkspaceWorkProcessCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<SyncExternalWorkProcessWorkflowsCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());

        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<SyncExternalWorkspaceWorkflowAssignmentCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());
    }

    private void StubWorkItemSubSteps()
    {
        StubWorkspaceWorkTypes("User Story");

        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<GetWorkItemsSyncWatermarkQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<Instant?>(null));

        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetWorkItems(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<string[]>(), It.IsAny<Dictionary<Guid, Guid?>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new ExternalWorkItemsRead(0, null, Batches())));

        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetParentLinkChanges(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<string[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new List<IExternalWorkItemLink>()));

        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetDependencyLinkChanges(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<string[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new List<IExternalWorkItemLink>()));

        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetDeletedWorkItemIds(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<string>(), It.IsAny<DateTime?>(), It.IsAny<string[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(Array.Empty<int>()));
    }

    #endregion

    // -------- Bind --------

    [Fact]
    public void Bind_RejectsWrongConnector()
    {
        var descriptor = new SyncableConnectionDescriptor(
            Guid.CreateVersion7(),
            Connector.Entra,
            SystemId: null,
            Configuration: new AzureDevOpsBoardsConnectionConfiguration("o", "p"),
            TeamConfiguration: null);

        var result = _sut.Bind(descriptor);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("Entra");
    }

    [Fact]
    public void Bind_RejectsWrongConfigurationType()
    {
        var descriptor = new SyncableConnectionDescriptor(
            Guid.CreateVersion7(),
            Connector.AzureDevOps,
            SystemId: null,
            Configuration: "not-a-config",
            TeamConfiguration: null);

        var result = _sut.Bind(descriptor);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("AzureDevOpsBoardsConnectionConfiguration");
    }

    [Fact]
    public void Bind_AcceptsValidDescriptor()
    {
        var result = _sut.Bind(BuildDescriptor());
        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Connector_ReturnsAzureDevOps()
    {
        _sut.Connector.Should().Be(Connector.AzureDevOps);
    }

    // -------- GetSyncPlan --------

    [Fact]
    public async Task GetSyncPlan_EmitsFlatTargetsForActiveWorkspacesUnderActiveProcesses()
    {
        var descriptor = BuildDescriptor();
        _sut.Bind(descriptor);

        var processId = Guid.CreateVersion7();
        var workspaceId = Guid.CreateVersion7();
        var details = BuildConnectionDetails(
            descriptor.ConnectionId,
            processes: [Process(externalId: processId)],
            workspaces: [Workspace(processId, externalId: workspaceId, name: "ProjectA")]);

        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.Is<GetAzureDevOpsConnectionQuery>(q => q.ConnectionId == descriptor.ConnectionId), It.IsAny<CancellationToken>()))
            .ReturnsAsync(details);

        var result = await _sut.GetSyncPlan(CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().HaveCount(1);
        var target = result.Value.Single();
        target.ExternalWorkspaceId.Should().Be(workspaceId);
        target.WorkspaceName.Should().Be("ProjectA");
        target.Filters.AsDictionary.Should().ContainKey(AzureDevOpsWorkItemSource.TeamSettingsFilterKey);
        // Runner never sees "work process" as a concept — verify only by absence of process-shaped fields on the target.
        target.GetType().GetProperties().Select(p => p.Name).Should().NotContain("WorkProcessId");
    }

    [Fact]
    public async Task GetSyncPlan_IncludesWorkspacesWhoseProcessIsNotSetUp()
    {
        // Arrange — preparing the workspace sets the process up, rather than the plan skipping it
        var descriptor = BuildDescriptor();
        _sut.Bind(descriptor);

        var processId = Guid.CreateVersion7();
        var details = BuildConnectionDetails(
            descriptor.ConnectionId,
            processes: [Process(externalId: processId, isActive: false)],
            workspaces: [Workspace(processId)]);

        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<GetAzureDevOpsConnectionQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(details);

        // Act
        var result = await _sut.GetSyncPlan(CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().HaveCount(1);
    }

    [Fact]
    public async Task GetSyncPlan_SkipsWorkspacesWhoseProcessIsDeactivatedInWayd()
    {
        // Arrange — deactivating a Wayd work process requires its workspaces to be deactivated
        // first, which does not reach the workspace's integration state
        var descriptor = BuildDescriptor();
        _sut.Bind(descriptor);

        var processId = Guid.CreateVersion7();
        var deactivatedProcess = Process(externalId: processId);
        deactivatedProcess.IntegrationState!.IsActive = false;
        var details = BuildConnectionDetails(
            descriptor.ConnectionId,
            processes: [deactivatedProcess],
            workspaces: [Workspace(processId)]);

        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<GetAzureDevOpsConnectionQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(details);

        // Act
        var result = await _sut.GetSyncPlan(CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEmpty();
    }

    [Fact]
    public async Task GetSyncPlan_SkipsInactiveWorkspaces()
    {
        var descriptor = BuildDescriptor();
        _sut.Bind(descriptor);

        var processId = Guid.CreateVersion7();
        var details = BuildConnectionDetails(
            descriptor.ConnectionId,
            processes: [Process(externalId: processId)],
            workspaces: [Workspace(processId, isActive: false)]);

        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<GetAzureDevOpsConnectionQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(details);

        var result = await _sut.GetSyncPlan(CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEmpty();
    }

    [Fact]
    public async Task GetSyncPlan_IncludesTeamSettingsForWorkspaceTeams()
    {
        var descriptor = BuildDescriptor();
        _sut.Bind(descriptor);

        var processId = Guid.CreateVersion7();
        var workspaceId = Guid.CreateVersion7();
        var teamId = Guid.CreateVersion7();
        var internalTeamId = Guid.CreateVersion7();
        var boardId = Guid.CreateVersion7();

        var details = BuildConnectionDetails(
            descriptor.ConnectionId,
            processes: [Process(externalId: processId)],
            workspaces: [Workspace(processId, externalId: workspaceId)],
            teams: [new AzureDevOpsWorkspaceTeamDto
            {
                WorkspaceId = workspaceId,
                TeamId = teamId,
                TeamName = "Alpha",
                BoardId = boardId,
                InternalTeamId = internalTeamId
            }]);

        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<GetAzureDevOpsConnectionQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(details);

        var result = await _sut.GetSyncPlan(CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        var target = result.Value.Single();
        target.Filters.TryGet(AzureDevOpsWorkItemSource.TeamSettingsFilterKey, out var settingsJson).Should().BeTrue();
        settingsJson.Should().Contain(teamId.ToString());
        settingsJson.Should().Contain(boardId.ToString());
    }

    [Fact]
    public async Task SyncIterations_GivesEachIterationItsAzureDevOpsTeamName()
    {
        // Arrange — a sprint's link in Azure DevOps is addressed by its team's name.
        var descriptor = BuildDescriptor();
        _sut.Bind(descriptor);

        var processId = Guid.CreateVersion7();
        var workspaceId = Guid.CreateVersion7();
        var teamId = Guid.CreateVersion7();

        var details = BuildConnectionDetails(
            descriptor.ConnectionId,
            processes: [Process(externalId: processId)],
            workspaces: [Workspace(processId, externalId: workspaceId)],
            teams: [new AzureDevOpsWorkspaceTeamDto
            {
                WorkspaceId = workspaceId,
                TeamId = teamId,
                TeamName = "Alpha",
                BoardId = Guid.CreateVersion7(),
                InternalTeamId = Guid.CreateVersion7()
            }]);

        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<GetAzureDevOpsConnectionQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(details);

        var teamSprint = Iteration(teamId);
        var unmapped = Iteration(Guid.CreateVersion7());
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetIterations(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<string>(), It.IsAny<Dictionary<Guid, Guid?>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new List<IExternalIteration<AzdoIterationMetadata>> { teamSprint, unmapped }));

        SyncAzureDevOpsIterationsCommand? sent = null;
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<SyncAzureDevOpsIterationsCommand>(), It.IsAny<CancellationToken>()))
            .Callback<ICommand, CancellationToken>((command, _) => sent = (SyncAzureDevOpsIterationsCommand)command)
            .ReturnsAsync(Result.Success());

        var target = (await _sut.GetSyncPlan(TestContext.Current.CancellationToken)).Value.Single();

        // Act
        var result = await _sut.SyncIterations(target, "system-1", Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        sent.Should().NotBeNull();
        teamSprint.Metadata.TeamName.Should().Be("Alpha");
        unmapped.Metadata.TeamName.Should().BeNull();
    }

    private static IExternalIteration<AzdoIterationMetadata> Iteration(Guid? teamId)
    {
        var metadata = new AzdoIterationMetadata { ProjectId = Guid.CreateVersion7(), Identifier = Guid.CreateVersion7(), Path = @"Project\Sprint 1" };
        return Mock.Of<IExternalIteration<AzdoIterationMetadata>>(i => i.TeamId == teamId && i.Metadata == metadata);
    }

    [Fact]
    public async Task GetSyncPlan_ReturnsFailureWhenConnectionNotFound()
    {
        var descriptor = BuildDescriptor();
        _sut.Bind(descriptor);

        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<GetAzureDevOpsConnectionQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AzureDevOpsConnectionDetailsDto?)null);

        var result = await _sut.GetSyncPlan(CancellationToken.None);

        result.IsFailure.Should().BeTrue();
    }

    // -------- PrepareWorkspaceForItemSync (work-process dedup) --------

    [Fact]
    public async Task PrepareWorkspaceForItemSync_OnlyCallsGetWorkProcessOncePerProcessAcrossMultipleWorkspaces()
    {
        var descriptor = BuildDescriptor();
        _sut.Bind(descriptor);

        var processId = Guid.CreateVersion7();
        var details = BuildConnectionDetails(
            descriptor.ConnectionId,
            processes: [Process(externalId: processId)],
            workspaces: [
                Workspace(processId, name: "ProjectA"),
                Workspace(processId, name: "ProjectB")
            ]);

        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<GetAzureDevOpsConnectionQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(details);

        var planResult = await _sut.GetSyncPlan(CancellationToken.None);
        planResult.Value.Should().HaveCount(2);

        StubWorkProcessSync();

        var syncId = Guid.CreateVersion7();
        foreach (var target in planResult.Value)
        {
            var prepResult = await _sut.PrepareWorkspaceForItemSync(target, syncId, CancellationToken.None);
            prepResult.IsSuccess.Should().BeTrue();
        }

        // Same process across both workspaces: GetWorkProcess should only fire once.
        _mocker.GetMock<IAzureDevOpsService>()
            .Verify(s => s.GetWorkProcess(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Once);
        // GetWorkspace is per-workspace.
        _mocker.GetMock<IAzureDevOpsService>()
            .Verify(s => s.GetWorkspace(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task PrepareWorkspaceForItemSync_UpdatesTheProcess_ThenKeepsItInTheEngine()
    {
        // Arrange
        var descriptor = BuildDescriptor();
        _sut.Bind(descriptor);
        var processId = Guid.CreateVersion7();
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<GetAzureDevOpsConnectionQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(BuildConnectionDetails(descriptor.ConnectionId, [Process(externalId: processId, internalId: Guid.CreateVersion7())], [Workspace(processId, name: "ProjectA")]));
        StubWorkProcessSync();

        var process = new Mock<IExternalWorkProcessConfiguration>();
        process.Setup(p => p.Name).Returns("Agile");
        process.Setup(p => p.WorkTypes).Returns([WorkTypeWorkflow("Bug"), WorkTypeWorkflow("Story")]);
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetWorkProcess(It.IsAny<AzureDevOpsConnectionContext>(), processId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(process.Object));

        var sequence = new List<string>();
        var dispatcher = _mocker.GetMock<IDispatcher>();
        dispatcher.Setup(s => s.Send(It.Is<UpdateExternalWorkProcessCommand>(c => c.ExternalWorkProcess == process.Object), It.IsAny<CancellationToken>()))
            .Callback(() => sequence.Add(nameof(UpdateExternalWorkProcessCommand)))
            .ReturnsAsync(Result.Success());
        dispatcher.Setup(s => s.Send(It.Is<SyncExternalWorkProcessWorkflowsCommand>(c => c.WorkProcess == process.Object), It.IsAny<CancellationToken>()))
            .Callback(() => sequence.Add(nameof(SyncExternalWorkProcessWorkflowsCommand)))
            .ReturnsAsync(Result.Success());

        var target = (await _sut.GetSyncPlan(TestContext.Current.CancellationToken)).Value.Single();

        // Act
        var result = await _sut.PrepareWorkspaceForItemSync(target, Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        sequence.Should().Equal(nameof(UpdateExternalWorkProcessCommand), nameof(SyncExternalWorkProcessWorkflowsCommand));
    }

    [Fact]
    public async Task PrepareWorkspaceForItemSync_WhenTheProcessCannotBeUpdated_FailsBeforeTheEngine()
    {
        // Arrange
        var descriptor = BuildDescriptor();
        _sut.Bind(descriptor);
        var processId = Guid.CreateVersion7();
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<GetAzureDevOpsConnectionQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(BuildConnectionDetails(descriptor.ConnectionId, [Process(externalId: processId, internalId: Guid.CreateVersion7())], [Workspace(processId, name: "ProjectA")]));
        StubWorkProcessSync();
        var dispatcher = _mocker.GetMock<IDispatcher>();
        dispatcher.Setup(s => s.Send(It.IsAny<UpdateExternalWorkProcessCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure("Work process not found."));

        var target = (await _sut.GetSyncPlan(TestContext.Current.CancellationToken)).Value.Single();

        // Act
        var result = await _sut.PrepareWorkspaceForItemSync(target, Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Work process not found.");
        dispatcher.Verify(s => s.Send(It.IsAny<SyncExternalWorkProcessWorkflowsCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private static IExternalWorkTypeWorkflow WorkTypeWorkflow(string name)
    {
        var workType = new Mock<IExternalWorkTypeWorkflow>();
        workType.Setup(t => t.Name).Returns(name);
        workType.Setup(t => t.IsActive).Returns(true);
        workType.Setup(t => t.WorkflowStates).Returns([]);
        return workType.Object;
    }

    [Fact]
    public async Task PrepareWorkspaceForItemSync_SyncsAProcessSharedByTwoConnectionsOncePerRun()
    {
        // Arrange — two connections to different organizations, both on a built-in process
        var processId = Guid.CreateVersion7();
        var firstDescriptor = BuildDescriptor();
        var secondDescriptor = BuildDescriptor();

        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.Is<GetAzureDevOpsConnectionQuery>(q => q.ConnectionId == firstDescriptor.ConnectionId), It.IsAny<CancellationToken>()))
            .ReturnsAsync(BuildConnectionDetails(firstDescriptor.ConnectionId, [Process(externalId: processId)], [Workspace(processId, name: "ProjectA")]));
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.Is<GetAzureDevOpsConnectionQuery>(q => q.ConnectionId == secondDescriptor.ConnectionId), It.IsAny<CancellationToken>()))
            .ReturnsAsync(BuildConnectionDetails(secondDescriptor.ConnectionId, [Process(externalId: processId)], [Workspace(processId, name: "ProjectB")]));
        StubWorkProcessSync();

        var secondSource = _mocker.CreateInstance<AzureDevOpsWorkItemSource>();
        var syncId = Guid.CreateVersion7();

        // Act
        foreach (var (source, descriptor) in new[] { (_sut, firstDescriptor), (secondSource, secondDescriptor) })
        {
            source.Bind(descriptor);
            var plan = await source.GetSyncPlan(CancellationToken.None);
            var prepResult = await source.PrepareWorkspaceForItemSync(plan.Value.Single(), syncId, CancellationToken.None);
            prepResult.IsSuccess.Should().BeTrue();
        }

        // Assert
        _mocker.GetMock<IAzureDevOpsService>()
            .Verify(s => s.GetWorkProcess(It.IsAny<AzureDevOpsConnectionContext>(), processId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task PrepareWorkspaceForItemSync_WhenTheProcessFailsToSync_SyncsItAgainForTheNextWorkspaceInTheRun()
    {
        // Arrange — two projects on one process; the engine refuses the process the first time
        var descriptor = BuildDescriptor();
        _sut.Bind(descriptor);
        var processId = Guid.CreateVersion7();
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<GetAzureDevOpsConnectionQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(BuildConnectionDetails(descriptor.ConnectionId, [Process(externalId: processId)],
                [Workspace(processId, name: "ProjectA"), Workspace(processId, name: "ProjectB")]));
        StubWorkProcessSync();
        var attempts = 0;
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<SyncExternalWorkProcessWorkflowsCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => ++attempts == 1 ? Result.Failure("Unable to sync the workflow for Bug.") : Result.Success());
        var plan = (await _sut.GetSyncPlan(TestContext.Current.CancellationToken)).Value;
        var syncId = Guid.CreateVersion7();

        // Act
        var first = await _sut.PrepareWorkspaceForItemSync(plan[0], syncId, TestContext.Current.CancellationToken);
        var second = await _sut.PrepareWorkspaceForItemSync(plan[1], syncId, TestContext.Current.CancellationToken);

        // Assert
        // Skipping it would sync the second project's items against a process the engine does not hold.
        first.IsFailure.Should().BeTrue();
        second.IsSuccess.Should().BeTrue(second.IsFailure ? second.Error : null);
        attempts.Should().Be(2);
    }

    [Fact]
    public async Task PrepareWorkspaceForItemSync_WhenTheProcessThrows_SyncsItAgainForTheNextWorkspaceInTheRun()
    {
        // Arrange — two projects on one process; reading the process throws the first time
        var descriptor = BuildDescriptor();
        _sut.Bind(descriptor);
        var processId = Guid.CreateVersion7();
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<GetAzureDevOpsConnectionQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(BuildConnectionDetails(descriptor.ConnectionId, [Process(externalId: processId)],
                [Workspace(processId, name: "ProjectA"), Workspace(processId, name: "ProjectB")]));
        StubWorkProcessSync();
        var process = new Mock<IExternalWorkProcessConfiguration>();
        process.Setup(p => p.Name).Returns("Agile");
        process.Setup(p => p.WorkTypes).Returns([]);
        var attempts = 0;
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetWorkProcess(It.IsAny<AzureDevOpsConnectionContext>(), processId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => ++attempts == 1 ? throw new InvalidOperationException("Azure DevOps dropped the connection.") : Result.Success(process.Object));
        var plan = (await _sut.GetSyncPlan(TestContext.Current.CancellationToken)).Value;
        var syncId = Guid.CreateVersion7();

        // Act
        var first = await _sut.PrepareWorkspaceForItemSync(plan[0], syncId, TestContext.Current.CancellationToken);
        var second = await _sut.PrepareWorkspaceForItemSync(plan[1], syncId, TestContext.Current.CancellationToken);

        // Assert
        // A throw must not leave the process marked synced, or the second project's items sync against a
        // process the engine does not hold.
        first.IsFailure.Should().BeTrue();
        first.Error.Should().Be(ErrorMessages.UnexpectedInRun);
        second.IsSuccess.Should().BeTrue(second.IsFailure ? second.Error : null);
        attempts.Should().Be(2);
    }

    [Fact]
    public async Task PrepareWorkspaceForItemSync_KeepsEverySetUpProjectsProcessInTheEngine_BeforeTheFirstWorkspacesItems()
    {
        // Arrange — Agile's project syncs first; Scrum's project comes later, and a paused project is on Basic.
        // An item that moved from Scrum or Basic resolves its history there during Agile's rebuild. Two more set-up
        // projects are on a process Wayd does not have yet and on one deactivated in Wayd.
        var descriptor = BuildDescriptor();
        _sut.Bind(descriptor);
        var (agile, scrum, basic, notInWayd, deactivated) = (Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());
        var paused = Workspace(basic, name: "Paused");
        paused.IntegrationState!.IsActive = false;
        var deactivatedProcess = Process(externalId: deactivated);
        deactivatedProcess.IntegrationState!.IsActive = false;
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<GetAzureDevOpsConnectionQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(BuildConnectionDetails(descriptor.ConnectionId,
                [Process(externalId: agile), Process(externalId: scrum), Process(externalId: basic), Process(externalId: notInWayd, isActive: false), deactivatedProcess],
                [Workspace(agile, name: "ProjectA"), Workspace(scrum, name: "ProjectB"), paused, Workspace(notInWayd, name: "NewProcess"), Workspace(deactivated, name: "Deactivated")]));
        StubWorkProcessSync();
        var plan = (await _sut.GetSyncPlan(TestContext.Current.CancellationToken)).Value;
        var syncId = Guid.CreateVersion7();

        // Act
        var first = await _sut.PrepareWorkspaceForItemSync(plan.Single(t => t.WorkspaceName == "ProjectA"), syncId, TestContext.Current.CancellationToken);
        var second = await _sut.PrepareWorkspaceForItemSync(plan.Single(t => t.WorkspaceName == "ProjectB"), syncId, TestContext.Current.CancellationToken);

        // Assert
        first.IsSuccess.Should().BeTrue(first.IsFailure ? first.Error : null);
        second.IsSuccess.Should().BeTrue(second.IsFailure ? second.Error : null);
        var service = _mocker.GetMock<IAzureDevOpsService>();
        foreach (var process in new[] { agile, scrum, basic })
            service.Verify(s => s.GetWorkProcess(It.IsAny<AzureDevOpsConnectionContext>(), process, It.IsAny<CancellationToken>()), Times.Once);
        service.Verify(s => s.GetWorkProcess(It.IsAny<AzureDevOpsConnectionContext>(), notInWayd, It.IsAny<CancellationToken>()), Times.Never,
            "a process Wayd does not have is set up by its own project");
        service.Verify(s => s.GetWorkProcess(It.IsAny<AzureDevOpsConnectionContext>(), deactivated, It.IsAny<CancellationToken>()), Times.Never,
            "a process deactivated in Wayd syncs nothing");
    }

    [Fact]
    public async Task PrepareWorkspaceForItemSync_WhenAnotherProjectsProcessFailsAhead_PreparesThisWorkspace_AndRetriesItLater()
    {
        // Arrange — Scrum fails when synced ahead of its project, then succeeds at its project's turn
        var descriptor = BuildDescriptor();
        _sut.Bind(descriptor);
        var (agile, scrum) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        var scrumProcess = new Mock<IExternalWorkProcessConfiguration>();
        scrumProcess.Setup(p => p.Name).Returns("Scrum");
        scrumProcess.Setup(p => p.WorkTypes).Returns([]);
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<GetAzureDevOpsConnectionQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(BuildConnectionDetails(descriptor.ConnectionId, [Process(externalId: agile), Process(externalId: scrum)],
                [Workspace(agile, name: "ProjectA"), Workspace(scrum, name: "ProjectB")]));
        StubWorkProcessSync();
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetWorkProcess(It.IsAny<AzureDevOpsConnectionContext>(), scrum, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(scrumProcess.Object));
        var scrumAttempts = 0;
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.Is<SyncExternalWorkProcessWorkflowsCommand>(c => c.WorkProcess == scrumProcess.Object), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => ++scrumAttempts == 1 ? Result.Failure("Unable to sync the workflow for Bug.") : Result.Success());
        var plan = (await _sut.GetSyncPlan(TestContext.Current.CancellationToken)).Value;
        var syncId = Guid.CreateVersion7();

        // Act
        var first = await _sut.PrepareWorkspaceForItemSync(plan.Single(t => t.WorkspaceName == "ProjectA"), syncId, TestContext.Current.CancellationToken);
        var second = await _sut.PrepareWorkspaceForItemSync(plan.Single(t => t.WorkspaceName == "ProjectB"), syncId, TestContext.Current.CancellationToken);

        // Assert
        first.IsSuccess.Should().BeTrue(first.IsFailure ? first.Error : null);
        second.IsSuccess.Should().BeTrue(second.IsFailure ? second.Error : null);
        scrumAttempts.Should().Be(2);
    }

    [Fact]
    public async Task PrepareWorkspaceForItemSync_WhenAnotherProjectsProcessThrowsAhead_PreparesThisWorkspace_SyncsTheRest_AndRetriesItLater()
    {
        // Arrange — Scrum throws when synced ahead of its project, then succeeds at its project's turn; Kanban
        // comes after Scrum in the set-up processes
        var descriptor = BuildDescriptor();
        _sut.Bind(descriptor);
        var (agile, scrum, kanban) = (Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<GetAzureDevOpsConnectionQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(BuildConnectionDetails(descriptor.ConnectionId, [Process(externalId: agile), Process(externalId: scrum), Process(externalId: kanban)],
                [Workspace(agile, name: "ProjectA"), Workspace(scrum, name: "ProjectB"), Workspace(kanban, name: "ProjectC")]));
        StubWorkProcessSync();
        var scrumProcess = new Mock<IExternalWorkProcessConfiguration>();
        scrumProcess.Setup(p => p.Name).Returns("Scrum");
        scrumProcess.Setup(p => p.WorkTypes).Returns([]);
        var scrumAttempts = 0;
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetWorkProcess(It.IsAny<AzureDevOpsConnectionContext>(), scrum, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => ++scrumAttempts == 1 ? throw new InvalidOperationException("Azure DevOps dropped the connection.") : Result.Success(scrumProcess.Object));
        var plan = (await _sut.GetSyncPlan(TestContext.Current.CancellationToken)).Value;
        var syncId = Guid.CreateVersion7();

        // Act
        var first = await _sut.PrepareWorkspaceForItemSync(plan.Single(t => t.WorkspaceName == "ProjectA"), syncId, TestContext.Current.CancellationToken);
        var second = await _sut.PrepareWorkspaceForItemSync(plan.Single(t => t.WorkspaceName == "ProjectB"), syncId, TestContext.Current.CancellationToken);

        // Assert
        first.IsSuccess.Should().BeTrue(first.IsFailure ? first.Error : null);
        second.IsSuccess.Should().BeTrue(second.IsFailure ? second.Error : null);
        scrumAttempts.Should().Be(2);
        _mocker.GetMock<IAzureDevOpsService>().Verify(
            s => s.GetWorkProcess(It.IsAny<AzureDevOpsConnectionContext>(), kanban, It.IsAny<CancellationToken>()), Times.Once,
            "the processes after the one that threw still sync ahead of their projects");
    }

    [Fact]
    public async Task PrepareWorkspaceForItemSync_WhenCancelledWhileSyncingAnotherProjectsProcess_StopsTheSync()
    {
        // Arrange
        var descriptor = BuildDescriptor();
        _sut.Bind(descriptor);
        var (agile, scrum) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<GetAzureDevOpsConnectionQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(BuildConnectionDetails(descriptor.ConnectionId, [Process(externalId: agile), Process(externalId: scrum)],
                [Workspace(agile, name: "ProjectA"), Workspace(scrum, name: "ProjectB")]));
        StubWorkProcessSync();
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetWorkProcess(It.IsAny<AzureDevOpsConnectionContext>(), scrum, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException());
        var plan = (await _sut.GetSyncPlan(TestContext.Current.CancellationToken)).Value;

        // Act
        var act = () => _sut.PrepareWorkspaceForItemSync(plan.Single(t => t.WorkspaceName == "ProjectA"), Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task PrepareWorkspaceForItemSync_SyncsTheProcessAgainInANewRun()
    {
        var descriptor = BuildDescriptor();
        _sut.Bind(descriptor);

        var processId = Guid.CreateVersion7();
        var details = BuildConnectionDetails(
            descriptor.ConnectionId,
            processes: [Process(externalId: processId)],
            workspaces: [Workspace(processId)]);

        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<GetAzureDevOpsConnectionQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(details);

        StubWorkProcessSync();

        var plan1 = await _sut.GetSyncPlan(CancellationToken.None);
        await _sut.PrepareWorkspaceForItemSync(plan1.Value.Single(), Guid.CreateVersion7(), CancellationToken.None);

        // Rebind for the next run, which has its own sync id.
        _sut.Bind(descriptor);
        var plan2 = await _sut.GetSyncPlan(CancellationToken.None);
        await _sut.PrepareWorkspaceForItemSync(plan2.Value.Single(), Guid.CreateVersion7(), CancellationToken.None);

        // Each run syncs the work process once.
        _mocker.GetMock<IAzureDevOpsService>()
            .Verify(s => s.GetWorkProcess(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task PrepareWorkspaceForItemSync_KeepsTheProcessWorkflowsInTheEngine_ThenAssignsTheWorkspace()
    {
        // Arrange
        var descriptor = BuildDescriptor();
        _sut.Bind(descriptor);

        var processId = Guid.CreateVersion7();
        var workspace = Workspace(processId);
        var details = BuildConnectionDetails(descriptor.ConnectionId, processes: [Process(externalId: processId)], workspaces: [workspace]);
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<GetAzureDevOpsConnectionQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(details);
        StubWorkProcessSync();

        var sequence = new List<string>();
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<UpdateExternalWorkProcessCommand>(), It.IsAny<CancellationToken>()))
            .Callback(() => sequence.Add(nameof(UpdateExternalWorkProcessCommand)))
            .ReturnsAsync(Result.Success());
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<SyncExternalWorkProcessWorkflowsCommand>(), It.IsAny<CancellationToken>()))
            .Callback(() => sequence.Add(nameof(SyncExternalWorkProcessWorkflowsCommand)))
            .ReturnsAsync(Result.Success());
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<ChangeExternalWorkspaceWorkProcessCommand>(), It.IsAny<CancellationToken>()))
            .Callback(() => sequence.Add(nameof(ChangeExternalWorkspaceWorkProcessCommand)))
            .ReturnsAsync(Result.Success());
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.Is<SyncExternalWorkspaceWorkflowAssignmentCommand>(c => c.WorkspaceId == workspace.IntegrationState!.InternalId), It.IsAny<CancellationToken>()))
            .Callback(() => sequence.Add(nameof(SyncExternalWorkspaceWorkflowAssignmentCommand)))
            .ReturnsAsync(Result.Success());

        var plan = await _sut.GetSyncPlan(CancellationToken.None);

        // Act
        var result = await _sut.PrepareWorkspaceForItemSync(plan.Value.Single(), Guid.CreateVersion7(), CancellationToken.None);

        // Assert
        // The scheme must exist before the workspace is pointed at it, and the workspace must be on its new
        // process before it is assigned that process's scheme.
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        sequence.Should().Equal(
            nameof(UpdateExternalWorkProcessCommand),
            nameof(SyncExternalWorkProcessWorkflowsCommand),
            nameof(ChangeExternalWorkspaceWorkProcessCommand),
            nameof(SyncExternalWorkspaceWorkflowAssignmentCommand));
    }

    [Fact]
    public async Task PrepareWorkspaceForItemSync_WhenTheEngineRefusesTheProcessWorkflows_FailsTheWorkspace()
    {
        // Arrange
        var descriptor = BuildDescriptor();
        _sut.Bind(descriptor);

        var processId = Guid.CreateVersion7();
        var details = BuildConnectionDetails(descriptor.ConnectionId, processes: [Process(externalId: processId)], workspaces: [Workspace(processId)]);
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<GetAzureDevOpsConnectionQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(details);
        StubWorkProcessSync();
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<SyncExternalWorkProcessWorkflowsCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure("Unable to sync the record type for Bug: A record type named 'Bug' already exists."));

        var plan = await _sut.GetSyncPlan(TestContext.Current.CancellationToken);

        // Act
        var result = await _sut.PrepareWorkspaceForItemSync(plan.Value.Single(), Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        // Work items take their statuses from the engine's copy, so none could sync without it.
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("A record type named 'Bug' already exists.");
        _mocker.GetMock<IDispatcher>()
            .Verify(s => s.Send(It.IsAny<SyncExternalWorkspaceWorkflowAssignmentCommand>(), It.IsAny<CancellationToken>()), Times.Never);
        _mocker.GetMock<IDispatcher>()
            .Verify(s => s.Send(It.IsAny<UpdateExternalWorkspaceCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task PrepareWorkspaceForItemSync_WhenTheWorkspaceCannotBeAssignedItsScheme_FailsTheWorkspace()
    {
        // Arrange
        var descriptor = BuildDescriptor();
        _sut.Bind(descriptor);

        var processId = Guid.CreateVersion7();
        var details = BuildConnectionDetails(descriptor.ConnectionId, processes: [Process(externalId: processId)], workspaces: [Workspace(processId)]);
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<GetAzureDevOpsConnectionQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(details);
        StubWorkProcessSync();
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<SyncExternalWorkspaceWorkflowAssignmentCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure("Only a published workflow can be assigned."));

        var plan = await _sut.GetSyncPlan(TestContext.Current.CancellationToken);

        // Act
        var result = await _sut.PrepareWorkspaceForItemSync(plan.Value.Single(), Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Only a published workflow can be assigned.");
        _mocker.GetMock<IDispatcher>()
            .Verify(s => s.Send(It.IsAny<UpdateExternalWorkspaceCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task PrepareWorkspaceForItemSync_WhenTheProcessIsLinkedFromAnotherConnection_SyncsIt()
    {
        // Arrange
        var descriptor = BuildDescriptor();
        _sut.Bind(descriptor);

        var processId = Guid.CreateVersion7();
        var details = BuildConnectionDetails(
            descriptor.ConnectionId,
            processes: [Process(externalId: processId, isActive: false)],
            workspaces: [Workspace(processId)]);
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<GetAzureDevOpsConnectionQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(details);
        _mocker.GetMock<IAzureDevOpsInitManager>()
            .Setup(m => m.EnsureWorkProcessIntegration(descriptor.ConnectionId, processId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new WorkProcessIntegration(Guid.CreateVersion7(), ReadFromSource: false)));
        StubWorkProcessSync();

        var plan = await _sut.GetSyncPlan(CancellationToken.None);

        // Act
        var result = await _sut.PrepareWorkspaceForItemSync(plan.Value.Single(), Guid.CreateVersion7(), CancellationToken.None);

        // Assert
        // Linking the process read nothing from Azure DevOps, so it is synced, engine copy included.
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        _mocker.GetMock<IAzureDevOpsService>()
            .Verify(s => s.GetWorkProcess(It.IsAny<AzureDevOpsConnectionContext>(), processId, It.IsAny<CancellationToken>()), Times.Once);
        _mocker.GetMock<IDispatcher>()
            .Verify(s => s.Send(It.IsAny<SyncExternalWorkProcessWorkflowsCommand>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task PrepareWorkspaceForItemSync_WhenProcessNotSetUp_SetsItUpOnceAndAssignsTheWorkspace()
    {
        // Arrange
        var descriptor = BuildDescriptor();
        _sut.Bind(descriptor);

        var processId = Guid.CreateVersion7();
        var processInternalId = Guid.CreateVersion7();
        var workspaceA = Workspace(processId, name: "ProjectA");
        var workspaceB = Workspace(processId, name: "ProjectB");
        var details = BuildConnectionDetails(
            descriptor.ConnectionId,
            processes: [Process(externalId: processId, isActive: false)],
            workspaces: [workspaceA, workspaceB]);

        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<GetAzureDevOpsConnectionQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(details);
        _mocker.GetMock<IAzureDevOpsInitManager>()
            .Setup(m => m.EnsureWorkProcessIntegration(descriptor.ConnectionId, processId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new WorkProcessIntegration(processInternalId, ReadFromSource: true)));
        StubWorkProcessSync();

        var plan = await _sut.GetSyncPlan(CancellationToken.None);

        // Act
        var syncId = Guid.CreateVersion7();
        var results = new List<Result>();
        foreach (var target in plan.Value)
            results.Add(await _sut.PrepareWorkspaceForItemSync(target, syncId, CancellationToken.None));

        // Assert
        results.Should().NotBeEmpty().And.OnlyContain(r => r.IsSuccess);
        _mocker.GetMock<IAzureDevOpsInitManager>()
            .Verify(m => m.EnsureWorkProcessIntegration(descriptor.ConnectionId, processId, It.IsAny<CancellationToken>()), Times.Once);
        // Setting the process up just read it, so the run does not sync it again.
        _mocker.GetMock<IAzureDevOpsService>()
            .Verify(s => s.GetWorkProcess(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        _mocker.GetMock<IDispatcher>()
            .Verify(s => s.Send(It.Is<ChangeExternalWorkspaceWorkProcessCommand>(c =>
                c.WorkspaceId == workspaceA.IntegrationState!.InternalId && c.NewWorkProcessExternalId == processId), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task PrepareWorkspaceForItemSync_WhenProcessCannotBeSetUp_FailsWithTheProjectName()
    {
        // Arrange
        var descriptor = BuildDescriptor();
        _sut.Bind(descriptor);

        var processId = Guid.CreateVersion7();
        var details = BuildConnectionDetails(
            descriptor.ConnectionId,
            processes: [Process(externalId: processId, isActive: false)],
            workspaces: [Workspace(processId, name: "ProjectA")]);

        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<GetAzureDevOpsConnectionQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(details);
        _mocker.GetMock<IAzureDevOpsInitManager>()
            .Setup(m => m.EnsureWorkProcessIntegration(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<WorkProcessIntegration>("The work process Agile is deactivated in Wayd."));

        var plan = await _sut.GetSyncPlan(CancellationToken.None);

        // Act
        var result = await _sut.PrepareWorkspaceForItemSync(plan.Value.Single(), Guid.CreateVersion7(), CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("ProjectA").And.Contain("deactivated");
        _mocker.GetMock<IAzureDevOpsService>()
            .Verify(s => s.GetWorkProcess(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task PrepareWorkspaceForItemSync_WhenProjectHasNoProcess_Fails()
    {
        // Arrange
        var descriptor = BuildDescriptor();
        _sut.Bind(descriptor);

        var details = BuildConnectionDetails(
            descriptor.ConnectionId,
            processes: [],
            workspaces: [Workspace(Guid.Empty, name: "ProjectA")]);

        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<GetAzureDevOpsConnectionQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(details);

        var plan = await _sut.GetSyncPlan(CancellationToken.None);

        // Act
        var result = await _sut.PrepareWorkspaceForItemSync(plan.Value.Single(), Guid.CreateVersion7(), CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("no work process for project ProjectA");
        _mocker.GetMock<IAzureDevOpsInitManager>()
            .Verify(m => m.EnsureWorkProcessIntegration(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // -------- SyncWorkItems: SyncType branching --------

    [Fact]
    public async Task SyncWorkItems_Differential_CallsGetParentLinkChanges()
    {
        var descriptor = BuildDescriptor();
        _sut.Bind(descriptor);
        StubWorkItemSubSteps();

        var target = new WorkspaceSyncTarget(
            Guid.CreateVersion7(), Guid.CreateVersion7(), "Project", "key", WorkItemSyncFilters.Empty);

        var result = await _sut.SyncWorkItems(target, SyncType.Differential, Guid.CreateVersion7(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _mocker.GetMock<IAzureDevOpsService>()
            .Verify(s => s.GetParentLinkChanges(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<string[]>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SyncWorkItems_Full_SkipsGetParentLinkChanges()
    {
        var descriptor = BuildDescriptor();
        _sut.Bind(descriptor);
        StubWorkItemSubSteps();

        var target = new WorkspaceSyncTarget(
            Guid.CreateVersion7(), Guid.CreateVersion7(), "Project", "key", WorkItemSyncFilters.Empty);

        var result = await _sut.SyncWorkItems(target, SyncType.Full, Guid.CreateVersion7(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _mocker.GetMock<IAzureDevOpsService>()
            .Verify(s => s.GetParentLinkChanges(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<string[]>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SyncWorkItems_Full_SkipsTheTypeChangeQuery()
    {
        // Arrange
        _sut.Bind(BuildDescriptor());
        StubWorkItemSubSteps();
        var target = new WorkspaceSyncTarget(Guid.CreateVersion7(), Guid.CreateVersion7(), "Project", "key", WorkItemSyncFilters.Empty);

        // Act
        var result = await _sut.SyncWorkItems(target, SyncType.Full, Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _mocker.GetMock<IAzureDevOpsService>()
            .Verify(s => s.GetDeletedWorkItemIds(It.IsAny<AzureDevOpsConnectionContext>(), "Project", null, It.IsAny<string[]>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SyncWorkItems_Differential_QueriesTypeChangesSinceTheWatermark()
    {
        // Arrange
        _sut.Bind(BuildDescriptor());
        StubWorkItemSubSteps();
        var watermark = Instant.FromUtc(2026, 10, 1, 8, 30);
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<GetWorkItemsSyncWatermarkQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<Instant?>(watermark));
        var target = new WorkspaceSyncTarget(Guid.CreateVersion7(), Guid.CreateVersion7(), "Project", "key", WorkItemSyncFilters.Empty);

        // Act
        var result = await _sut.SyncWorkItems(target, SyncType.Differential, Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _mocker.GetMock<IAzureDevOpsService>()
            .Verify(s => s.GetDeletedWorkItemIds(It.IsAny<AzureDevOpsConnectionContext>(), "Project", watermark.ToDateTimeUtc(), It.IsAny<string[]>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SyncWorkItems_WhenTheWorkProcessHasNoWorkTypes_FailsWithoutQueryingAzureDevOps()
    {
        // Arrange — an empty type filter would read every work item in the project
        _sut.Bind(BuildDescriptor());
        StubWorkItemSubSteps();
        StubWorkspaceWorkTypes();
        var target = new WorkspaceSyncTarget(Guid.CreateVersion7(), Guid.CreateVersion7(), "Project", "key", WorkItemSyncFilters.Empty);

        // Act
        var result = await _sut.SyncWorkItems(target, SyncType.Full, Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("no work types");
        _mocker.GetMock<IAzureDevOpsService>()
            .Verify(s => s.GetWorkItems(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<string[]>(), It.IsAny<Dictionary<Guid, Guid?>>(), It.IsAny<CancellationToken>()), Times.Never);
        _mocker.GetMock<IAzureDevOpsService>()
            .Verify(s => s.GetDeletedWorkItemIds(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<string>(), It.IsAny<DateTime?>(), It.IsAny<string[]>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SyncWorkItems_AsksAzureDevOpsForTheWorkspacesWorkTypesInEveryQuery()
    {
        // Arrange
        _sut.Bind(BuildDescriptor());
        StubWorkItemSubSteps();
        StubWorkspaceWorkTypes("User Story", "Bug");
        var target = new WorkspaceSyncTarget(Guid.CreateVersion7(), Guid.CreateVersion7(), "Project", "key", WorkItemSyncFilters.Empty);
        string[] names = ["User Story", "Bug"];

        // Act
        var result = await _sut.SyncWorkItems(target, SyncType.Differential, Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var azureDevOps = _mocker.GetMock<IAzureDevOpsService>();
        azureDevOps.Verify(s => s.GetWorkItems(It.IsAny<AzureDevOpsConnectionContext>(), "Project", It.IsAny<DateTime>(), names, It.IsAny<Dictionary<Guid, Guid?>>(), It.IsAny<CancellationToken>()), Times.Once);
        azureDevOps.Verify(s => s.GetParentLinkChanges(It.IsAny<AzureDevOpsConnectionContext>(), "Project", It.IsAny<DateTime>(), names, It.IsAny<CancellationToken>()), Times.Once);
        azureDevOps.Verify(s => s.GetDependencyLinkChanges(It.IsAny<AzureDevOpsConnectionContext>(), "Project", It.IsAny<DateTime>(), names, It.IsAny<CancellationToken>()), Times.Once);
        azureDevOps.Verify(s => s.GetDeletedWorkItemIds(It.IsAny<AzureDevOpsConnectionContext>(), "Project", It.IsAny<DateTime?>(), names, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SyncWorkItems_ReadsTheWorkTypesAfresh_RatherThanFromTheHistoryCache()
    {
        // Arrange — preparing a workspace can move it to another process after its history cached the old types
        _sut.Bind(BuildDescriptor());
        StubWorkItemSubSteps();
        StubWorkspaceWorkTypes("User Story");
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetWorkItemRevisions(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new AzureDevOpsWorkItemRevisionsBatch([], null, true)));
        var target = new WorkspaceSyncTarget(Guid.CreateVersion7(), Guid.CreateVersion7(), "Project", "key", WorkItemSyncFilters.Empty);

        // Act
        await _sut.GetWorkItemHistory(target, null, TestContext.Current.CancellationToken);
        await _sut.SyncWorkItems(target, SyncType.Full, Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        _mocker.GetMock<IDispatcher>()
            .Verify(s => s.Send(It.IsAny<GetWorkspaceWorkTypesQuery>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    // -------- SyncWorkItems: partial-failure semantics --------

    [Fact]
    public async Task SyncWorkItems_SubStepFailure_ReturnsSuccessWithPartialFailureFlag()
    {
        var descriptor = BuildDescriptor();
        _sut.Bind(descriptor);
        StubWorkItemSubSteps();

        // Override only the deletes call to fail.
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetDeletedWorkItemIds(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<string>(), It.IsAny<DateTime?>(), It.IsAny<string[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<int[]>("AzDO returned 500"));

        var target = new WorkspaceSyncTarget(
            Guid.CreateVersion7(), Guid.CreateVersion7(), "Project", "key", WorkItemSyncFilters.Empty);

        var result = await _sut.SyncWorkItems(target, SyncType.Differential, Guid.CreateVersion7(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.HadPartialFailure.Should().BeTrue();
        result.Value.PartialFailureMessage.Should().Contain("deleted").And.Contain("AzDO returned 500");
    }

    /// <summary>
    /// Stubs the item steps to read items changed at <paramref name="changes"/> from a query run at
    /// <paramref name="asOf"/>, and save all but those reaching back to <paramref name="oldestNotSaved"/>.
    /// </summary>
    private void StubItemsRead(Instant[] changes, Instant? asOf = null, Instant? oldestNotSaved = null)
    {
        StubWorkItemSubSteps();

        var items = changes.Select(c => Mock.Of<IExternalWorkItem>(w => w.LastModified == c)).ToList();
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetWorkItems(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<string[]>(), It.IsAny<Dictionary<Guid, Guid?>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new ExternalWorkItemsRead(items.Count, asOf, Batches(items))));
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<GetIterationMappingsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<string, Guid>());
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<SyncExternalWorkItemsCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new ExternalWorkItemsSynced(items.Count, changes.Length > 0 ? changes.Max() : null, oldestNotSaved)));
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<RecordWorkItemsSyncedCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());
    }

    [Theory]
    [InlineData(SyncType.Differential)]
    [InlineData(SyncType.Full)]
    public async Task SyncWorkItems_WhenEveryStepSucceeds_RecordsWhenTheQueryRan(SyncType syncType)
    {
        // Arrange
        _sut.Bind(BuildDescriptor());
        var queryRan = Instant.FromUtc(2026, 11, 2, 14, 0);
        StubItemsRead([queryRan.Minus(Duration.FromDays(3)), queryRan.Plus(Duration.FromMinutes(2))], asOf: queryRan);
        var target = new WorkspaceSyncTarget(Guid.CreateVersion7(), Guid.CreateVersion7(), "Project", "key", WorkItemSyncFilters.Empty);

        // Act
        var result = await _sut.SyncWorkItems(target, syncType, Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _mocker.GetMock<IDispatcher>().Verify(d => d.Send(
            It.Is<RecordWorkItemsSyncedCommand>(c => c.WorkspaceId == target.InternalWorkspaceId && c.SyncedThrough == queryRan),
            It.IsAny<CancellationToken>()), Times.Once,
            "an item fetched after the query can carry a change later than one the query missed");
    }

    [Fact]
    public async Task SyncWorkItems_WhenNoItemsChanged_RecordsWhenTheQueryRan()
    {
        // Arrange
        _sut.Bind(BuildDescriptor());
        var queryRan = Instant.FromUtc(2026, 11, 2, 14, 0);
        StubItemsRead([], asOf: queryRan);
        var target = new WorkspaceSyncTarget(Guid.CreateVersion7(), Guid.CreateVersion7(), "Project", "key", WorkItemSyncFilters.Empty);

        // Act
        await _sut.SyncWorkItems(target, SyncType.Differential, Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        _mocker.GetMock<IDispatcher>().Verify(d => d.Send(
            It.Is<RecordWorkItemsSyncedCommand>(c => c.SyncedThrough == queryRan), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SyncWorkItems_WhenAnItemWasNotSaved_RecordsJustBeforeIt()
    {
        // Arrange
        _sut.Bind(BuildDescriptor());
        var queryRan = Instant.FromUtc(2026, 11, 2, 14, 0);
        var notSaved = queryRan.Minus(Duration.FromHours(2));
        StubItemsRead([notSaved, queryRan.Minus(Duration.FromHours(1))], asOf: queryRan, oldestNotSaved: notSaved);
        var target = new WorkspaceSyncTarget(Guid.CreateVersion7(), Guid.CreateVersion7(), "Project", "key", WorkItemSyncFilters.Empty);

        // Act
        await _sut.SyncWorkItems(target, SyncType.Differential, Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        _mocker.GetMock<IDispatcher>().Verify(d => d.Send(
            It.Is<RecordWorkItemsSyncedCommand>(c => c.SyncedThrough < notSaved && c.SyncedThrough > notSaved.Minus(Duration.FromMilliseconds(1))),
            It.IsAny<CancellationToken>()), Times.Once,
            "the next sync must read the unsaved item again");
    }

    [Theory]
    [InlineData(SyncType.Differential)]
    [InlineData(SyncType.Full)]
    public async Task SyncWorkItems_WhenAzureDevOpsDoesNotSayWhenTheQueryRan_RecordsTheNewestChangeRead(SyncType syncType)
    {
        // Arrange
        _sut.Bind(BuildDescriptor());
        var newest = Instant.FromUtc(2026, 11, 2, 14, 5);
        StubItemsRead([newest.Minus(Duration.FromDays(3)), newest, newest.Minus(Duration.FromHours(1))]);
        var target = new WorkspaceSyncTarget(Guid.CreateVersion7(), Guid.CreateVersion7(), "Project", "key", WorkItemSyncFilters.Empty);

        // Act
        var result = await _sut.SyncWorkItems(target, syncType, Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _mocker.GetMock<IDispatcher>().Verify(d => d.Send(
            It.Is<RecordWorkItemsSyncedCommand>(c => c.WorkspaceId == target.InternalWorkspaceId && c.SyncedThrough == newest),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SyncWorkItems_WhenAStepFails_RecordsNothing()
    {
        // Arrange
        _sut.Bind(BuildDescriptor());
        StubItemsRead([Instant.FromUtc(2026, 11, 2, 14, 5)]);
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetDependencyLinkChanges(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<string[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<List<IExternalWorkItemLink>>("AzDO returned 500"));
        var target = new WorkspaceSyncTarget(Guid.CreateVersion7(), Guid.CreateVersion7(), "Project", "key", WorkItemSyncFilters.Empty);

        // Act
        var result = await _sut.SyncWorkItems(target, SyncType.Differential, Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        result.Value.HadPartialFailure.Should().BeTrue();
        _mocker.GetMock<IDispatcher>().Verify(d => d.Send(It.IsAny<RecordWorkItemsSyncedCommand>(), It.IsAny<CancellationToken>()), Times.Never,
            "the dependency links changed since the same point would be skipped by a sync reading after a later one");
    }

    [Fact]
    public async Task SyncWorkItems_WhenTheItemsFailToSave_RecordsNothing()
    {
        // Arrange
        _sut.Bind(BuildDescriptor());
        StubItemsRead([Instant.FromUtc(2026, 11, 2, 14, 5)]);
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<SyncExternalWorkItemsCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<ExternalWorkItemsSynced>("save failed"));
        var target = new WorkspaceSyncTarget(Guid.CreateVersion7(), Guid.CreateVersion7(), "Project", "key", WorkItemSyncFilters.Empty);

        // Act
        var result = await _sut.SyncWorkItems(target, SyncType.Differential, Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        result.Value.HadPartialFailure.Should().BeTrue();
        _mocker.GetMock<IDispatcher>().Verify(d => d.Send(It.IsAny<RecordWorkItemsSyncedCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SyncWorkItems_WhenNoItemsChangedAndAzureDevOpsDoesNotSayWhenTheQueryRan_RecordsNothing()
    {
        // Arrange
        _sut.Bind(BuildDescriptor());
        StubItemsRead([]);
        var target = new WorkspaceSyncTarget(Guid.CreateVersion7(), Guid.CreateVersion7(), "Project", "key", WorkItemSyncFilters.Empty);

        // Act
        var result = await _sut.SyncWorkItems(target, SyncType.Differential, Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _mocker.GetMock<IDispatcher>().Verify(d => d.Send(It.IsAny<RecordWorkItemsSyncedCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    public static TheoryData<string> RecordingFailures => ["returns a failure", "throws"];

    [Theory]
    [MemberData(nameof(RecordingFailures))]
    public async Task SyncWorkItems_WhenRecordingFails_LeavesTheSyncSuccessful(string failure)
    {
        // Arrange
        _sut.Bind(BuildDescriptor());
        StubItemsRead([Instant.FromUtc(2026, 11, 2, 14, 5)]);
        var record = _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<RecordWorkItemsSyncedCommand>(), It.IsAny<CancellationToken>()));
        if (failure == "throws")
            record.ThrowsAsync(new InvalidOperationException("database unavailable"));
        else
            record.ReturnsAsync(Result.Failure("workspace not found"));
        var target = new WorkspaceSyncTarget(Guid.CreateVersion7(), Guid.CreateVersion7(), "Project", "key", WorkItemSyncFilters.Empty);

        // Act
        var result = await _sut.SyncWorkItems(target, SyncType.Differential, Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.HadPartialFailure.Should().BeFalse("the items are synced, and the next sync reads again from the point already recorded");
        result.Value.WorkItemsProcessed.Should().Be(1);
    }

    [Fact]
    public async Task SyncWorkItems_Differential_WhenTheWatermarkCannotBeRead_FailsWithoutQueryingAzureDevOps()
    {
        // Arrange
        _sut.Bind(BuildDescriptor());
        StubItemsRead([]);
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<GetWorkItemsSyncWatermarkQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<Instant?>("unavailable"));
        var target = new WorkspaceSyncTarget(Guid.CreateVersion7(), Guid.CreateVersion7(), "Project", "key", WorkItemSyncFilters.Empty);

        // Act
        var result = await _sut.SyncWorkItems(target, SyncType.Differential, Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        _mocker.GetMock<IAzureDevOpsService>().Verify(s => s.GetWorkItems(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<string>(),
            It.IsAny<DateTime>(), It.IsAny<string[]>(), It.IsAny<Dictionary<Guid, Guid?>>(), It.IsAny<CancellationToken>()), Times.Never,
            "reading from the start would also ask for every item ever retyped out of the synced set");
        _mocker.GetMock<IAzureDevOpsService>().Verify(s => s.GetDeletedWorkItemIds(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<string>(),
            It.IsAny<DateTime?>(), It.IsAny<string[]>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SyncWorkItems_WhenAStepThrows_DegradesTheWorkspaceAndRunsTheRest()
    {
        // Arrange
        _sut.Bind(BuildDescriptor());
        StubWorkItemSubSteps();
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetDependencyLinkChanges(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<string[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new List<IExternalWorkItemLink> { Mock.Of<IExternalWorkItemLink>() }));
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<SyncExternalWorkItemDependencyChangesCommand>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("dependency save failed"));
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetDeletedWorkItemIds(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<string>(), It.IsAny<DateTime?>(), It.IsAny<string[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new[] { 1, 2 }));
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<DeleteExternalWorkItemsCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(2));
        var target = new WorkspaceSyncTarget(
            Guid.CreateVersion7(), Guid.CreateVersion7(), "Project", "key", WorkItemSyncFilters.Empty);

        // Act
        var result = await _sut.SyncWorkItems(target, SyncType.Differential, Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.HadPartialFailure.Should().BeTrue();
        result.Value.PartialFailureMessage.Should().Contain("deps-sync");
        result.Value.DependencyLinkChangesProcessed.Should().Be(0);
        result.Value.DeletedWorkItemsProcessed.Should().Be(2, "the steps after the one that threw still run");
    }

    [Fact]
    public async Task SyncWorkItems_WhenCancelled_StopsTheSync()
    {
        // Arrange
        _sut.Bind(BuildDescriptor());
        StubWorkItemSubSteps();
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetDependencyLinkChanges(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<string[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new List<IExternalWorkItemLink> { Mock.Of<IExternalWorkItemLink>() }));
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<SyncExternalWorkItemDependencyChangesCommand>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException());
        var target = new WorkspaceSyncTarget(
            Guid.CreateVersion7(), Guid.CreateVersion7(), "Project", "key", WorkItemSyncFilters.Empty);

        // Act
        var act = () => _sut.SyncWorkItems(target, SyncType.Differential, Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
        _mocker.GetMock<IAzureDevOpsService>().Verify(
            s => s.GetDeletedWorkItemIds(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<string>(), It.IsAny<DateTime?>(), It.IsAny<string[]>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task SyncWorkItems_WhenTheDeleteStepThrows_DegradesTheWorkspace()
    {
        // Arrange
        _sut.Bind(BuildDescriptor());
        StubWorkItemSubSteps();
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetDeletedWorkItemIds(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<string>(), It.IsAny<DateTime?>(), It.IsAny<string[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new[] { 1, 2 }));
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<DeleteExternalWorkItemsCommand>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("delete failed"));
        var target = new WorkspaceSyncTarget(
            Guid.CreateVersion7(), Guid.CreateVersion7(), "Project", "key", WorkItemSyncFilters.Empty);

        // Act
        var result = await _sut.SyncWorkItems(target, SyncType.Differential, Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.HadPartialFailure.Should().BeTrue();
        result.Value.PartialFailureMessage.Should().Contain("deleted-sync");
        result.Value.DeletedWorkItemsProcessed.Should().Be(0);
    }

    [Fact]
    public async Task SyncWorkItems_AllSubStepsSucceed_ReturnsAggregatedCounters()
    {
        var descriptor = BuildDescriptor();
        _sut.Bind(descriptor);

        StubWorkspaceWorkTypes("User Story");
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<GetWorkItemsSyncWatermarkQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success<Instant?>(null));

        var threeItems = new List<IExternalWorkItem>
        {
            Mock.Of<IExternalWorkItem>(), Mock.Of<IExternalWorkItem>(), Mock.Of<IExternalWorkItem>()
        };
        var twoParentChanges = new List<IExternalWorkItemLink>
        {
            Mock.Of<IExternalWorkItemLink>(), Mock.Of<IExternalWorkItemLink>()
        };
        var oneDepChange = new List<IExternalWorkItemLink> { Mock.Of<IExternalWorkItemLink>() };

        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetWorkItems(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<string[]>(), It.IsAny<Dictionary<Guid, Guid?>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new ExternalWorkItemsRead(threeItems.Count, null, Batches(threeItems))));
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetParentLinkChanges(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<string[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(twoParentChanges));
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetDependencyLinkChanges(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<string[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(oneDepChange));
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetDeletedWorkItemIds(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<string>(), It.IsAny<DateTime?>(), It.IsAny<string[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new[] { 1, 2, 3, 4 }));

        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<GetIterationMappingsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<string, Guid>());
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<SyncExternalWorkItemsCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new ExternalWorkItemsSynced(threeItems.Count, null, null)));
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<SyncExternalWorkItemParentChangesCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<SyncExternalWorkItemDependencyChangesCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success());
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<DeleteExternalWorkItemsCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(4));

        var target = new WorkspaceSyncTarget(
            Guid.CreateVersion7(), Guid.CreateVersion7(), "Project", "key", WorkItemSyncFilters.Empty);

        var result = await _sut.SyncWorkItems(target, SyncType.Differential, Guid.CreateVersion7(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.WorkItemsProcessed.Should().Be(3);
        result.Value.ParentLinkChangesProcessed.Should().Be(2);
        result.Value.DependencyLinkChangesProcessed.Should().Be(1);
        result.Value.DeletedWorkItemsProcessed.Should().Be(4);
        result.Value.HadPartialFailure.Should().BeFalse();
        result.Value.PartialFailureMessage.Should().BeNull();
    }

    /// <summary>
    /// Plans a connection with a synced project, a paused one and one not set up, and returns the
    /// set-up projects' Wayd workspace ids.
    /// </summary>
    private async Task<(Guid Synced, Guid Paused)> PlanThreeProjects(SyncableConnectionDescriptor? descriptor = null)
    {
        descriptor ??= BuildDescriptor();
        _sut.Bind(descriptor);
        var processId = Guid.CreateVersion7();
        var syncedId = Guid.CreateVersion7();
        var pausedId = Guid.CreateVersion7();
        var paused = Workspace(processId, internalId: pausedId, name: "Paused");
        paused.IntegrationState!.IsActive = false;
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.Is<GetAzureDevOpsConnectionQuery>(q => q.ConnectionId == descriptor.ConnectionId), It.IsAny<CancellationToken>()))
            .ReturnsAsync(BuildConnectionDetails(descriptor.ConnectionId,
                processes: [Process(externalId: processId)],
                workspaces: [Workspace(processId, internalId: syncedId, name: "Synced"), paused, Workspace(processId, name: "Not set up", isActive: false)]));
        (await _sut.GetSyncPlan(TestContext.Current.CancellationToken)).IsSuccess.Should().BeTrue();
        return (syncedId, pausedId);
    }

    private void StubHeldWorkItems(params int[] externalIds) =>
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<GetExternalWorkItemIdsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(externalIds));

    private void StubChangedOutside(params int[] externalIds) =>
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetIdsOfWorkItemsChangedOutsideProjects(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<string[]>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(externalIds));

    private void StubDelete(Result<int> result) =>
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<DeleteExternalWorkItemsCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(result);

    private void StubProjectCheck(int[] outsideProjects, int[] notReturned) =>
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.CheckWorkItemProjects(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<int[]>(), It.IsAny<string[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new AzureDevOpsWorkItemProjectCheck(outsideProjects, notReturned)));

    /// <summary>
    /// Syncs the workspace's work items, with Azure DevOps finding <paramref name="itemsReturned"/> of them, and refusing a
    /// batch part way through when <paramref name="readPartWay"/>.
    /// </summary>
    private async Task ReadWorkspace(Guid workspaceId, SyncType syncType, int itemsReturned, bool readPartWay = false)
    {
        StubWorkItemSubSteps();
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetWorkItems(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<string[]>(), It.IsAny<Dictionary<Guid, Guid?>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new ExternalWorkItemsRead(itemsReturned, null, Batches())));
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<GetIterationMappingsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<string, Guid>());
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<SyncExternalWorkItemsCommand>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(readPartWay ? Result.Failure<ExternalWorkItemsSynced>("Azure DevOps refused a batch") : Result.Success(new ExternalWorkItemsSynced(itemsReturned, null, null)));

        var target = new WorkspaceSyncTarget(Guid.CreateVersion7(), workspaceId, "Synced", "key", WorkItemSyncFilters.Empty);
        var result = await _sut.SyncWorkItems(target, syncType, Guid.CreateVersion7(), TestContext.Current.CancellationToken);
        if (!readPartWay)
            result.IsSuccess.Should().BeTrue();
    }

    /// <summary>The items as Azure DevOps returns them, in one batch; none at all when there are no items.</summary>
    private static IAsyncEnumerable<IReadOnlyList<IExternalWorkItem>> Batches(List<IExternalWorkItem>? items = null) =>
        (items is { Count: > 0 } ? new IReadOnlyList<IExternalWorkItem>[] { items } : []).ToAsyncEnumerable();

    private static readonly Instant _changedSince = Instant.FromUtc(2026, 10, 31, 9, 0);

    [Fact]
    public async Task SyncWorkItems_DeletesFromEverySetUpWorkspace()
    {
        // Arrange — a deleted item may still sit in the workspace of a project it left, paused or not
        var (syncedId, pausedId) = await PlanThreeProjects();
        StubWorkItemSubSteps();
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetDeletedWorkItemIds(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<string>(), It.IsAny<DateTime?>(), It.IsAny<string[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new[] { 5 }));
        StubDelete(Result.Success(1));
        var target = new WorkspaceSyncTarget(Guid.CreateVersion7(), syncedId, "Synced", "key", WorkItemSyncFilters.Empty);

        // Act
        var result = await _sut.SyncWorkItems(target, SyncType.Differential, Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.DeletedWorkItemsProcessed.Should().Be(1);
        _mocker.GetMock<IDispatcher>()
            .Verify(s => s.Send(It.Is<DeleteExternalWorkItemsCommand>(c =>
                c.WorkspaceIds.Count == 2 && c.WorkspaceIds.Contains(syncedId) && c.WorkspaceIds.Contains(pausedId)
                && c.WorkItemIds.SequenceEqual(new[] { 5 })), It.IsAny<CancellationToken>()), Times.Once);
    }

    // -------- RemoveWorkItemsMovedOut --------

    [Fact]
    public async Task RemoveWorkItemsMovedOut_WithAWindow_DeletesTheHeldItemsChangedOutsideEverySetUpProject()
    {
        // Arrange — item 8 changed outside the set-up projects but Wayd never held it
        var (syncedId, pausedId) = await PlanThreeProjects();
        StubHeldWorkItems(7, 9, 100);
        StubChangedOutside(7, 8, 9);
        StubDelete(Result.Success(2));

        // Act
        var result = await _sut.RemoveWorkItemsMovedOut(_changedSince, Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(2);
        _mocker.GetMock<IAzureDevOpsService>()
            .Verify(s => s.GetIdsOfWorkItemsChangedOutsideProjects(It.IsAny<AzureDevOpsConnectionContext>(),
                It.Is<string[]>(n => n.Length == 2 && n.Contains("Synced") && n.Contains("Paused")),
                _changedSince.ToDateTimeUtc(), It.IsAny<CancellationToken>()), Times.Once);
        _mocker.GetMock<IDispatcher>()
            .Verify(s => s.Send(It.Is<DeleteExternalWorkItemsCommand>(c =>
                c.WorkspaceIds.Count == 2 && c.WorkspaceIds.Contains(syncedId) && c.WorkspaceIds.Contains(pausedId)
                && c.WorkItemIds.SequenceEqual(new[] { 7, 9 })), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RemoveWorkItemsMovedOut_CountsProjectsAnotherConnectionToTheOrganizationSetsUpAsSynced()
    {
        // Arrange — an item that moved to a project the other connection syncs is moved by that sync
        var descriptor = BuildDescriptor(systemId: "org-1");
        await PlanThreeProjects(descriptor);
        var siblingId = Guid.CreateVersion7();
        var unrelatedId = Guid.CreateVersion7();
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<GetConnectionsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ConnectionListDto> { ConnectionListItem(siblingId, "ORG-1"), ConnectionListItem(unrelatedId, "org-2") }.AsReadOnly());
        var processId = Guid.CreateVersion7();
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.Is<GetAzureDevOpsConnectionQuery>(q => q.ConnectionId == siblingId), It.IsAny<CancellationToken>()))
            .ReturnsAsync(BuildConnectionDetails(siblingId, [Process(externalId: processId)],
                [Workspace(processId, name: "Elsewhere"), Workspace(processId, name: "Unused", isActive: false)], systemId: "org-1"));
        StubHeldWorkItems(7);
        StubChangedOutside();

        // Act
        var result = await _sut.RemoveWorkItemsMovedOut(_changedSince, Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _mocker.GetMock<IAzureDevOpsService>()
            .Verify(s => s.GetIdsOfWorkItemsChangedOutsideProjects(It.IsAny<AzureDevOpsConnectionContext>(),
                It.Is<string[]>(n => n.Length == 3 && n.Contains("Synced") && n.Contains("Paused") && n.Contains("Elsewhere")),
                It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Once);
        _mocker.GetMock<IDispatcher>()
            .Verify(s => s.Send(It.Is<GetAzureDevOpsConnectionQuery>(q => q.ConnectionId == unrelatedId), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RemoveWorkItemsMovedOut_WithoutAWindow_LooksUpTheProjectOfEveryHeldItem()
    {
        // Arrange
        await PlanThreeProjects();
        StubHeldWorkItems(1, 2, 3);
        StubProjectCheck(outsideProjects: [2], notReturned: []);
        StubDelete(Result.Success(1));

        // Act
        var result = await _sut.RemoveWorkItemsMovedOut(null, Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        result.Value.Should().Be(1);
        _mocker.GetMock<IAzureDevOpsService>()
            .Verify(s => s.CheckWorkItemProjects(It.IsAny<AzureDevOpsConnectionContext>(), new[] { 1, 2, 3 },
                It.Is<string[]>(n => n.Length == 2), It.IsAny<CancellationToken>()), Times.Once);
        _mocker.GetMock<IAzureDevOpsService>()
            .Verify(s => s.GetIdsOfWorkItemsChangedOutsideProjects(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<string[]>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RemoveWorkItemsMovedOut_RemovesAnItemAzureDevOpsNoLongerReturns_FromAWorkspaceReadInFull()
    {
        // Arrange — item 3 was destroyed; the paused workspace was not read, so nothing is removed from it
        var (syncedId, pausedId) = await PlanThreeProjects();
        await ReadWorkspace(syncedId, SyncType.Full, itemsReturned: 1);
        StubHeldWorkItems(1, 2, 3);
        StubProjectCheck(outsideProjects: [2], notReturned: [3]);
        StubDelete(Result.Success(1));

        // Act
        var result = await _sut.RemoveWorkItemsMovedOut(null, Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        result.Value.Should().Be(2);
        _mocker.GetMock<IDispatcher>()
            .Verify(s => s.Send(It.Is<DeleteExternalWorkItemsCommand>(c =>
                c.WorkspaceIds.SequenceEqual(new[] { syncedId }) && c.WorkItemIds.SequenceEqual(new[] { 3 })), It.IsAny<CancellationToken>()), Times.Once);
        _mocker.GetMock<IDispatcher>()
            .Verify(s => s.Send(It.Is<DeleteExternalWorkItemsCommand>(c =>
                c.WorkspaceIds.Count == 2 && c.WorkspaceIds.Contains(syncedId) && c.WorkspaceIds.Contains(pausedId)
                && c.WorkItemIds.SequenceEqual(new[] { 2 })), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("Elsewhere", 0)]
    [InlineData("Synced", 1)]
    public async Task RemoveWorkItemsMovedOut_RemovesAnItemAzureDevOpsNoLongerReturns_OnlyWhenNoOtherConnectionSetsUpAnotherProject(string siblingProject, int expectedRemoved)
    {
        // Arrange — the item may have moved to the other connection's project, which this token may not read
        var descriptor = BuildDescriptor(systemId: "org-1");
        var (syncedId, _) = await PlanThreeProjects(descriptor);
        var siblingId = Guid.CreateVersion7();
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<GetConnectionsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<ConnectionListDto> { ConnectionListItem(siblingId, "org-1") }.AsReadOnly());
        var processId = Guid.CreateVersion7();
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.Is<GetAzureDevOpsConnectionQuery>(q => q.ConnectionId == siblingId), It.IsAny<CancellationToken>()))
            .ReturnsAsync(BuildConnectionDetails(siblingId, [Process(externalId: processId)], [Workspace(processId, name: siblingProject)], systemId: "org-1"));
        await ReadWorkspace(syncedId, SyncType.Full, itemsReturned: 1);
        StubHeldWorkItems(3);
        StubProjectCheck(outsideProjects: [], notReturned: [3]);
        StubDelete(Result.Success(1));

        // Act
        var result = await _sut.RemoveWorkItemsMovedOut(null, Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        result.Value.Should().Be(expectedRemoved);
        _mocker.GetMock<IDispatcher>()
            .Verify(s => s.Send(It.IsAny<DeleteExternalWorkItemsCommand>(), It.IsAny<CancellationToken>()), Times.Exactly(expectedRemoved));
    }

    [Fact]
    public async Task RemoveWorkItemsMovedOut_WhenRemovingTheItemsNoLongerReturnedFails_ReturnsTheFailure()
    {
        // Arrange
        var (syncedId, _) = await PlanThreeProjects();
        await ReadWorkspace(syncedId, SyncType.Full, itemsReturned: 1);
        StubHeldWorkItems(3);
        StubProjectCheck(outsideProjects: [], notReturned: [3]);
        StubDelete(Result.Failure<int>("delete failed"));

        // Act
        var result = await _sut.RemoveWorkItemsMovedOut(null, Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("delete failed");
    }

    [Fact]
    public async Task RemoveWorkItemsMovedOut_WhenTheLookupOfEveryHeldItemFails_ReturnsTheFailureAndDeletesNothing()
    {
        // Arrange
        var (syncedId, _) = await PlanThreeProjects();
        await ReadWorkspace(syncedId, SyncType.Full, itemsReturned: 1);
        StubHeldWorkItems(1);
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.CheckWorkItemProjects(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<int[]>(), It.IsAny<string[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<AzureDevOpsWorkItemProjectCheck>("AzDO returned 500"));

        // Act
        var result = await _sut.RemoveWorkItemsMovedOut(null, Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("AzDO returned 500");
        _mocker.GetMock<IDispatcher>()
            .Verify(s => s.Send(It.IsAny<DeleteExternalWorkItemsCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(SyncType.Differential, 1)]
    [InlineData(SyncType.Full, 0)]
    public async Task RemoveWorkItemsMovedOut_KeepsAnItemAzureDevOpsNoLongerReturns_WhenItsWorkspaceWasNotReadInFullWithItems(SyncType syncType, int itemsReturned)
    {
        // Arrange — a token that lost its access to a project is answered the same way for every item of it
        var (syncedId, _) = await PlanThreeProjects();
        await ReadWorkspace(syncedId, syncType, itemsReturned);
        StubHeldWorkItems(1, 2, 3);
        StubProjectCheck(outsideProjects: [], notReturned: [1, 2, 3]);

        // Act
        var result = await _sut.RemoveWorkItemsMovedOut(null, Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        result.Value.Should().Be(0);
        _mocker.GetMock<IDispatcher>()
            .Verify(s => s.Send(It.IsAny<DeleteExternalWorkItemsCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RemoveWorkItemsMovedOut_KeepsAnItemAzureDevOpsNoLongerReturns_WhenTheFullReadStoppedPartWay()
    {
        // Arrange — the query found the items, but a batch was refused before every one was read
        var (syncedId, _) = await PlanThreeProjects();
        await ReadWorkspace(syncedId, SyncType.Full, itemsReturned: 3, readPartWay: true);
        StubHeldWorkItems(1, 2, 3);
        StubProjectCheck(outsideProjects: [], notReturned: [3]);

        // Act
        var result = await _sut.RemoveWorkItemsMovedOut(null, Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        result.Value.Should().Be(0);
        _mocker.GetMock<IDispatcher>()
            .Verify(s => s.Send(It.IsAny<DeleteExternalWorkItemsCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RemoveWorkItemsMovedOut_AfterRebinding_ForgetsTheWorkspacesReadInFull()
    {
        // Arrange
        var (syncedId, _) = await PlanThreeProjects();
        await ReadWorkspace(syncedId, SyncType.Full, itemsReturned: 1);
        await PlanThreeProjects();
        StubHeldWorkItems(3);
        StubProjectCheck(outsideProjects: [], notReturned: [3]);

        // Act
        var result = await _sut.RemoveWorkItemsMovedOut(null, Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        result.Value.Should().Be(0);
        _mocker.GetMock<IDispatcher>()
            .Verify(s => s.Send(It.IsAny<DeleteExternalWorkItemsCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RemoveWorkItemsMovedOut_WhenNoHeldItemMovedOut_DeletesNothing()
    {
        // Arrange
        await PlanThreeProjects();
        StubHeldWorkItems(1);
        StubChangedOutside(8);

        // Act
        var result = await _sut.RemoveWorkItemsMovedOut(_changedSince, Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        result.Value.Should().Be(0);
        _mocker.GetMock<IDispatcher>()
            .Verify(s => s.Send(It.IsAny<DeleteExternalWorkItemsCommand>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RemoveWorkItemsMovedOut_WhenWaydHoldsNothing_CallsNoAzureDevOps()
    {
        // Arrange
        await PlanThreeProjects();
        StubHeldWorkItems();

        // Act
        var result = await _sut.RemoveWorkItemsMovedOut(null, Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        result.Value.Should().Be(0);
        _mocker.GetMock<IAzureDevOpsService>()
            .Verify(s => s.CheckWorkItemProjects(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<int[]>(), It.IsAny<string[]>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RemoveWorkItemsMovedOut_WithNoSetUpProjects_ReturnsZero()
    {
        // Arrange
        var descriptor = BuildDescriptor();
        _sut.Bind(descriptor);
        var processId = Guid.CreateVersion7();
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<GetAzureDevOpsConnectionQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(BuildConnectionDetails(descriptor.ConnectionId, [Process(externalId: processId)], [Workspace(processId, isActive: false)]));
        await _sut.GetSyncPlan(TestContext.Current.CancellationToken);

        // Act
        var result = await _sut.RemoveWorkItemsMovedOut(null, Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        result.Value.Should().Be(0);
        _mocker.GetMock<IDispatcher>()
            .Verify(s => s.Send(It.IsAny<GetExternalWorkItemIdsQuery>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RemoveWorkItemsMovedOut_WhenAzureDevOpsFails_ReturnsTheFailure()
    {
        // Arrange
        await PlanThreeProjects();
        StubHeldWorkItems(1);
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetIdsOfWorkItemsChangedOutsideProjects(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<string[]>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<int[]>("AzDO returned 500"));

        // Act
        var result = await _sut.RemoveWorkItemsMovedOut(_changedSince, Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("AzDO returned 500");
    }

    [Fact]
    public async Task RemoveWorkItemsMovedOut_WhenTheHeldItemsCannotBeRead_ReturnsTheFailure()
    {
        // Arrange
        await PlanThreeProjects();
        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<GetExternalWorkItemIdsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<int[]>("database unavailable"));

        // Act
        var result = await _sut.RemoveWorkItemsMovedOut(_changedSince, Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("database unavailable");
    }

    [Fact]
    public async Task RemoveWorkItemsMovedOut_WhenTheDeleteFails_ReturnsTheFailure()
    {
        // Arrange
        await PlanThreeProjects();
        StubHeldWorkItems(7);
        StubChangedOutside(7);
        StubDelete(Result.Failure<int>("delete failed"));

        // Act
        var result = await _sut.RemoveWorkItemsMovedOut(_changedSince, Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("delete failed");
    }

    [Fact]
    public async Task RemoveWorkItemsMovedOut_BeforeTheSyncPlan_Fails()
    {
        // Arrange
        _sut.Bind(BuildDescriptor());

        // Act
        var result = await _sut.RemoveWorkItemsMovedOut(null, Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
    }

    private static ConnectionListDto ConnectionListItem(Guid id, string systemId) =>
        new()
        {
            Id = id,
            Name = "Other Connection",
            SystemId = systemId,
            Connector = new SimpleNavigationDto { Id = (int)Connector.AzureDevOps, Name = "Azure DevOps" },
            Capabilities = [ConnectorCapabilityDto.FromEnum(ConnectorCapability.WorkItems)],
            IsActive = true,
            IsValidConfiguration = true,
            CanSync = true,
        };

    // -------- GetWorkItemHistory --------

    [Fact]
    public async Task GetWorkItemHistory_WhenTheWorkProcessHasNoWorkTypes_FailsWithoutQueryingAzureDevOps()
    {
        // Arrange — SyncWorkItems fails first on an empty list; this guards a history run reached without it
        _sut.Bind(BuildDescriptor());
        StubWorkspaceWorkTypes();
        var target = new WorkspaceSyncTarget(Guid.CreateVersion7(), Guid.CreateVersion7(), "Project", "key", WorkItemSyncFilters.Empty);

        // Act
        var result = await _sut.GetWorkItemHistory(target, null, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        _mocker.GetMock<IAzureDevOpsService>()
            .Verify(s => s.GetWorkItemRevisions(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string[]>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GetWorkItemHistory_ReadsRevisionsOfSyncedTypesFromTheWatermark()
    {
        // Arrange
        _sut.Bind(BuildDescriptor());
        var target = new WorkspaceSyncTarget(Guid.CreateVersion7(), Guid.CreateVersion7(), "Project", "key", WorkItemSyncFilters.Empty);
        StubWorkspaceWorkTypes("User Story", "Bug");
        var revisions = new List<IExternalWorkItemRevision> { Mock.Of<IExternalWorkItemRevision>() };
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetWorkItemRevisions(It.IsAny<AzureDevOpsConnectionContext>(), "Project", "watermark-1", new[] { "User Story", "Bug" }, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new AzureDevOpsWorkItemRevisionsBatch(revisions, "watermark-2", false)));

        // Act
        var result = await _sut.GetWorkItemHistory(target, "watermark-1", TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Revisions.Should().BeSameAs(revisions);
        result.Value.NextWatermark.Should().Be("watermark-2");
        result.Value.IsLastBatch.Should().BeFalse();
    }

    [Fact]
    public async Task GetWorkItemHistory_WithNoContinuationToken_KeepsTheWatermark()
    {
        // Arrange
        _sut.Bind(BuildDescriptor());
        var target = new WorkspaceSyncTarget(Guid.CreateVersion7(), Guid.CreateVersion7(), "Project", "key", WorkItemSyncFilters.Empty);
        StubWorkspaceWorkTypes("User Story");
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetWorkItemRevisions(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new AzureDevOpsWorkItemRevisionsBatch([], null, true)));

        // Act
        var result = await _sut.GetWorkItemHistory(target, "watermark-1", TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.NextWatermark.Should().Be("watermark-1");
        result.Value.IsLastBatch.Should().BeTrue();
    }

    [Fact]
    public async Task GetWorkItemHistory_WhenAzureDevOpsFails_ReturnsFailure()
    {
        // Arrange
        _sut.Bind(BuildDescriptor());
        var target = new WorkspaceSyncTarget(Guid.CreateVersion7(), Guid.CreateVersion7(), "Project", "key", WorkItemSyncFilters.Empty);
        StubWorkspaceWorkTypes("User Story");
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetWorkItemRevisions(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<AzureDevOpsWorkItemRevisionsBatch>("AzDO returned 500"));

        // Act
        var result = await _sut.GetWorkItemHistory(target, null, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("AzDO returned 500");
    }

    [Fact]
    public async Task GetWorkItemHistory_ReadsTheWorkspaceWorkTypesOncePerBind()
    {
        // Arrange
        _sut.Bind(BuildDescriptor());
        var target = new WorkspaceSyncTarget(Guid.CreateVersion7(), Guid.CreateVersion7(), "Project", "key", WorkItemSyncFilters.Empty);
        StubWorkspaceWorkTypes("User Story");
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetWorkItemRevisions(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string[]>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new AzureDevOpsWorkItemRevisionsBatch([], "watermark-2", false)));

        // Act
        await _sut.GetWorkItemHistory(target, null, TestContext.Current.CancellationToken);
        await _sut.GetWorkItemHistory(target, "watermark-2", TestContext.Current.CancellationToken);

        // Assert
        _mocker.GetMock<IDispatcher>()
            .Verify(s => s.Send(It.IsAny<GetWorkspaceWorkTypesQuery>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetAllRevisions_ReadsTheRevisionsOfTheGivenItems()
    {
        // Arrange
        _sut.Bind(BuildDescriptor());
        var target = new WorkspaceSyncTarget(Guid.CreateVersion7(), Guid.CreateVersion7(), "Project", "key", WorkItemSyncFilters.Empty);
        var revisions = new List<IExternalWorkItemRevision> { Mock.Of<IExternalWorkItemRevision>() };
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetRevisionsOfWorkItems(It.IsAny<AzureDevOpsConnectionContext>(), It.Is<IReadOnlyCollection<int>>(ids => ids.SequenceEqual(new[] { 7, 9 })), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(revisions));

        // Act
        var result = await _sut.GetAllRevisions(target, [7, 9], TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeSameAs(revisions);
    }

    // -------- GetConnectionWorkItemHistory --------

    [Fact]
    public async Task GetConnectionWorkItemHistory_PlacesEachRevisionInTheWorkspaceOfItsProject()
    {
        // Arrange - Azure DevOps project names ignore case
        _sut.Bind(BuildDescriptor());
        var atlas = new WorkspaceSyncTarget(Guid.CreateVersion7(), Guid.CreateVersion7(), "Atlas", "ATL", WorkItemSyncFilters.Empty);
        var borealis = new WorkspaceSyncTarget(Guid.CreateVersion7(), Guid.CreateVersion7(), "Borealis", "BOR", WorkItemSyncFilters.Empty);
        var inAtlas = Mock.Of<IExternalWorkItemRevision>();
        var inBorealis = Mock.Of<IExternalWorkItemRevision>();
        var elsewhere = Mock.Of<IExternalWorkItemRevision>();
        var unnamed = Mock.Of<IExternalWorkItemRevision>();
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetOrganizationWorkItemRevisions(It.IsAny<AzureDevOpsConnectionContext>(), "token-1", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new AzureDevOpsOrganizationRevisionsBatch(
                [new(inAtlas, "Atlas"), new(inBorealis, "BOREALIS"), new(elsewhere, "Not Set Up"), new(unnamed, null)],
                "token-2",
                false)));

        // Act
        var result = await _sut.GetConnectionWorkItemHistory([atlas, borealis], new ConnectionHistoryPosition("token-1", null), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Revisions.Select(r => (r.Revision, r.WorkspaceId)).Should().Equal(
            (inAtlas, atlas.InternalWorkspaceId),
            (inBorealis, borealis.InternalWorkspaceId),
            (elsewhere, (Guid?)null),
            (unnamed, (Guid?)null));
        result.Value.NextWatermark.Should().Be("token-2");
        result.Value.IsLastBatch.Should().BeFalse();
    }

    [Fact]
    public async Task GetConnectionWorkItemHistory_PlacesARevisionOfAPausedProjectInItsWorkspace()
    {
        // Arrange - a paused project is set up but not in the run's targets
        var (syncedId, pausedId) = await PlanThreeProjects();
        var synced = new WorkspaceSyncTarget(Guid.CreateVersion7(), syncedId, "Synced", "SYN", WorkItemSyncFilters.Empty);
        var inPaused = Mock.Of<IExternalWorkItemRevision>();
        var notSetUp = Mock.Of<IExternalWorkItemRevision>();
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetOrganizationWorkItemRevisions(It.IsAny<AzureDevOpsConnectionContext>(), "token-1", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new AzureDevOpsOrganizationRevisionsBatch([new(inPaused, "Paused"), new(notSetUp, "Not set up")], "token-2", true)));

        // Act
        var result = await _sut.GetConnectionWorkItemHistory([synced], new ConnectionHistoryPosition("token-1", null), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Revisions.Select(r => (r.Revision, r.WorkspaceId)).Should().Equal(
            (inPaused, pausedId),
            (notSetUp, (Guid?)null));
    }

    [Fact]
    public async Task ConnectionWorkspaceIds_AreTheSetUpProjectsWorkspaces_PausedIncluded()
    {
        // Arrange
        var (syncedId, pausedId) = await PlanThreeProjects();

        // Act
        var ids = _sut.ConnectionWorkspaceIds;

        // Assert
        ids.Should().BeEquivalentTo([syncedId, pausedId]);
    }

    [Fact]
    public async Task GetConnectionWorkItemHistory_WithoutAWatermark_StartsAtTheStartTime_AndKeepsNoTokenItWasNotGiven()
    {
        // Arrange
        _sut.Bind(BuildDescriptor());
        var startAt = Instant.FromUtc(2026, 12, 10, 4, 29);
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetOrganizationWorkItemRevisions(It.IsAny<AzureDevOpsConnectionContext>(), null, startAt, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new AzureDevOpsOrganizationRevisionsBatch([], null, true)));

        // Act
        var result = await _sut.GetConnectionWorkItemHistory([], new ConnectionHistoryPosition(null, startAt), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.NextWatermark.Should().BeNull();
        result.Value.IsLastBatch.Should().BeTrue();
    }

    [Fact]
    public async Task GetConnectionWorkItemHistory_WithAWatermark_IgnoresTheStartTime()
    {
        // Arrange
        _sut.Bind(BuildDescriptor());
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetOrganizationWorkItemRevisions(It.IsAny<AzureDevOpsConnectionContext>(), "token-1", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(new AzureDevOpsOrganizationRevisionsBatch([], null, true)));

        // Act
        var result = await _sut.GetConnectionWorkItemHistory([], new ConnectionHistoryPosition("token-1", Instant.FromUtc(2026, 1, 1, 0, 0)), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.NextWatermark.Should().Be("token-1", "a last page without a token leaves the stream where it was");
    }

    [Fact]
    public async Task GetConnectionWorkItemHistory_WhenAzureDevOpsFails_ReturnsFailure()
    {
        // Arrange
        _sut.Bind(BuildDescriptor());
        _mocker.GetMock<IAzureDevOpsService>()
            .Setup(s => s.GetOrganizationWorkItemRevisions(It.IsAny<AzureDevOpsConnectionContext>(), It.IsAny<string?>(), It.IsAny<Instant?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Failure<AzureDevOpsOrganizationRevisionsBatch>("AzDO returned 500"));

        // Act
        var result = await _sut.GetConnectionWorkItemHistory([], ConnectionHistoryPosition.FromStart, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("AzDO returned 500");
    }

    private void StubWorkspaceWorkTypes(params string[] names)
    {
        var workTypes = names
            .Select(name => Mock.Of<IWorkTypeDto>(t => t.Name == name))
            .ToList();

        _mocker.GetMock<IDispatcher>()
            .Setup(s => s.Send(It.IsAny<GetWorkspaceWorkTypesQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Success(workTypes.AsReadOnly() as IReadOnlyList<IWorkTypeDto>));
    }

    // -------- RefreshOrganizationConfiguration delegates to init manager --------

    [Fact]
    public async Task RefreshOrganizationConfiguration_DelegatesToInitManager()
    {
        var descriptor = BuildDescriptor();
        _sut.Bind(descriptor);
        var syncId = Guid.CreateVersion7();

        _mocker.GetMock<IAzureDevOpsInitManager>()
            .Setup(m => m.SyncOrganizationConfiguration(descriptor.ConnectionId, It.IsAny<CancellationToken>(), syncId))
            .ReturnsAsync(Result.Success())
            .Verifiable();

        var result = await _sut.RefreshOrganizationConfiguration(syncId, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _mocker.GetMock<IAzureDevOpsInitManager>().Verify();
    }

    [Fact]
    public void SyncMethods_RequireBind()
    {
        // No Bind() call.
        Action act = () => _sut.TestConnection(CancellationToken.None);
        act.Should().Throw<InvalidOperationException>().WithMessage("*Bind*");
    }
}
