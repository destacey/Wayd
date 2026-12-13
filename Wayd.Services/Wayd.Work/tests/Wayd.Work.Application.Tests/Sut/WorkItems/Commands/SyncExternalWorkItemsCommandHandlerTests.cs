using AwesomeAssertions;
using Microsoft.Extensions.Logging;
using Wayd.Common.Application.Interfaces.ExternalWork;
using Wayd.Common.Application.Requests.WorkManagement.Commands;
using Wayd.Common.Domain.Enums.AppIntegrations;
using Wayd.Tests.Shared;
using Wayd.Work.Application.Persistence;
using Wayd.Work.Application.Tests.Data;
using Wayd.Work.Application.Tests.Infrastructure;
using Wayd.Work.Application.WorkItems.Commands;
using Wayd.Work.Domain.Models;
using Wayd.Work.Domain.Tests.Data;
using Moq;
using NodaTime;
using NodaTime.Testing;
using Xunit;
using Wayd.Common.Application.StatusWorkflows;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.StatusWorkflows;
using Wayd.Common.Domain.StatusWorkflows.Enums;
using Wayd.Work.Domain;
using Wayd.Common.Application.Persistence;
using Wayd.Tests.Shared.Infrastructure;
using Wayd.Work.Application.WorkProcesses;

namespace Wayd.Work.Application.Tests.Sut.WorkItems.Commands;

public class SyncExternalWorkItemsCommandHandlerTests : IDisposable
{
    private static readonly Guid _connectionId = Guid.Parse("1c9f0a3e-6b4d-4f2a-9c81-5d0e7a2b4f63");

    private readonly FakeWorkDbContext _fakeWorkDbContext;
    private readonly Mock<ILogger<SyncExternalWorkItemsCommandHandler>> _mockLogger;
    private readonly Mock<IStatusResolver> _statusResolver = new();
    private readonly Mock<IStatusWorkflowDbContext> _statusWorkflowDbContext = new();
    private readonly List<StatusWorkflowScheme> _engineSchemes = [];
    private readonly SyncExternalWorkItemsCommandHandler _handler;
    private readonly FakeClock _clock;
    private readonly TestingDateTimeProvider _dateTimeProvider;

    private readonly ExternalWorkItemFaker _externalWorkItemFaker;
    private readonly WorkspaceFaker _workspaceFaker;
    private readonly WorkProcessFaker _workProcessFaker;

    public SyncExternalWorkItemsCommandHandlerTests()
    {
        _fakeWorkDbContext = new FakeWorkDbContext();
        _mockLogger = new Mock<ILogger<SyncExternalWorkItemsCommandHandler>>();
        _clock = new FakeClock(Instant.FromUtc(2024, 1, 15, 12, 0, 0));
        _dateTimeProvider = new TestingDateTimeProvider(_clock);
        _statusWorkflowDbContext.Setup(c => c.StatusWorkflowSchemes).Returns(() => _engineSchemes.AsDbSet());
        _handler = new SyncExternalWorkItemsCommandHandler(_fakeWorkDbContext, _statusWorkflowDbContext.Object, _statusResolver.Object, _dateTimeProvider, _mockLogger.Object);

        _externalWorkItemFaker = new ExternalWorkItemFaker(_clock.GetCurrentInstant(), _clock.GetCurrentInstant());
        _workspaceFaker = new WorkspaceFaker();
        _workProcessFaker = new WorkProcessFaker();
    }

    public void Dispose()
    {
        _fakeWorkDbContext.Dispose();
    }

    [Fact]
    public async Task Handle_WithEmptyWorkItems_ReturnsSuccess()
    {
        // Arrange
        var workspaceId = Guid.NewGuid();
        var workProcessId = Guid.NewGuid();
        var workProcess = CreateWorkProcessWithSchemes("User Story", "New");
        _fakeWorkDbContext.AddWorkspace(_workspaceFaker.AsExternal().WithId(workspaceId).WithWorkProcessId(workProcessId).Generate());
        _fakeWorkDbContext.AddWorkProcess(_workProcessFaker.WithId(workProcessId).AsExternal(workProcess.ExternalId).Generate());
        var command = CreateCommand(workspaceId, Batches());

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Read.Should().Be(0);
        _fakeWorkDbContext.SaveChangesCallCount.Should().Be(0); // No changes when empty
    }

