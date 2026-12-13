using CSharpFunctionalExtensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Interfaces.ExternalWork;
using Wayd.Common.Application.Requests.WorkManagement.Commands;
using Wayd.Common.Application.StatusWorkflows;
using Wayd.Common.Domain.AppIntegrations;
using Wayd.Common.Domain.Enums.AppIntegrations;
using Wayd.Common.Domain.Models;
using Wayd.Common.Domain.StatusWorkflows;
using Wayd.Common.Domain.StatusWorkflows.Enums;
using Wayd.Common.Models;
using Wayd.Infrastructure.Persistence.Context;
using Wayd.Work.Application.WorkItems.Commands;
using Wayd.Work.Domain.Models;
using Wayd.Work.IntegrationTests.Infrastructure;

namespace Wayd.Work.IntegrationTests.Sut;

/// <summary>
/// Runs against real SQL Server because moving an item between workspaces depends on what the
/// database and change tracker do: the item is found through its old workspace's system id, its
/// key changes under a unique index, and the history rows keyed to its id must survive.
/// </summary>
[Collection(SqlServerTestCollection.Name)]
public sealed class SyncExternalWorkItemsCommandHandlerTests(SqlServerDbContextFixture fixture)
{
    private const string SystemId = "work-item-move-test";
    private const string WorkTypeName = WorkItemHistorySeeder.WorkTypeName;
    private const string NewStatusName = "Move New";
    private const string ActiveStatusName = "Move Active";
    private const string ResolvedStatusName = "Move Resolved";
    private const int ExternalWorkItemId = 701;
    private const string PersonExternalId = "4b8e2d61-0f93-4c7a-a5d2-6e1f9c30b874";
    private static readonly Guid ConnectionId = Guid.NewGuid();
    private static readonly Instant Created = Instant.FromUtc(2026, 3, 2, 9, 0);
    private static readonly Instant MovedAt = Instant.FromUtc(2026, 3, 9, 9, 0);

    private readonly SqlServerDbContextFixture _fixture = fixture;

    [Fact]
    public async Task Handle_AnItemThatMovedFromAnotherWorkspace_MovesItKeepingItsIdAndHistory()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await _fixture.ResetWorkData(ct);
        var (fromWorkspaceId, toWorkspaceId, _, toWorkflow) = await SeedTwoWorkspacesWithWorkflow(ct);
        await Sync(fromWorkspaceId, Item(NewStatusName, Created), ct);
        var workItemId = await IdOf(ExternalWorkItemId, ct);
        await SyncHistory(fromWorkspaceId, ct);

        // Act
        await Sync(toWorkspaceId, Item(ActiveStatusName, MovedAt, title: "Moved title"), ct);

        // Assert
        await using var verify = new WaydDbContextAccessor(_fixture);
        var items = await verify.Context.WorkItems.AsNoTracking()
            .Where(w => w.ExternalId == ExternalWorkItemId)
            .ToListAsync(ct);
        var item = items.Should().ContainSingle().Subject;
        item.Id.Should().Be(workItemId);
        item.WorkspaceId.Should().Be(toWorkspaceId);
        item.Key.ToString().Should().Be($"MOVETO-{ExternalWorkItemId}");
        item.Title.Should().Be("Moved title");
        item.StatusCategory.Should().Be(StatusCategory.Active);
        item.StatusName.Should().Be(ActiveStatusName);
        item.StatusWorkflowId.Should().Be(toWorkflow.Id, "the type follows the new workspace's workflow");
        item.StatusId.Should().Be(toWorkflow.Status(ActiveStatusName).Id);
        item.LastModified.Should().Be(MovedAt);

