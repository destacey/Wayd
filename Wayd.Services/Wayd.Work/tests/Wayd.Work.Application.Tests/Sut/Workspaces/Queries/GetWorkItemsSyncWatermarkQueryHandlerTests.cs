using AwesomeAssertions;
using NodaTime;
using Wayd.Common.Application.Requests.WorkManagement.Queries;
using Wayd.Work.Application.Tests.Infrastructure;
using Wayd.Work.Application.Workspaces.Queries;
using Wayd.Work.Domain.Tests.Data;
using Xunit;

namespace Wayd.Work.Application.Tests.Sut.Workspaces.Queries;

public sealed class GetWorkItemsSyncWatermarkQueryHandlerTests : IDisposable
{
    private static readonly Instant _recorded = Instant.FromUtc(2026, 11, 2, 14, 5);

    private readonly FakeWorkDbContext _fakeWorkDbContext = new();
    private readonly GetWorkItemsSyncWatermarkQueryHandler _handler;

    public GetWorkItemsSyncWatermarkQueryHandlerTests()
    {
        _handler = new GetWorkItemsSyncWatermarkQueryHandler(_fakeWorkDbContext);
    }

    public void Dispose()
    {
        _fakeWorkDbContext.Dispose();
    }

    [Fact]
    public async Task Handle_WhenRecorded_ReturnsTheRecordedPoint_EvenWithANewerItem()
    {
        // Arrange
        var workspace = new WorkspaceFaker().AsExternal().WithWorkItemsSyncedThrough(_recorded).Generate();
        _fakeWorkDbContext.AddWorkspace(workspace);
        _fakeWorkDbContext.AddWorkItem(new WorkItemFaker(workspace.Id).WithLastModified(_recorded.Plus(Duration.FromDays(1))).Generate());

        // Act
        var result = await _handler.Handle(new GetWorkItemsSyncWatermarkQuery(workspace.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(_recorded, "a sync that failed part way can have saved an item newer than one it never reached");
    }

    [Fact]
    public async Task Handle_WhenNoneRecorded_ReturnsTheNewestChangeAmongTheWorkspacesItems()
    {
        // Arrange
        var workspace = new WorkspaceFaker().AsExternal().Generate();
        var other = new WorkspaceFaker().AsExternal().Generate();
        _fakeWorkDbContext.AddWorkspaces([workspace, other]);
        _fakeWorkDbContext.AddWorkItems([
            new WorkItemFaker(workspace.Id).WithLastModified(_recorded.Minus(Duration.FromDays(1))).Generate(),
            new WorkItemFaker(workspace.Id).WithLastModified(_recorded).Generate(),
            new WorkItemFaker(other.Id).WithLastModified(_recorded.Plus(Duration.FromDays(1))).Generate(),
        ]);

        // Act
        var result = await _handler.Handle(new GetWorkItemsSyncWatermarkQuery(workspace.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(_recorded);
    }

    [Fact]
    public async Task Handle_WhenNoneRecorded_IgnoresItemsWaydMade()
    {
        // Arrange - a workspace built in Wayd and then adopted by a sync holds items whose change times are Wayd edits
        var workspace = new WorkspaceFaker().AsExternal().Generate();
        _fakeWorkDbContext.AddWorkspace(workspace);
        _fakeWorkDbContext.AddWorkItems([
            new WorkItemFaker(workspace.Id).WithExternalId(null).WithLastModified(_recorded.Plus(Duration.FromDays(1))).Generate(),
            new WorkItemFaker(workspace.Id).WithExternalId(42).WithLastModified(_recorded).Generate(),
        ]);

        // Act
        var result = await _handler.Handle(new GetWorkItemsSyncWatermarkQuery(workspace.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(_recorded);
    }

    [Fact]
    public async Task Handle_WhenNoneRecordedAndOnlyItemsWaydMade_ReturnsNull()
    {
        // Arrange
        var workspace = new WorkspaceFaker().AsExternal().Generate();
        _fakeWorkDbContext.AddWorkspace(workspace);
        _fakeWorkDbContext.AddWorkItem(new WorkItemFaker(workspace.Id).WithExternalId(null).WithLastModified(_recorded).Generate());

        // Act
        var result = await _handler.Handle(new GetWorkItemsSyncWatermarkQuery(workspace.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeNull("the adopted workspace's first sync must read every item the source has");
    }

    [Fact]
    public async Task Handle_WhenNoneRecordedAndNoItems_ReturnsNull()
    {
        // Arrange
        var workspace = new WorkspaceFaker().AsExternal().Generate();
        _fakeWorkDbContext.AddWorkspace(workspace);

        // Act
        var result = await _handler.Handle(new GetWorkItemsSyncWatermarkQuery(workspace.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeNull();
    }

    [Fact]
    public async Task Handle_ForAnUnmanagedWorkspace_Fails()
    {
        // Arrange
        var workspace = new WorkspaceFaker().WithWorkItemsSyncedThrough(_recorded).Generate();
        _fakeWorkDbContext.AddWorkspace(workspace);

        // Act
        var result = await _handler.Handle(new GetWorkItemsSyncWatermarkQuery(workspace.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_ForAWorkspaceThatDoesNotExist_Fails()
    {
        // Arrange
        var workspaceId = Guid.CreateVersion7();

        // Act
        var result = await _handler.Handle(new GetWorkItemsSyncWatermarkQuery(workspaceId), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
    }
}