    [Fact]
    public async Task Handle_WithNonExistentWorkspace_ReturnsFailure()
    {
        // Arrange
        var workspaceId = Guid.NewGuid();
        var externalWorkItem = _externalWorkItemFaker.Generate();
        var command = CreateCommand(workspaceId, [externalWorkItem]);

        // No workspace added - simulates non-existent workspace

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("workspace does not exist");
    }

    [Fact]
    public async Task Handle_WithWorkspaceWithoutWorkProcess_ReturnsFailure()
    {
        // Arrange
        var workspaceId = Guid.NewGuid();
        var workspace = _workspaceFaker
            .AsExternal()
            .WithId(workspaceId)
            .Generate();
        var externalWorkItem = _externalWorkItemFaker.Generate();
        var command = CreateCommand(workspaceId, [externalWorkItem]);

        _fakeWorkDbContext.AddWorkspace(workspace);
        // No work process added - simulates workspace without work process

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("does not have a work process");
    }

    [Fact]
    public async Task Handle_WithWorkspaceWithoutWorkProcess_ReadsNothingFromTheSource()
    {
        // Arrange - a read costs calls to the source, which a workspace that cannot take the items should not make
        var workspaceId = Guid.NewGuid();
        _fakeWorkDbContext.AddWorkspace(_workspaceFaker.AsExternal().WithId(workspaceId).Generate());
        var command = CreateCommand(workspaceId, RefusedAfter([], new InvalidOperationException("read")));

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("does not have a work process");
    }

    [Fact]
    public async Task Handle_SkipsWorkItem_WithUnknownWorkType()
    {
        // Arrange
        var workspaceId = Guid.NewGuid();
        var workProcessId = Guid.NewGuid();

        var workProcess = CreateWorkProcessWithSchemes("User Story", "New");

        var workspace = _workspaceFaker
            .AsExternal()
            .WithId(workspaceId)
            .WithWorkProcessId(workProcessId)
            .Generate();

        var externalWorkItem = _externalWorkItemFaker
            .WithWorkType("UnknownType")
            .Generate();
        var command = CreateCommand(workspaceId, [externalWorkItem]);

        // Set up the work process with the correct ID
        var updatedWorkProcess = _workProcessFaker
            .WithId(workProcessId)
            .AsExternal(workProcess.ExternalId)
            .Generate();

        _fakeWorkDbContext.AddWorkspace(workspace);
        _fakeWorkDbContext.AddWorkProcess(updatedWorkProcess);

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.OldestNotSaved.Should().Be(externalWorkItem.LastModified);
        _fakeWorkDbContext.SaveChangesCallCount.Should().BeGreaterThan(0); // SaveChanges called even though item skipped
    }

