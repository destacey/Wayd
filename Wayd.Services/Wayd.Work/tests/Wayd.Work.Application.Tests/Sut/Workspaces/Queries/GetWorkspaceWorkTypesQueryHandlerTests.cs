using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using NodaTime;
using Wayd.Common.Application.Persistence;
using Wayd.Common.Application.Requests.WorkManagement.Queries;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.StatusWorkflows;
using Wayd.Common.Domain.StatusWorkflows.Enums;
using Wayd.Common.Models;
using Wayd.Tests.Shared.Extensions;
using Wayd.Tests.Shared.Infrastructure;
using Wayd.Work.Application.Tests.Infrastructure;
using Wayd.Work.Application.WorkProcesses;
using Wayd.Work.Application.Workspaces.Queries;
using Wayd.Work.Domain;
using Wayd.Work.Domain.Models;
using Wayd.Work.Domain.Tests.Data;
using Xunit;

namespace Wayd.Work.Application.Tests.Sut.Workspaces.Queries;

public sealed class GetWorkspaceWorkTypesQueryHandlerTests : IDisposable
{
    private static readonly Instant Now = Instant.FromUtc(2026, 12, 8, 9, 0);
    private static readonly string OwnerType = WorkWorkflowOwners.WorkItem.Key;

    private readonly FakeWorkDbContext _dbContext = new();
    private readonly List<StatusWorkflowScheme> _engineSchemes = [];
    private readonly GetWorkspaceWorkTypesQueryHandler _handler;

    public GetWorkspaceWorkTypesQueryHandlerTests()
    {
        MapsterTestConfiguration.Ensure();
        WorkWorkflowOwners.Register();

        var statusWorkflowDbContext = new Mock<IStatusWorkflowDbContext>();
        statusWorkflowDbContext.Setup(c => c.StatusWorkflowSchemes).Returns(() => _engineSchemes.AsDbSet());

        _handler = new GetWorkspaceWorkTypesQueryHandler(_dbContext, statusWorkflowDbContext.Object, NullLogger<GetWorkspaceWorkTypesQueryHandler>.Instance);
    }

    public void Dispose() => _dbContext.Dispose();

    private static RecordType RecordType(string name) =>
        Common.Domain.StatusWorkflows.RecordType.CreateManaged(OwnerType, name, name, EventActor.System, Now).Value;

    /// <summary>Adds a process in the engine whose scheme has an entry for each of <paramref name="recordTypes"/>.</summary>
    private WorkProcess AddProcess(params RecordType[] recordTypes)
    {
        var externalId = Guid.NewGuid();
        var workflow = StatusWorkflow.CreateManaged("Workflow", OwnerType, Guid.NewGuid().ToString(),
            [new SourceStatus("new", "New", StatusCategory.Proposed)], EventActor.System, Now).Value;
        _engineSchemes.Add(StatusWorkflowScheme.CreateManaged(
            OwnerType, "Scheme", ManagedWorkflowKeys.Scheme(externalId), workflow, EventActor.System, Now,
            [.. recordTypes.Select(r => (r, workflow))]).Value);

        var process = new WorkProcessFaker().AsExternal(externalId).Generate();
        _dbContext.AddWorkProcess(process);
        return process;
    }

    private WorkType AddWorkType(string name, RecordType recordType)
    {
        var workType = new WorkTypeFaker().WithName(name).Generate();
        workType.LinkRecordType(recordType.Id);
        _dbContext.AddWorkType(workType);
        return workType;
    }

    private Workspace AddWorkspace(WorkProcess process, string key)
    {
        var workspace = new WorkspaceFaker().WithWorkProcessId(process.Id).WithKey(new WorkspaceKey(key)).Generate();
        _dbContext.AddWorkspace(workspace);
        return workspace;
    }