        var history = await verify.Context.WorkItemStateHistory.AsNoTracking()
            .Where(h => h.WorkItemId == workItemId)
            .ToListAsync(ct);
        history.Should().ContainSingle().Which.WorkspaceId.Should().Be(fromWorkspaceId);
        (await verify.Context.WorkItemSourceRevisions.CountAsync(r => r.WorkItemId == workItemId, ct)).Should().Be(1);
    }

    [Fact]
    public async Task Handle_RichText_IsStoredWholeAndReplacedByTheNextSync()
    {
        // Arrange - longer than any bounded column, so a length limit would truncate or fail the save
        var ct = TestContext.Current.CancellationToken;
        await _fixture.ResetWorkData(ct);
        var (workspaceId, _) = await SeedTwoWorkspaces(ct);
        var longDescription = string.Concat(Enumerable.Repeat("A long *description*. ", 500));
        await Sync(workspaceId, Item(NewStatusName, Created) with
        {
            Description = longDescription,
            AcceptanceCriteria = "- It works",
            ReproSteps = "1. Open it",
        }, ct);

        await using (var stored = new WaydDbContextAccessor(_fixture))
        {
            var extended = await stored.Context.WorkItems.AsNoTracking()
                .Where(w => w.ExternalId == ExternalWorkItemId)
                .Select(w => w.ExtendedProps)
                .SingleAsync(ct);
            extended!.Description.Should().Be(longDescription);
            extended.AcceptanceCriteria.Should().Be("- It works");
            extended.ReproSteps.Should().Be("1. Open it");
        }

        // Act
        await Sync(workspaceId, Item(NewStatusName, MovedAt) with { Description = "Shorter" }, ct);

        // Assert
        await using var verify = new WaydDbContextAccessor(_fixture);
        var updated = await verify.Context.WorkItems.AsNoTracking()
            .Where(w => w.ExternalId == ExternalWorkItemId)
            .Select(w => w.ExtendedProps)
            .SingleAsync(ct);
        updated!.Description.Should().Be("Shorter");
        updated.AcceptanceCriteria.Should().BeNull("the source no longer reports it");
        updated.ReproSteps.Should().BeNull();
    }

    [Fact]
    public async Task Handle_TheOldWorkspaceSyncingAfterTheMove_LeavesTheItemInTheNewWorkspace()
    {
        // Arrange — the old project's next sync no longer returns the item, but other items it
        // still holds go through the handler
        var ct = TestContext.Current.CancellationToken;
        await _fixture.ResetWorkData(ct);
        var (fromWorkspaceId, toWorkspaceId) = await SeedTwoWorkspaces(ct);
        await Sync(fromWorkspaceId, Item(NewStatusName, Created), ct);
        await Sync(toWorkspaceId, Item(ActiveStatusName, MovedAt), ct);

        // Act
        await Sync(fromWorkspaceId, Item(NewStatusName, MovedAt, id: ExternalWorkItemId + 1), ct);

        // Assert
        await using var verify = new WaydDbContextAccessor(_fixture);
        var moved = await verify.Context.WorkItems.AsNoTracking().SingleAsync(w => w.ExternalId == ExternalWorkItemId, ct);
        moved.WorkspaceId.Should().Be(toWorkspaceId);
        var other = await verify.Context.WorkItems.AsNoTracking().SingleAsync(w => w.ExternalId == ExternalWorkItemId + 1, ct);
        other.WorkspaceId.Should().Be(fromWorkspaceId);
    }

    [Fact]
    public async Task Handle_ANewItem_TakesTheStatusOfItsTypesWorkflowInTheWorkspace()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await _fixture.ResetWorkData(ct);
        var (fromWorkspaceId, _, workflow, _) = await SeedTwoWorkspacesWithWorkflow(ct);

        // Act
        await Sync(fromWorkspaceId, Item(ActiveStatusName.ToUpperInvariant(), Created), ct);

        // Assert
        await using var verify = new WaydDbContextAccessor(_fixture);
        var item = await verify.Context.WorkItems.AsNoTracking().SingleAsync(w => w.ExternalId == ExternalWorkItemId, ct);
        var status = workflow.Status(ActiveStatusName);
        item.StatusId.Should().Be(status.Id);
        item.StatusWorkflowId.Should().Be(workflow.Id);
        item.StatusName.Should().Be(ActiveStatusName, "the item stores the workflow's name, not the source's spelling");
        item.StatusCategory.Should().Be(StatusCategory.Active);
    }

    [Fact]
    public async Task Handle_AStatusTheWorkflowRetired_StillApplies()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await _fixture.ResetWorkData(ct);
        var (fromWorkspaceId, _, workflow, _) = await SeedTwoWorkspacesWithWorkflow(ct);

        // Act
        await Sync(fromWorkspaceId, Item(ResolvedStatusName, Created), ct);

        // Assert
        await using var verify = new WaydDbContextAccessor(_fixture);
        var item = await verify.Context.WorkItems.AsNoTracking().SingleAsync(w => w.ExternalId == ExternalWorkItemId, ct);
        item.StatusId.Should().Be(workflow.Status(ResolvedStatusName).Id);
        item.StatusCategory.Should().Be(StatusCategory.Done);
    }

    [Fact]
    public async Task Handle_AStatusTheWorkflowDoesNotHave_SkipsTheItem()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await _fixture.ResetWorkData(ct);
        var (fromWorkspaceId, _) = await SeedTwoWorkspaces(ct);

        // Act
        await Sync(fromWorkspaceId, Item("Not A Status", Created), ct);

        // Assert
        await using var verify = new WaydDbContextAccessor(_fixture);
        (await verify.Context.WorkItems.AnyAsync(w => w.ExternalId == ExternalWorkItemId, ct)).Should().BeFalse();
    }

    // The person no longer reports an address, so the sync returns their automatic match to the review queue. An
    // admin maps them after the sync read the row and before it saved it: the decision must survive the save.
    [Fact]
    public async Task Handle_ADecisionSavedWhileTheSyncResolvesIdentities_IsKept()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await _fixture.ResetWorkData(ct);
        var (fromWorkspaceId, _) = await SeedTwoWorkspaces(ct);
        var matchedId = await IdentityDecisionRace.SeedEmployee(_fixture, "Avery", "Chen", "E-4471", ct);
        var decidedId = await IdentityDecisionRace.SeedEmployee(_fixture, "Blake", "Okafor", "E-5102", ct);
        var mappingId = await IdentityDecisionRace.SeedAutoMatched(_fixture, IdentityScope(), PersonExternalId, matchedId, Created, ct);

        // Act
        await Sync(fromWorkspaceId, Item(NewStatusName, Created) with { AssignedTo = new UserRef(PersonExternalId) }, ct,
            context => IdentityDecisionRace.BeforeSaving<ExternalIdentityMapping>(context, EntityState.Modified,
                () => IdentityDecisionRace.Decide(_fixture, mappingId, decidedId, MovedAt, ct)));

        // Assert
        await using var verify = new WaydDbContextAccessor(_fixture);
        var mapping = await verify.Context.ExternalIdentityMappings.AsNoTracking().SingleAsync(m => m.Id == mappingId, ct);
        mapping.Status.Should().Be(ExternalIdentityMappingStatus.ManuallyMapped);
        mapping.EmployeeId.Should().Be(decidedId);
        var item = await verify.Context.WorkItems.AsNoTracking().SingleAsync(w => w.ExternalId == ExternalWorkItemId, ct);
        item.AssignedToId.Should().Be(decidedId);
    }

    // A decision and its repoint can both finish between the sync's resolution of a person and its save of the
    // items, when the repoint finds nothing to change: the items must still end up with the decided employee.
    [Fact]
    public async Task Handle_ADecisionRepointedBeforeTheItemsAreSaved_IsApplied()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await _fixture.ResetWorkData(ct);
        var (fromWorkspaceId, _) = await SeedTwoWorkspaces(ct);
        var matchedId = await IdentityDecisionRace.SeedEmployee(_fixture, "Avery", "Chen", "E-4471", ct);
        var decidedId = await IdentityDecisionRace.SeedEmployee(_fixture, "Blake", "Okafor", "E-5102", ct);
        var mappingId = await IdentityDecisionRace.SeedAutoMatched(_fixture, IdentityScope(), PersonExternalId, matchedId, Created, ct);
        await IdentityDecisionRace.Decide(_fixture, mappingId, matchedId, Created, ct);

        // Act
        await Sync(fromWorkspaceId, Item(NewStatusName, Created) with { AssignedTo = new UserRef(PersonExternalId) }, ct,
            context => IdentityDecisionRace.BeforeSaving<WorkItem>(context, EntityState.Added, async () =>
            {
                await IdentityDecisionRace.Decide(_fixture, mappingId, decidedId, MovedAt, ct);
                await IdentityDecisionRace.Repoint(_fixture, PersonExternalId, ct);
            }));

        // Assert
        await using var verify = new WaydDbContextAccessor(_fixture);
        var item = await verify.Context.WorkItems.AsNoTracking().SingleAsync(w => w.ExternalId == ExternalWorkItemId, ct);
        item.AssignedToId.Should().Be(decidedId);
    }

    // Each attempt re-reads the mapping, so only a decision that keeps changing it can make the sync give up.
    [Fact]
    public async Task Handle_DecisionsSavedWhileEveryAttemptResolves_FailsTheSyncAndKeepsTheLastDecision()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await _fixture.ResetWorkData(ct);
        var (fromWorkspaceId, _) = await SeedTwoWorkspaces(ct);
        var matchedId = await IdentityDecisionRace.SeedEmployee(_fixture, "Avery", "Chen", "E-4471", ct);
        var decidedId = await IdentityDecisionRace.SeedEmployee(_fixture, "Blake", "Okafor", "E-5102", ct);
        var mappingId = await IdentityDecisionRace.SeedAutoMatched(_fixture, IdentityScope(), PersonExternalId, matchedId, Created, ct);

        // Act
        var act = () => RunSync(fromWorkspaceId, Item(NewStatusName, Created) with { AssignedTo = new UserRef(PersonExternalId) }, ct,
            context => IdentityDecisionRace.BeforeEverySave<ExternalIdentityMapping>(context, EntityState.Modified,
                run => IdentityDecisionRace.Decide(_fixture, mappingId, run % 2 == 0 ? decidedId : matchedId, MovedAt, ct)));

        // Assert
        await act.Should().ThrowAsync<DbUpdateConcurrencyException>();

        await using var verify = new WaydDbContextAccessor(_fixture);
        var mapping = await verify.Context.ExternalIdentityMappings.AsNoTracking().SingleAsync(m => m.Id == mappingId, ct);
        mapping.Status.Should().Be(ExternalIdentityMappingStatus.ManuallyMapped);
        mapping.EmployeeId.Should().Be(decidedId, "the third decision, the last of three attempts, is kept");
        (await verify.Context.WorkItems.AnyAsync(w => w.ExternalId == ExternalWorkItemId, ct)).Should().BeFalse();
    }

    // A decision whose repoint finished before the first save batch was written leaves that batch with the employee
    // resolved before it; a later batch resolves the person to the decided one. The catch-up must still repoint the
    // first batch's items, though the later resolution already matches the mapping.
    [Fact]
    public async Task Handle_APersonResolvedDifferentlyInALaterSaveBatch_EndsWithTheDecidedEmployeeOnEveryItem()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await _fixture.ResetWorkData(ct);
        var (fromWorkspaceId, _) = await SeedTwoWorkspaces(ct);
        var matchedId = await IdentityDecisionRace.SeedEmployee(_fixture, "Avery", "Chen", "E-4471", ct);
        var decidedId = await IdentityDecisionRace.SeedEmployee(_fixture, "Blake", "Okafor", "E-5102", ct);
        var mappingId = await IdentityDecisionRace.SeedAutoMatched(_fixture, IdentityScope(), PersonExternalId, matchedId, Created, ct);
        var firstSave = Enumerable.Range(1, SyncExternalWorkItemsCommandHandler.SaveBatchSize)
            .Select(id => (IExternalWorkItem)(Item(NewStatusName, Created, id) with { AssignedTo = new UserRef(PersonExternalId) }))
            .ToList();
        var later = Item(NewStatusName, Created, SyncExternalWorkItemsCommandHandler.SaveBatchSize + 1) with { AssignedTo = new UserRef(PersonExternalId) };

        async IAsyncEnumerable<IReadOnlyList<IExternalWorkItem>> DecidedBetweenSaves()
        {
            yield return firstSave;
            await IdentityDecisionRace.Decide(_fixture, mappingId, decidedId, MovedAt, ct);
            yield return [later];
        }

        // Act
        var result = await RunSync(fromWorkspaceId, DecidedBetweenSaves(), ct);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        await using var verify = new WaydDbContextAccessor(_fixture);
        var assignees = await verify.Context.WorkItems.AsNoTracking()
            .Where(w => w.WorkspaceId == fromWorkspaceId)
            .Select(w => w.AssignedToId)
            .ToListAsync(ct);
        assignees.Should().HaveCount(SyncExternalWorkItemsCommandHandler.SaveBatchSize + 1).And.AllBeEquivalentTo(decidedId);
    }

    private async Task Sync(Guid workspaceId, IExternalWorkItem workItem, CancellationToken ct, Action<WaydDbContext>? beforeHandling = null)
    {
        var result = await RunSync(workspaceId, workItem, ct, beforeHandling);

        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
    }

    private Task<Result> RunSync(Guid workspaceId, IExternalWorkItem workItem, CancellationToken ct, Action<WaydDbContext>? beforeHandling = null) =>
        RunSync(workspaceId, ExternalWorkItemBatches.OneBatch(workItem), ct, beforeHandling);

    private async Task<Result> RunSync(Guid workspaceId, IAsyncEnumerable<IReadOnlyList<IExternalWorkItem>> batches, CancellationToken ct, Action<WaydDbContext>? beforeHandling = null)
    {
        await using var accessor = new WaydDbContextAccessor(_fixture);
        beforeHandling?.Invoke(accessor.Context);
        var dateTimeProvider = new Mock<IDateTimeProvider>();
        dateTimeProvider.SetupGet(p => p.Now).Returns(MovedAt);
        var handler = new SyncExternalWorkItemsCommandHandler(accessor.Context, accessor.Context, new StatusResolver(accessor.Context), dateTimeProvider.Object, NullLogger<SyncExternalWorkItemsCommandHandler>.Instance);

        return await handler.Handle(new SyncExternalWorkItemsCommand(ConnectionId, Connector.AzureDevOps, workspaceId, batches, [], []), ct);
    }

    private async Task SyncHistory(Guid workspaceId, CancellationToken ct)
    {
        await using var accessor = new WaydDbContextAccessor(_fixture);
        var dateTimeProvider = new Mock<IDateTimeProvider>();
        dateTimeProvider.SetupGet(p => p.Now).Returns(MovedAt);
        var handler = new SyncExternalWorkItemHistoryCommandHandler(accessor.Context, accessor.Context, new StatusResolver(accessor.Context), dateTimeProvider.Object, NullLogger<SyncExternalWorkItemHistoryCommandHandler>.Instance);

        var revisions = new List<IExternalWorkItemRevision> { new ExternalRevision(ExternalWorkItemId, 1, Created, WorkTypeName, NewStatusName) };
        var result = await handler.Handle(new SyncExternalWorkItemHistoryCommand(ConnectionId, workspaceId, revisions, "token-1", false, null), ct);

        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
    }

    private async Task<Guid> IdOf(int externalId, CancellationToken ct)
    {
        await using var accessor = new WaydDbContextAccessor(_fixture);
        return await accessor.Context.WorkItems.Where(w => w.ExternalId == externalId).Select(w => w.Id).SingleAsync(ct);
    }

    /// <summary>
    /// Two managed workspaces in one source system sharing a process whose one work type follows an engine
    /// workflow with <see cref="NewStatusName"/> (Proposed), <see cref="ActiveStatusName"/> (Active) and the
    /// retired <see cref="ResolvedStatusName"/> (Done), a workflow of its own in each.
    /// </summary>
    private async Task<(Guid From, Guid To)> SeedTwoWorkspaces(CancellationToken ct)
    {
        var (from, to, _, _) = await SeedTwoWorkspacesWithWorkflow(ct);
        return (from, to);
    }

    /// <inheritdoc cref="SeedTwoWorkspaces"/>
    private async Task<(Guid From, Guid To, StatusWorkflow FromWorkflow, StatusWorkflow ToWorkflow)> SeedTwoWorkspacesWithWorkflow(CancellationToken ct)
    {
        // A work type level is created only through SQL: its domain factory is internal.
        await WorkItemHistorySeeder.EnsureWorkType(_fixture, ct);

        await using var accessor = new WaydDbContextAccessor(_fixture);
        var context = accessor.Context;

        var workProcess = WorkProcess.CreateExternal("Move Process", null, Connector.AzureDevOps, Guid.NewGuid(), SqlServerDbContextFixture.FixedNow);
        context.WorkProcesses.Add(workProcess);
        await context.SaveChangesAsync(ct);

        var from = ExternalWorkspace("MOVEFROM", workProcess.Id);
        var to = ExternalWorkspace("MOVETO", workProcess.Id);
        context.Workspaces.AddRange(from, to);
        await context.SaveChangesAsync(ct);

        SourceStatus[] statuses =
        [
            new("move-new", NewStatusName, StatusCategory.Proposed),
            new("move-active", ActiveStatusName, StatusCategory.Active),
            new("move-resolved", ResolvedStatusName, StatusCategory.Done, IsHidden: true),
        ];
        var fromWorkflow = await WorkItemWorkflowSeeder.Seed(_fixture, WorkTypeName, [from.Id], statuses, ct, processOf: from.Id);
        var toWorkflow = await WorkItemWorkflowSeeder.Seed(_fixture, WorkTypeName, [to.Id], statuses, ct);

        return (from.Id, to.Id, fromWorkflow, toWorkflow);
    }

    /// <summary>The scope the sync reads mappings in: the workspaces' system, reached through the test's connection.</summary>
    private static ExternalIdentityScope IdentityScope() => new(Connector.AzureDevOps, SystemId, ConnectionId);

    private static Workspace ExternalWorkspace(string key, Guid workProcessId) =>
        Workspace.CreateExternal(new WorkspaceKey(key), $"{key} Workspace", null,
            OwnershipInfo.CreateExternalOwned(Connector.AzureDevOps, SystemId, Guid.NewGuid().ToString()),
            workProcessId, SqlServerDbContextFixture.FixedNow);

    private static ExternalWorkItem Item(string status, Instant lastModified, int id = ExternalWorkItemId, string title = "Movable item") =>
        new(id, title, WorkTypeName, status, Created, lastModified);

    private sealed record ExternalWorkItem(int Id, string Title, string WorkType, string WorkStatus, Instant Created, Instant LastModified) : IExternalWorkItem
    {
        public int? ParentId => null;
        public IExternalUserRef? AssignedTo { get; init; }
        public IExternalUserRef? CreatedBy => null;
        public IExternalUserRef? LastModifiedBy => null;
        public int? Priority => null;
        public double StackRank => 1;
        public Instant? ActivatedTimestamp => null;
        public Instant? DoneTimestamp => null;
        public Guid? TeamId { get; set; }
        public string? ExternalTeamIdentifier => null;
        public int? IterationId => null;
        public double? StoryPoints => null;
        public double? Effort => null;
        public double? Size => null;
        public IReadOnlyCollection<string> Tags => [];
        public string? Description { get; init; }
        public string? AcceptanceCriteria { get; init; }
        public string? ReproSteps { get; init; }
    }

    /// <summary>A person who reports no address, so the sync can match them to no one by it.</summary>
    private sealed record UserRef(string ExternalId) : IExternalUserRef
    {
        public string? Email => null;
        public string? DisplayName => "Avery Chen";
        public string? Handle => null;
    }

    private sealed record ExternalRevision(int WorkItemId, int Revision, Instant Changed, string WorkType, string WorkStatus) : IExternalWorkItemRevision
    {
        public int? IterationId => null;
        public string? TeamKey => null;
        public IExternalUserRef? AssignedTo => null;
        public double? StoryPoints => null;
        public double? Effort => null;
        public double? Size => null;
    }
}