    [Fact]
    public async Task Handle_SkipsWorkItem_WithUnknownWorkStatus()
    {
        // Arrange
        var workspaceId = Guid.NewGuid();
        var workProcessId = Guid.NewGuid();

        var workProcess = CreateWorkProcessWithSchemes("User Story", "New");

        var workspace = _workspaceFaker
            .AsExternal()
            .WithId(workspaceId)
            .WithWorkProcessId(workProcessId)
            .Generate();

        var externalWorkItem = _externalWorkItemFaker
            .WithWorkType("User Story")
            .WithWorkStatus("UnknownStatus")
            .Generate();
        var command = CreateCommand(workspaceId, [externalWorkItem]);

        // Set up the work process with the correct ID
        var updatedWorkProcess = _workProcessFaker
            .WithId(workProcessId)
            .AsExternal(workProcess.ExternalId)
            .Generate();

        _fakeWorkDbContext.AddWorkspace(workspace);
        _fakeWorkDbContext.AddWorkProcess(updatedWorkProcess);

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.OldestNotSaved.Should().Be(externalWorkItem.LastModified);
        _fakeWorkDbContext.SaveChangesCallCount.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task Handle_WhenTheWorkspaceQueryThrows_Propagates()
    {
        // Arrange
        var workspaceId = Guid.NewGuid();
        var externalWorkItem = _externalWorkItemFaker.Generate();
        var command = CreateCommand(workspaceId, [externalWorkItem]);

        // Use Mock<IWorkDbContext> for exception testing
        var mockWorkDbContext = new Mock<IWorkDbContext>();
        mockWorkDbContext.Setup(x => x.Workspaces)
            .Throws(new InvalidOperationException("Database error"));

        var handlerWithMock = new SyncExternalWorkItemsCommandHandler(mockWorkDbContext.Object, _statusWorkflowDbContext.Object, _statusResolver.Object, _dateTimeProvider, _mockLogger.Object);

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await handlerWithMock.Handle(command, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Handle_LogsWarning_WhenWorkspaceNotFound()
    {
        // Arrange
        var workspaceId = Guid.NewGuid();
        var externalWorkItem = _externalWorkItemFaker.Generate();
        var command = CreateCommand(workspaceId, [externalWorkItem]);

        // No workspace added - simulates not found

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        _mockLogger.Verify(
            x => x.Log(
                It.Is<LogLevel>(l => l == LogLevel.Warning),
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, t) => v!.ToString()!.Contains("Unable to sync external work items")),
                It.IsAny<Exception>(),
                It.Is<Func<It.IsAnyType, Exception?, string>>((v, t) => true)),
            Times.Once);
    }

    [Fact]
    public async Task Handle_WhenTheWorkspaceHasNoWorkflow_FailsAndSavesNothing()
    {
        // Arrange
        var workspaceId = Guid.NewGuid();
        var workProcessId = Guid.NewGuid();
        var workProcess = CreateWorkProcessWithSchemes("User Story", "New");
        _statusResolver
            .Setup(r => r.ForRecordType(It.IsAny<string>(), It.IsAny<WorkflowScopeChain>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(CSharpFunctionalExtensions.Result.Failure<ResolvedWorkflow>("No workflow is assigned for Work Item."));
        _fakeWorkDbContext.AddWorkspace(_workspaceFaker.AsExternal().WithId(workspaceId).WithWorkProcessId(workProcessId).Generate());
        _fakeWorkDbContext.AddWorkProcess(_workProcessFaker.WithId(workProcessId).AsExternal(workProcess.ExternalId).Generate());
        var command = CreateCommand(workspaceId, [_externalWorkItemFaker.WithWorkType("User Story").WithWorkStatus("New").Generate()]);

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("No workflow is assigned for Work Item.");
        _fakeWorkDbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_WithTags_CreatesWorkItemSuccessfully()
    {
        // Arrange
        var workspaceId = Guid.NewGuid();
        var workProcessId = Guid.NewGuid();

        var workProcess = CreateWorkProcessWithSchemes("User Story", "New");

        var workspace = _workspaceFaker
            .AsExternal()
            .WithId(workspaceId)
            .WithWorkProcessId(workProcessId)
            .Generate();

        var externalWorkItem = _externalWorkItemFaker
            .WithWorkType("User Story")
            .WithWorkStatus("New")
            .WithTags("Backend", "Q2", "Performance")
            .Generate();

        var updatedWorkProcess = _workProcessFaker
            .WithId(workProcessId)
            .AsExternal(workProcess.ExternalId)
            .Generate();

        _fakeWorkDbContext.AddWorkspace(workspace);
        _fakeWorkDbContext.AddWorkProcess(updatedWorkProcess);

        var command = CreateCommand(workspaceId, [externalWorkItem]);

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.OldestNotSaved.Should().BeNull();
        _fakeWorkDbContext.SaveChangesCallCount.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task Handle_WithExistingWorkItem_UpdatesEachEstimate()
    {
        // Arrange - the update path; the fake drops rows added by the create path
        var workspaceId = Guid.NewGuid();
        var workProcessId = Guid.NewGuid();

        var workProcess = CreateWorkProcessWithSchemes("User Story", "New");

        var workspace = _workspaceFaker
            .AsExternal()
            .WithId(workspaceId)
            .WithWorkProcessId(workProcessId)
            .Generate();

        var existingWorkItem = new WorkItemFaker()
            .WithWorkspace(workspace)
            .WithType(workProcess.WorkType)
            .WithExternalId(101)
            .Generate();

        var externalWorkItem = _externalWorkItemFaker
            .WithId(101)
            .WithWorkType("User Story")
            .WithWorkStatus("New")
            .WithStoryPoints(null)
            .WithEffort(8)
            .WithSize(5)
            .Generate();

        var updatedWorkProcess = _workProcessFaker
            .WithId(workProcessId)
            .AsExternal(workProcess.ExternalId)
            .Generate();

        _fakeWorkDbContext.AddWorkspace(workspace);
        _fakeWorkDbContext.AddWorkProcess(updatedWorkProcess);
        _fakeWorkDbContext.AddWorkItems([existingWorkItem]);

        var command = CreateCommand(workspaceId, [externalWorkItem]);

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        existingWorkItem.StoryPoints.Should().BeNull();
        existingWorkItem.Effort.Should().Be(8);
        existingWorkItem.Size.Should().Be(5);
    }

    [Fact]
    public async Task Handle_WithExistingWorkItem_ReplacesItsRichText()
    {
        // Arrange - nothing else in the extended row is reported, so the text alone must keep the row
        var workspaceId = Guid.NewGuid();
        var workProcessId = Guid.NewGuid();

        var workProcess = CreateWorkProcessWithSchemes("User Story", "New");

        var workspace = _workspaceFaker
            .AsExternal()
            .WithId(workspaceId)
            .WithWorkProcessId(workProcessId)
            .Generate();

        var existingWorkItem = new WorkItemFaker()
            .WithWorkspace(workspace)
            .WithType(workProcess.WorkType)
            .WithExternalId(101)
            .WithRichText("Old description", "Old criteria", "Old steps")
            .Generate();
        var extendedRow = existingWorkItem.ExtendedProps;

        var externalWorkItem = _externalWorkItemFaker
            .WithId(101)
            .WithWorkType("User Story")
            .WithWorkStatus("New")
            .WithDescription("The *description*")
            .WithAcceptanceCriteria("- It works")
            .WithReproSteps("1. Open it")
            .Generate();

        var updatedWorkProcess = _workProcessFaker
            .WithId(workProcessId)
            .AsExternal(workProcess.ExternalId)
            .Generate();

        _fakeWorkDbContext.AddWorkspace(workspace);
        _fakeWorkDbContext.AddWorkProcess(updatedWorkProcess);
        _fakeWorkDbContext.AddWorkItems([existingWorkItem]);

        var command = CreateCommand(workspaceId, [externalWorkItem]);

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        existingWorkItem.ExtendedProps.Should().BeSameAs(extendedRow, "the row is updated in place, not replaced");
        existingWorkItem.ExtendedProps!.Description.Should().Be("The *description*");
        existingWorkItem.ExtendedProps.AcceptanceCriteria.Should().Be("- It works");
        existingWorkItem.ExtendedProps.ReproSteps.Should().Be("1. Open it");
        _fakeWorkDbContext.SaveChangesCallCount.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task Handle_WhenAnItemsUpdateIsRefused_LeavesItAndSyncsTheRest()
    {
        // Arrange — the source reports item 101 finished before it was created, which the update refuses
        var workspaceId = Guid.NewGuid();
        var workProcessId = Guid.NewGuid();
        var workProcess = CreateWorkProcessWithSchemes("User Story", "New");
        var workspace = _workspaceFaker.AsExternal().WithId(workspaceId).WithWorkProcessId(workProcessId).Generate();
        var refused = new WorkItemFaker().WithWorkspace(workspace).WithType(workProcess.WorkType).WithExternalId(101).Generate();
        var synced = new WorkItemFaker().WithWorkspace(workspace).WithType(workProcess.WorkType).WithExternalId(102).Generate();
        var refusedTitle = refused.Title;

        var badItem = new ExternalWorkItemFaker(_clock.GetCurrentInstant(), _clock.GetCurrentInstant())
            .WithId(101).WithWorkType("User Story").WithWorkStatus("New").WithTitle("Renamed")
            .WithActivatedTimestamp(null).WithDoneTimestamp(refused.Created - Duration.FromDays(1))
            .Generate();
        var goodItem = _externalWorkItemFaker
            .WithId(102).WithWorkType("User Story").WithWorkStatus("New").WithEffort(8)
            .Generate();

        _fakeWorkDbContext.AddWorkspace(workspace);
        _fakeWorkDbContext.AddWorkProcess(_workProcessFaker.WithId(workProcessId).AsExternal(workProcess.ExternalId).Generate());
        _fakeWorkDbContext.AddWorkItems([refused, synced]);

        // Act
        var result = await _handler.Handle(CreateCommand(workspaceId, [badItem, goodItem]), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.OldestNotSaved.Should().Be(badItem.LastModified, "a sync must read the refused item again");
        refused.Title.Should().Be(refusedTitle);
        synced.Effort.Should().Be(8);
        _fakeWorkDbContext.SaveChangesCallCount.Should().Be(1);
        _mockLogger.Verify(
            x => x.Log(
                LogLevel.Error,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, t) => v!.ToString()!.Contains("external work item 101")),
                It.IsAny<InvalidOperationException>(),
                It.Is<Func<It.IsAnyType, Exception?, string>>((v, t) => true)),
            Times.Once);
    }

    [Fact]
    public async Task Handle_TakesTheProcesssWorkTypes_FromItsSchemeInTheEngine()
    {
        // Arrange — Work has a "Bug" type, linked to a record type with no entry in this process's scheme
        var workspaceId = Guid.NewGuid();
        var workProcessId = Guid.NewGuid();
        var workProcess = CreateWorkProcessWithSchemes("User Story", "New");
        var bug = new WorkTypeFaker().WithName("Bug").Generate();
        bug.LinkRecordType(Guid.NewGuid());
        _fakeWorkDbContext.AddWorkType(bug);

        var workspace = _workspaceFaker.AsExternal().WithId(workspaceId).WithWorkProcessId(workProcessId).Generate();
        var story = new WorkItemFaker().WithWorkspace(workspace).WithType(workProcess.WorkType).WithExternalId(101).Generate();
        var defect = new WorkItemFaker().WithWorkspace(workspace).WithType(bug).WithExternalId(102).Generate();
        _fakeWorkDbContext.AddWorkspace(workspace);
        _fakeWorkDbContext.AddWorkProcess(_workProcessFaker.WithId(workProcessId).AsExternal(workProcess.ExternalId).Generate());
        _fakeWorkDbContext.AddWorkItems([story, defect]);

        var command = CreateCommand(workspaceId,
        [
            _externalWorkItemFaker.WithId(101).WithWorkType("User Story").WithWorkStatus("New").WithEffort(8).Generate(),
            _externalWorkItemFaker.WithId(102).WithWorkType("Bug").WithWorkStatus("New").WithEffort(8).Generate(),
        ]);

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        story.Effort.Should().Be(8);
        defect.Effort.Should().BeNull("a type outside the process's scheme is an unknown work type, and its items are skipped");
    }

    [Fact]
    public async Task Handle_MatchesTheWorkType_WhateverTheSourcesCasing()
    {
        // Arrange — Work keeps "User Story"; another process spells it "user story", as its items then report
        var workspaceId = Guid.NewGuid();
        var workProcessId = Guid.NewGuid();
        var workProcess = CreateWorkProcessWithSchemes("User Story", "New");
        var workspace = _workspaceFaker.AsExternal().WithId(workspaceId).WithWorkProcessId(workProcessId).Generate();
        var story = new WorkItemFaker().WithWorkspace(workspace).WithType(workProcess.WorkType).WithExternalId(101).Generate();
        _fakeWorkDbContext.AddWorkspace(workspace);
        _fakeWorkDbContext.AddWorkProcess(_workProcessFaker.WithId(workProcessId).AsExternal(workProcess.ExternalId).Generate());
        _fakeWorkDbContext.AddWorkItems([story]);

        var command = CreateCommand(workspaceId, [_externalWorkItemFaker.WithId(101).WithWorkType("user story").WithWorkStatus("New").WithEffort(8).Generate()]);

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        story.Effort.Should().Be(8);
    }

    [Fact]
    public async Task Handle_WithNoTags_CreatesWorkItemSuccessfully()
    {
        // Arrange
        var workspaceId = Guid.NewGuid();
        var workProcessId = Guid.NewGuid();

        var workProcess = CreateWorkProcessWithSchemes("User Story", "New");

        var workspace = _workspaceFaker
            .AsExternal()
            .WithId(workspaceId)
            .WithWorkProcessId(workProcessId)
            .Generate();

        var externalWorkItem = _externalWorkItemFaker
            .WithWorkType("User Story")
            .WithWorkStatus("New")
            .Generate();

        var updatedWorkProcess = _workProcessFaker
            .WithId(workProcessId)
            .AsExternal(workProcess.ExternalId)
            .Generate();

        _fakeWorkDbContext.AddWorkspace(workspace);
        _fakeWorkDbContext.AddWorkProcess(updatedWorkProcess);

        var command = CreateCommand(workspaceId, [externalWorkItem]);

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _fakeWorkDbContext.SaveChangesCallCount.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task Handle_WithBatchesSmallerThanASave_SavesThemTogether()
    {
        // Arrange
        var workspaceId = Guid.NewGuid();
        var workProcessId = Guid.NewGuid();
        var workProcess = CreateWorkProcessWithSchemes("User Story", "New");
        var workspace = _workspaceFaker.AsExternal().WithId(workspaceId).WithWorkProcessId(workProcessId).Generate();
        var first = new WorkItemFaker().WithWorkspace(workspace).WithType(workProcess.WorkType).WithExternalId(101).Generate();
        var second = new WorkItemFaker().WithWorkspace(workspace).WithType(workProcess.WorkType).WithExternalId(102).Generate();
        var older = new ExternalWorkItemFaker(_clock.GetCurrentInstant(), _clock.GetCurrentInstant())
            .WithId(101).WithTitle("Renamed 101").WithWorkType("User Story").WithWorkStatus("New").Generate();
        var newer = new ExternalWorkItemFaker(_clock.GetCurrentInstant(), _clock.GetCurrentInstant() + Duration.FromHours(1))
            .WithId(102).WithTitle("Renamed 102").WithWorkType("User Story").WithWorkStatus("New").Generate();

        _fakeWorkDbContext.AddWorkspace(workspace);
        _fakeWorkDbContext.AddWorkProcess(_workProcessFaker.WithId(workProcessId).AsExternal(workProcess.ExternalId).Generate());
        _fakeWorkDbContext.AddWorkItems([first, second]);

        // Act
        var result = await _handler.Handle(CreateCommand(workspaceId, Batches([newer], [older])), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        result.Value.Read.Should().Be(2);
        result.Value.NewestRead.Should().Be(newer.LastModified);
        result.Value.OldestNotSaved.Should().BeNull();
        first.Title.Should().Be("Renamed 101");
        second.Title.Should().Be("Renamed 102");
        _fakeWorkDbContext.SaveChangesCallCount.Should().Be(1, "two batches of one fill no more than one save");
    }

    [Fact]
    public async Task Handle_WithMoreItemsThanASave_SavesEachSaveBatchAsItFills()
    {
        // Arrange - Azure DevOps sends 200 at a time
        var workspaceId = Guid.NewGuid();
        var workProcessId = Guid.NewGuid();
        var workProcess = CreateWorkProcessWithSchemes("User Story", "New");
        var workspace = _workspaceFaker.AsExternal().WithId(workspaceId).WithWorkProcessId(workProcessId).Generate();
        var items = ExternalItems(SyncExternalWorkItemsCommandHandler.SaveBatchSize + 1);

        _fakeWorkDbContext.AddWorkspace(workspace);
        _fakeWorkDbContext.AddWorkProcess(_workProcessFaker.WithId(workProcessId).AsExternal(workProcess.ExternalId).Generate());

        // Act
        var result = await _handler.Handle(CreateCommand(workspaceId, Batches([.. items.Chunk(200).Select(c => c.ToList())])), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        result.Value.Read.Should().Be(items.Count);
        _fakeWorkDbContext.SaveChangesCallCount.Should().Be(2, "a full save batch, then the one item left");
    }

    [Fact]
    public async Task Handle_WithAnInvalidItem_SkipsItAndSyncsTheRest()
    {
        // Arrange - a title is required, so the item can never be saved
        var workspaceId = Guid.NewGuid();
        var workProcessId = Guid.NewGuid();
        var workProcess = CreateWorkProcessWithSchemes("User Story", "New");
        var workspace = _workspaceFaker.AsExternal().WithId(workspaceId).WithWorkProcessId(workProcessId).Generate();
        var skipped = new WorkItemFaker().WithWorkspace(workspace).WithType(workProcess.WorkType).WithExternalId(101).Generate();
        var synced = new WorkItemFaker().WithWorkspace(workspace).WithType(workProcess.WorkType).WithExternalId(102).Generate();
        var skippedTitle = skipped.Title;
        var invalid = new ExternalWorkItemFaker(_clock.GetCurrentInstant(), _clock.GetCurrentInstant())
            .WithId(101).WithTitle("").WithWorkType("User Story").WithWorkStatus("New").Generate();
        var valid = new ExternalWorkItemFaker(_clock.GetCurrentInstant(), _clock.GetCurrentInstant() + Duration.FromHours(1))
            .WithId(102).WithTitle("Renamed 102").WithWorkType("User Story").WithWorkStatus("New").Generate();

        _fakeWorkDbContext.AddWorkspace(workspace);
        _fakeWorkDbContext.AddWorkProcess(_workProcessFaker.WithId(workProcessId).AsExternal(workProcess.ExternalId).Generate());
        _fakeWorkDbContext.AddWorkItems([skipped, synced]);

        // Act
        var result = await _handler.Handle(CreateCommand(workspaceId, [invalid, valid]), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        result.Value.Read.Should().Be(2);
        result.Value.OldestNotSaved.Should().Be(invalid.LastModified, "a sync must read the invalid item again");
        skipped.Title.Should().Be(skippedTitle);
        synced.Title.Should().Be("Renamed 102");
        _mockLogger.Verify(
            x => x.Log(
                LogLevel.Warning,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, t) => v!.ToString()!.Contains("External work item 101")),
                It.IsAny<Exception?>(),
                It.Is<Func<It.IsAnyType, Exception?, string>>((v, t) => true)),
            Times.Once);
    }

    [Fact]
    public async Task Handle_WhenTheSourceRefusesARead_KeepsTheBatchesSavedBeforeItAndFailsWithItsReason()
    {
        // Arrange - the source refuses a read after a full save batch
        var workspaceId = Guid.NewGuid();
        var workProcessId = Guid.NewGuid();
        var workProcess = CreateWorkProcessWithSchemes("User Story", "New");
        var workspace = _workspaceFaker.AsExternal().WithId(workspaceId).WithWorkProcessId(workProcessId).Generate();
        var items = ExternalItems(SyncExternalWorkItemsCommandHandler.SaveBatchSize);
        var refused = new ExternalWorkItemsReadException("401 Unauthorized: access denied", new InvalidOperationException());

        _fakeWorkDbContext.AddWorkspace(workspace);
        _fakeWorkDbContext.AddWorkProcess(_workProcessFaker.WithId(workProcessId).AsExternal(workProcess.ExternalId).Generate());

        // Act
        var result = await _handler.Handle(CreateCommand(workspaceId, RefusedAfter(items, refused)), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("401 Unauthorized: access denied");
        _fakeWorkDbContext.SaveChangesCallCount.Should().Be(1, "the full save batch was saved before the next read");
    }

    [Fact]
    public async Task Handle_WhenTheSourceThrowsUnexpectedly_KeepsTheBatchesSavedBeforeItAndThrows()
    {
        // Arrange
        var workspaceId = Guid.NewGuid();
        var workProcessId = Guid.NewGuid();
        var workProcess = CreateWorkProcessWithSchemes("User Story", "New");
        var workspace = _workspaceFaker.AsExternal().WithId(workspaceId).WithWorkProcessId(workProcessId).Generate();
        var items = ExternalItems(SyncExternalWorkItemsCommandHandler.SaveBatchSize);

        _fakeWorkDbContext.AddWorkspace(workspace);
        _fakeWorkDbContext.AddWorkProcess(_workProcessFaker.WithId(workProcessId).AsExternal(workProcess.ExternalId).Generate());

        // Act
        var act = () => _handler.Handle(CreateCommand(workspaceId, RefusedAfter(items, new InvalidOperationException("broken"))), TestContext.Current.CancellationToken);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("broken");
        _fakeWorkDbContext.SaveChangesCallCount.Should().Be(1, "the full save batch was saved before the next read");
    }

    [Fact]
    public async Task InSaveBatches_GathersBatchesUntilASaveIsFull()
    {
        // Arrange
        var source = Batches([.. ExternalItems(1200).Chunk(200).Select(c => c.ToList())]);

        // Act
        var saves = await SyncExternalWorkItemsCommandHandler.InSaveBatches(source, 1000).ToListAsync(TestContext.Current.CancellationToken);

        // Assert
        saves.Select(s => s.Count).Should().Equal(1000, 200);
    }

    [Fact]
    public async Task InSaveBatches_PassesALargerBatchThroughWhole()
    {
        // Arrange
        var source = Batches(ExternalItems(1500));

        // Act
        var saves = await SyncExternalWorkItemsCommandHandler.InSaveBatches(source, 1000).ToListAsync(TestContext.Current.CancellationToken);

        // Assert
        saves.Select(s => s.Count).Should().Equal(1500);
    }

    [Fact]
    public async Task InSaveBatches_WithNoBatches_GivesNoSave()
    {
        // Arrange
        var source = Batches();

        // Act
        var saves = await SyncExternalWorkItemsCommandHandler.InSaveBatches(source, 1000).ToListAsync(TestContext.Current.CancellationToken);

        // Assert
        saves.Should().BeEmpty();
    }

    #region Helper Methods

    private SyncExternalWorkItemsCommand CreateCommand(
        Guid workspaceId,
        List<IExternalWorkItem> workItems,
        Dictionary<Guid, Guid?>? teamMappings = null,
        Dictionary<string, Guid>? iterationMappings = null,
        Guid? connectionId = null)
    {
        // No items is no batch at all, as the source sends it.
        var batches = workItems.Count == 0 ? Batches() : Batches(workItems);
        return CreateCommand(workspaceId, batches, teamMappings, iterationMappings, connectionId);
    }

    private SyncExternalWorkItemsCommand CreateCommand(
        Guid workspaceId,
        IAsyncEnumerable<IReadOnlyList<IExternalWorkItem>> batches,
        Dictionary<Guid, Guid?>? teamMappings = null,
        Dictionary<string, Guid>? iterationMappings = null,
        Guid? connectionId = null)
    {
        return new SyncExternalWorkItemsCommand(
            connectionId ?? _connectionId,
            Connector.AzureDevOps,
            workspaceId,
            batches,
            teamMappings ?? [],
            iterationMappings ?? []);
    }

    /// <summary>The items as the source sends them, one batch per list.</summary>
    private static IAsyncEnumerable<IReadOnlyList<IExternalWorkItem>> Batches(params List<IExternalWorkItem>[] batches) =>
        batches.Select(b => (IReadOnlyList<IExternalWorkItem>)b).ToAsyncEnumerable();

    /// <summary>The items in one batch, when there are any, then a read that throws <paramref name="refusal"/>.</summary>
    private static async IAsyncEnumerable<IReadOnlyList<IExternalWorkItem>> RefusedAfter(List<IExternalWorkItem> items, Exception refusal)
    {
        if (items.Count > 0)
            yield return items;

        await Task.Yield();
        throw refusal;
    }

    /// <summary><paramref name="count"/> valid User Story items, external ids from 1.</summary>
    private List<IExternalWorkItem> ExternalItems(int count) =>
        [.. Enumerable.Range(1, count).Select(id => (IExternalWorkItem)new ExternalWorkItemFaker(_clock.GetCurrentInstant(), _clock.GetCurrentInstant())
            .WithId(id).WithWorkType("User Story").WithWorkStatus("New").Generate())];

    /// <summary>
    /// A work type in Work and in the engine: its record type has an entry, with a one-status workflow, in the
    /// managed scheme of a process with a new external id, which the test gives its work process.
    /// </summary>
    private SeededProcess CreateWorkProcessWithSchemes(string workTypeName, string workStatusName)
    {
        WorkWorkflowOwners.Register();
        var now = _clock.GetCurrentInstant();
        var ownerType = WorkWorkflowOwners.WorkItem.Key;
        var externalId = Guid.NewGuid();

        var recordType = RecordType.CreateManaged(ownerType, workTypeName, workTypeName, EventActor.System, now).Value;
        WorkType workType = new WorkTypeFaker().WithName(workTypeName).Generate();
        workType.LinkRecordType(recordType.Id);
        _fakeWorkDbContext.AddWorkType(workType);

        // The engine's copy of the type's workflow, which the handler resolves statuses from.
        var engineWorkflow = StatusWorkflow.CreateManaged($"{workTypeName} workflow", ownerType, "key",
            [new SourceStatus("state-1", workStatusName, StatusCategory.Proposed)], EventActor.System, now).Value;
        _engineSchemes.Add(StatusWorkflowScheme.CreateManaged(ownerType, "Process", ManagedWorkflowKeys.Scheme(externalId),
            engineWorkflow, EventActor.System, now, [(recordType, engineWorkflow)]).Value);
        _statusResolver
            .Setup(r => r.ForRecordType(ownerType, It.IsAny<WorkflowScopeChain>(), recordType.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ResolvedWorkflow(engineWorkflow, new WorkflowSource(null, IsRecordTypeEntry: true)));

        return new SeededProcess(externalId, workType);
    }

    /// <summary>The external id to give the work process, and its one work type.</summary>
    private sealed record SeededProcess(Guid ExternalId, WorkType WorkType);

    #endregion
}
