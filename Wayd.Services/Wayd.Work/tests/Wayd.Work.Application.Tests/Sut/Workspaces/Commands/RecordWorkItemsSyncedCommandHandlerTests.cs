using AwesomeAssertions;
using NodaTime;
using Wayd.Common.Application.Requests.WorkManagement.Commands;
using Wayd.Work.Application.Tests.Infrastructure;
using Wayd.Work.Application.Workspaces.Commands;
using Wayd.Work.Domain.Tests.Data;
using Xunit;

namespace Wayd.Work.Application.Tests.Sut.Workspaces.Commands;

public sealed class RecordWorkItemsSyncedCommandHandlerTests : IDisposable
{
    private static readonly Instant _recorded = Instant.FromUtc(2026, 11, 2, 14, 5);

    private readonly FakeWorkDbContext _fakeWorkDbContext = new();
    private readonly RecordWorkItemsSyncedCommandHandler _handler;

    public RecordWorkItemsSyncedCommandHandlerTests()
    {
        _handler = new RecordWorkItemsSyncedCommandHandler(_fakeWorkDbContext);
    }

    public void Dispose()
    {
        _fakeWorkDbContext.Dispose();
    }

    [Fact]
    public async Task Handle_WhenLater_RecordsThePointAndSaves()
    {
        // Arrange
        var workspace = new WorkspaceFaker().AsExternal().WithWorkItemsSyncedThrough(_recorded).Generate();
        _fakeWorkDbContext.AddWorkspace(workspace);
        var later = _recorded.Plus(Duration.FromHours(1));

        // Act
        var result = await _handler.Handle(new RecordWorkItemsSyncedCommand(workspace.Id, later), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        workspace.WorkItemsSyncedThrough.Should().Be(later);
        _fakeWorkDbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_WhenNotLater_SavesNothing()
    {
        // Arrange
        var workspace = new WorkspaceFaker().AsExternal().WithWorkItemsSyncedThrough(_recorded).Generate();
        _fakeWorkDbContext.AddWorkspace(workspace);

        // Act
        var result = await _handler.Handle(new RecordWorkItemsSyncedCommand(workspace.Id, _recorded.Minus(Duration.FromHours(1))), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        workspace.WorkItemsSyncedThrough.Should().Be(_recorded);
        _fakeWorkDbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ForAnUnmanagedWorkspace_Fails()
    {
        // Arrange
        var workspace = new WorkspaceFaker().Generate();
        _fakeWorkDbContext.AddWorkspace(workspace);

        // Act
        var result = await _handler.Handle(new RecordWorkItemsSyncedCommand(workspace.Id, _recorded), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        workspace.WorkItemsSyncedThrough.Should().BeNull();
        _fakeWorkDbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ForAWorkspaceThatDoesNotExist_Fails()
    {
        // Arrange
        var workspaceId = Guid.CreateVersion7();

        // Act
        var result = await _handler.Handle(new RecordWorkItemsSyncedCommand(workspaceId, _recorded), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        _fakeWorkDbContext.SaveChangesCallCount.Should().Be(0);
    }
}
