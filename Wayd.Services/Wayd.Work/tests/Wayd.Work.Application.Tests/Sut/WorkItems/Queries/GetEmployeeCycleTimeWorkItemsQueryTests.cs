using AwesomeAssertions;
using NodaTime;
using Wayd.Common.Domain.StatusWorkflows.Enums;
using Wayd.Common.Models;
using Wayd.Tests.Shared;
using Wayd.Work.Application.Tests.Infrastructure;
using Wayd.Work.Application.WorkItems.Queries;
using Wayd.Work.Domain.Models;
using Wayd.Work.Domain.Tests.Data;
using Xunit;

namespace Wayd.Work.Application.Tests.Sut.WorkItems.Queries;

public sealed class GetEmployeeCycleTimeWorkItemsQueryTests : IDisposable
{
    private static readonly LocalDate From = new(2026, 9, 1);
    private static readonly LocalDate To = new(2026, 9, 30);

    private readonly FakeWorkDbContext _context = new();
    private readonly Guid _employeeId = Guid.NewGuid();
    private readonly Workspace _workspace = new WorkspaceFaker().AsExternal().WithKey(new WorkspaceKey("TEST")).Generate();
    private readonly WorkType _story = new WorkTypeFaker().AsStory().Generate();
    private readonly WorkType _feature = new WorkTypeFaker().AsFeature().Generate();

    // 09:00 UTC on the 29th is 23:00 on the 28th in Honolulu, so the UTC and system days differ.
    private readonly TestingSystemCalendar _calendar = new(
        new TestingDateTimeProvider(new DateTime(2026, 11, 29, 9, 0, 0, DateTimeKind.Utc)),
        "Pacific/Honolulu");

    private int _nextNumber = 1;

    public GetEmployeeCycleTimeWorkItemsQueryTests()
    {
        MapsterTestConfiguration.Ensure();
    }

    public void Dispose() => _context.Dispose();

    private GetEmployeeCycleTimeWorkItemsQueryHandler Handler() => new(_context, _calendar);

    private WorkItem AddItem(
        Instant done,
        StatusCategory statusCategory = StatusCategory.Done,
        WorkType? type = null,
        Guid? assignedToId = null)
    {
        var item = new WorkItemFaker()
            .WithWorkspace(_workspace)
            .WithKey(new WorkItemKey(_workspace.Key, _nextNumber++))
            .WithType(type ?? _story)
            .WithAssignedToId(assignedToId ?? _employeeId)
            .WithStatusCategory(statusCategory)
            .WithDoneTimestamp(done)
            .Generate();

        _context.AddWorkItem(item);
        return item;
    }

    [Fact]
    public async Task Handle_CountsTheRangeInTheSystemTimeZone()
    {
        // Arrange — Honolulu is UTC−10:00, so its September runs from 10:00 UTC on the 1st to 10:00 UTC on October 1st
        var first = AddItem(Instant.FromUtc(2026, 9, 1, 10, 0));
        var last = AddItem(Instant.FromUtc(2026, 10, 1, 9, 59));
        AddItem(Instant.FromUtc(2026, 9, 1, 9, 59));
        AddItem(Instant.FromUtc(2026, 10, 1, 10, 0));

        // Act
        var result = await Handler().Handle(new GetEmployeeCycleTimeWorkItemsQuery(_employeeId, From, To), TestContext.Current.CancellationToken);

        // Assert
        var report = result.Value;
        report.TimeZone.Should().Be("Pacific/Honolulu");
        report.From.Should().Be(From);
        report.To.Should().Be(To);
        report.WorkItems.Select(w => w.Id).Should().BeEquivalentTo([first.Id, last.Id]);
    }

    [Fact]
    public async Task Handle_ReturnsOnlyDoneRequirementItemsAssignedToTheEmployee()
    {
        // Arrange
        var done = Instant.FromUtc(2026, 9, 15, 12, 0);
        var expected = AddItem(done);
        AddItem(done, StatusCategory.Removed);
        AddItem(done, type: _feature);
        AddItem(done, assignedToId: Guid.NewGuid());

        // Act
        var result = await Handler().Handle(new GetEmployeeCycleTimeWorkItemsQuery(_employeeId, From, To), TestContext.Current.CancellationToken);

        // Assert
        result.Value.WorkItems.Select(w => w.Id).Should().Equal(expected.Id);
    }

    [Fact]
    public async Task Handle_NoDates_UsesTheNinetyDaysThroughTodayInTheSystemTimeZone()
    {
        // Act
        var result = await Handler().Handle(new GetEmployeeCycleTimeWorkItemsQuery(_employeeId), TestContext.Current.CancellationToken);

        // Assert
        result.Value.To.Should().Be(new LocalDate(2026, 11, 28));
        result.Value.From.Should().Be(new LocalDate(2026, 8, 30));
    }

    [Fact]
    public async Task Handle_EndingAfterTodayInTheSystemTimeZone_Fails()
    {
        // Arrange — the 29th is today in UTC but tomorrow in Honolulu
        var today = new LocalDate(2026, 11, 28);
        var todayInUtc = new LocalDate(2026, 11, 29);

        // Act
        var allowed = await Handler().Handle(new GetEmployeeCycleTimeWorkItemsQuery(_employeeId, From, today), TestContext.Current.CancellationToken);
        var refused = await Handler().Handle(new GetEmployeeCycleTimeWorkItemsQuery(_employeeId, From, todayInUtc), TestContext.Current.CancellationToken);

        // Assert
        allowed.IsSuccess.Should().BeTrue();
        refused.IsFailure.Should().BeTrue();
        refused.Error.Should().Be("The end date must not be in the future.");
    }
}