    [Fact]
    public async Task Handle_ReturnsOnlyTheWorkTypesOfTheWorkspacesProcess()
    {
        // Arrange — two workspaces on different processes, sharing Bug and each with a type of its own
        var bug = RecordType("Bug");
        var story = RecordType("User Story");
        var pbi = RecordType("Product Backlog Item");
        AddWorkType("Bug", bug);
        AddWorkType("User Story", story);
        AddWorkType("Product Backlog Item", pbi);
        var agileWorkspace = AddWorkspace(AddProcess(bug, story), "AGILE");
        var scrumWorkspace = AddWorkspace(AddProcess(bug, pbi), "SCRUM");

        // Act
        var agileResult = await _handler.Handle(new GetWorkspaceWorkTypesQuery(agileWorkspace.Id), TestContext.Current.CancellationToken);
        var scrumResult = await _handler.Handle(new GetWorkspaceWorkTypesQuery(scrumWorkspace.Id), TestContext.Current.CancellationToken);

        // Assert
        agileResult.IsSuccess.Should().BeTrue();
        agileResult.Value.Select(t => t.Name).Should().BeEquivalentTo("Bug", "User Story");
        scrumResult.IsSuccess.Should().BeTrue();
        scrumResult.Value.Select(t => t.Name).Should().BeEquivalentTo("Bug", "Product Backlog Item");
    }

    [Fact]
    public async Task Handle_FindsTheWorkspaceByKey()
    {
        // Arrange
        var story = RecordType("User Story");
        AddWorkType("User Story", story);
        AddWorkType("Product Backlog Item", RecordType("Product Backlog Item"));
        AddWorkspace(AddProcess(story), "AGILE");

        // Act
        var result = await _handler.Handle(new GetWorkspaceWorkTypesQuery(new WorkspaceKey("AGILE")), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Select(t => t.Name).Should().Equal("User Story");
    }

    [Fact]
    public async Task Handle_KeepsAnInactiveWorkType_BecauseTheItemSyncStillAcceptsIt()
    {
        // Arrange — leaving it out would stop its items being fetched while the sync still gives them a status
        var bug = RecordType("Bug");
        var story = RecordType("User Story");
        AddWorkType("Bug", bug).Deactivate(Now);
        AddWorkType("User Story", story);
        var workspace = AddWorkspace(AddProcess(bug, story), "AGILE");

        // Act
        var result = await _handler.Handle(new GetWorkspaceWorkTypesQuery(workspace.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Select(t => t.Name).Should().BeEquivalentTo("Bug", "User Story");
    }

    [Fact]
    public async Task Handle_ReturnsNoWorkTypes_WhenWaydOwnsTheProcess()
    {
        // Arrange — another process's scheme lists Bug, which a process with no external id must not pick up
        var bug = RecordType("Bug");
        AddWorkType("Bug", bug);
        AddProcess(bug);
        var process = new WorkProcessFaker().WithExternalId(null).Generate();
        _dbContext.AddWorkProcess(process);
        var workspace = AddWorkspace(process, "OWNED");

        // Act
        var result = await _handler.Handle(new GetWorkspaceWorkTypesQuery(workspace.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_ReturnsNoWorkTypes_WhenTheProcessIsNotInTheEngine()
    {
        // Arrange
        AddWorkType("Bug", RecordType("Bug"));
        var process = new WorkProcessFaker().AsExternal(Guid.NewGuid()).Generate();
        _dbContext.AddWorkProcess(process);
        var workspace = AddWorkspace(process, "AGILE");

        // Act
        var result = await _handler.Handle(new GetWorkspaceWorkTypesQuery(workspace.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_Fails_WhenNoWorkspaceHasTheId()
    {
        // Arrange
        var bug = RecordType("Bug");
        AddWorkType("Bug", bug);
        AddWorkspace(AddProcess(bug), "AGILE");

        // Act
        var result = await _handler.Handle(new GetWorkspaceWorkTypesQuery(Guid.NewGuid()), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
    }
}
