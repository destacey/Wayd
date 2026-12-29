using Microsoft.EntityFrameworkCore;
using Wayd.Common.Application.Models.Organizations;
using Wayd.Common.Domain.StatusWorkflows.Enums;
using Wayd.Tests.Shared;
using Wayd.Work.Application.WorkItems.Queries;
using Wayd.Work.IntegrationTests.Infrastructure;

namespace Wayd.Work.IntegrationTests.Sut;

/// <summary>
/// Holds each count shown on its own to the list it stands for. Runs against real SQL Server because both filter on
/// the work type's tier through navigations, which the fakes evaluate in memory.
/// </summary>
[Collection(SqlServerTestCollection.Name)]
public sealed class WorkItemCountQueriesTests(SqlServerDbContextFixture fixture)
{
    // Honolulu is UTC-10:00, so its days start at 10:00 UTC and the system day differs from the UTC day at Now.
    private static readonly Instant Now = Instant.FromUtc(2026, 9, 22, 9, 0);
    private static readonly Instant RangeStart = Instant.FromUtc(2026, 6, 23, 10, 0);
    private static readonly Instant RangeEnd = Instant.FromUtc(2026, 9, 22, 10, 0);

    private readonly SqlServerDbContextFixture _fixture = fixture;
    private readonly TestingSystemCalendar _calendar = new(new TestingDateTimeProvider(Now.ToDateTimeUtc()), "Pacific/Honolulu");

    [Fact]
    public async Task TeamBacklogCount_IsTheLengthOfTheTeamsBacklog()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        MapsterConfiguration.Ensure();
        var seeder = new ForecastSeeder(_fixture);
        await seeder.Reset(ct);
        var (teamId, code) = await seeder.AddTeam(ct);
        var (otherTeamId, _) = await seeder.AddTeam(ct);
        await seeder.AddItem(teamId, ct);
        await seeder.AddItem(teamId, ct, StatusCategory.Active);
        await seeder.AddItem(teamId, ct, StatusCategory.Done, done: Now);
        await seeder.AddItem(teamId, ct, StatusCategory.Removed);
        await seeder.AddItem(teamId, ct, epic: true);
        await seeder.AddItem(otherTeamId, ct);
        await using var accessor = new WaydDbContextAccessor(_fixture);

        // Act
        var byId = await new GetTeamBacklogCountQueryHandler(accessor.Context).Handle(new GetTeamBacklogCountQuery(teamId.ToString()), ct);
        var byCode = await new GetTeamBacklogCountQueryHandler(accessor.Context).Handle(new GetTeamBacklogCountQuery(code), ct);
        var unknown = await new GetTeamBacklogCountQueryHandler(accessor.Context).Handle(new GetTeamBacklogCountQuery(Guid.NewGuid().ToString()), ct);
        var list = await new GetTeamBacklogQueryHandler(accessor.Context).Handle(new GetTeamBacklogQuery(teamId.ToString()), ct);

        // Assert
        byId.Count.Should().Be(2);
        byCode.Count.Should().Be(2);
        unknown.Count.Should().Be(0);
        list.Value.Should().HaveCount(byId.Count);
    }

    [Fact]
    public async Task EmployeeDoneCount_IsTheLengthOfTheirDoneList()
    {
        // Arrange — the window includes both ends
        var ct = TestContext.Current.CancellationToken;
        MapsterConfiguration.Ensure();
        var seeder = new ForecastSeeder(_fixture);
        await seeder.Reset(ct);
        var employeeId = await AddEmployee(ct);
        var otherId = await AddEmployee(ct);
        var from = Instant.FromUtc(2026, 9, 1, 0, 0);
        var to = Instant.FromUtc(2026, 9, 8, 0, 0);
        await AddAssigned(seeder, employeeId, ct, StatusCategory.Done, from);
        await AddAssigned(seeder, employeeId, ct, StatusCategory.Done, to);
        await AddAssigned(seeder, employeeId, ct, StatusCategory.Done, from - Duration.FromSeconds(1));
        await AddAssigned(seeder, employeeId, ct, StatusCategory.Done, to + Duration.FromSeconds(1));
        await AddAssigned(seeder, employeeId, ct, StatusCategory.Removed, from);
        await AddAssigned(seeder, employeeId, ct, StatusCategory.Done, from, epic: true);
        await AddAssigned(seeder, employeeId, ct, StatusCategory.Active);
        await AddAssigned(seeder, otherId, ct, StatusCategory.Done, from);
        await using var accessor = new WaydDbContextAccessor(_fixture);
        var counts = new GetEmployeeDoneWorkItemCountQueryHandler(accessor.Context);
        var lists = new GetEmployeeWorkItemsQueryHandler(accessor.Context);

        // Act
        var inWindow = await counts.Handle(new GetEmployeeDoneWorkItemCountQuery(employeeId, from, to), ct);
        var ever = await counts.Handle(new GetEmployeeDoneWorkItemCountQuery(employeeId), ct);
        var windowList = await lists.Handle(new GetEmployeeWorkItemsQuery(employeeId, [StatusCategory.Done], from, to), ct);
        var everList = await lists.Handle(new GetEmployeeWorkItemsQuery(employeeId, [StatusCategory.Done], null, null), ct);

        // Assert
        inWindow.Count.Should().Be(2);
        ever.Count.Should().Be(4);
        windowList.Should().HaveCount(inWindow.Count);
        everList.Should().HaveCount(ever.Count);
    }

    [Fact]
    public async Task EmployeeSummary_AgreesWithTheOpenListAndTheCycleTimeReport()
    {
        // Arrange — cycle times of 4 and 6 days, one item never activated, and one done either side of the range
        var ct = TestContext.Current.CancellationToken;
        MapsterConfiguration.Ensure();
        var seeder = new ForecastSeeder(_fixture);
        await seeder.Reset(ct);
        var employeeId = await AddEmployee(ct);
        var otherId = await AddEmployee(ct);
        await AddAssigned(seeder, employeeId, ct);
        await AddAssigned(seeder, employeeId, ct, StatusCategory.Active);
        await AddAssigned(seeder, employeeId, ct, StatusCategory.Active, epic: true);
        await AddAssigned(seeder, otherId, ct, StatusCategory.Active);
        await AddAssigned(seeder, employeeId, ct, StatusCategory.Done, RangeStart, RangeStart - Duration.FromDays(4));
        await AddAssigned(seeder, employeeId, ct, StatusCategory.Done, Now, Now - Duration.FromDays(6));
        await AddAssigned(seeder, employeeId, ct, StatusCategory.Done, Now);
        await AddAssigned(seeder, employeeId, ct, StatusCategory.Done, RangeStart - Duration.FromSeconds(1), RangeStart - Duration.FromDays(50));
        await AddAssigned(seeder, employeeId, ct, StatusCategory.Done, RangeEnd, RangeEnd - Duration.FromDays(50));
        await AddAssigned(seeder, employeeId, ct, StatusCategory.Removed, Now, Now - Duration.FromDays(50));
        await using var accessor = new WaydDbContextAccessor(_fixture);

        // Act
        var summary = await new GetEmployeeWorkSummaryQueryHandler(accessor.Context, _calendar).Handle(new GetEmployeeWorkSummaryQuery(employeeId), ct);
        var open = await new GetEmployeeWorkItemsQueryHandler(accessor.Context)
            .Handle(new GetEmployeeWorkItemsQuery(employeeId, [StatusCategory.Proposed, StatusCategory.Active], null, null), ct);
        var report = await new GetEmployeeCycleTimeWorkItemsQueryHandler(accessor.Context, _calendar)
            .Handle(new GetEmployeeCycleTimeWorkItemsQuery(employeeId), ct);

        // Assert
        summary.OpenWorkItemsCount.Should().Be(2);
        open.Should().HaveCount(summary.OpenWorkItemsCount);
        summary.CycleTime.WorkItemsCount.Should().Be(2);
        summary.CycleTime.AverageCycleTimeDays.Should().BeApproximately(5, 0.0001);
        report.Value.WorkItems.Should().HaveCount(3);
        report.Value.WorkItems.Select(w => w.CycleTime).OfType<double>().Average()
            .Should().BeApproximately(summary.CycleTime.AverageCycleTimeDays!.Value, 0.0001);
    }

    [Fact]
    public async Task Counts_WorkspaceDeleted_LeaveItsItemsOutAsTheListsDo()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        MapsterConfiguration.Ensure();
        var seeder = new ForecastSeeder(_fixture);
        await seeder.Reset(ct);
        var employeeId = await AddEmployee(ct);
        var (teamId, _) = await seeder.AddTeam(ct);
        await seeder.AddItem(teamId, ct);
        await AddAssigned(seeder, employeeId, ct, StatusCategory.Active);
        await AddAssigned(seeder, employeeId, ct, StatusCategory.Done, Now, Now - Duration.FromDays(6));
        await using (var before = new WaydDbContextAccessor(_fixture))
        {
            (await new GetTeamBacklogCountQueryHandler(before.Context).Handle(new GetTeamBacklogCountQuery(teamId), ct)).Count.Should().Be(1);
            (await new GetEmployeeDoneWorkItemCountQueryHandler(before.Context).Handle(new GetEmployeeDoneWorkItemCountQuery(employeeId), ct)).Count.Should().Be(1);
            var seeded = await new GetEmployeeWorkSummaryQueryHandler(before.Context, _calendar).Handle(new GetEmployeeWorkSummaryQuery(employeeId), ct);
            seeded.OpenWorkItemsCount.Should().Be(1);
            seeded.CycleTime.WorkItemsCount.Should().Be(1);
        }
        await using (var context = _fixture.CreateContext())
        {
            await context.Database.ExecuteSqlAsync($"UPDATE [Work].[Workspaces] SET [IsDeleted] = 1 WHERE [Key] = {ForecastSeeder.WorkspaceKey};", ct);
        }
        await using var accessor = new WaydDbContextAccessor(_fixture);

        // Act
        var backlogCount = await new GetTeamBacklogCountQueryHandler(accessor.Context).Handle(new GetTeamBacklogCountQuery(teamId), ct);
        var backlog = await new GetTeamBacklogQueryHandler(accessor.Context).Handle(new GetTeamBacklogQuery(teamId), ct);
        var doneCount = await new GetEmployeeDoneWorkItemCountQueryHandler(accessor.Context).Handle(new GetEmployeeDoneWorkItemCountQuery(employeeId), ct);
        var assigned = await new GetEmployeeWorkItemsQueryHandler(accessor.Context).Handle(new GetEmployeeWorkItemsQuery(employeeId, null, null, null), ct);
        var summary = await new GetEmployeeWorkSummaryQueryHandler(accessor.Context, _calendar).Handle(new GetEmployeeWorkSummaryQuery(employeeId), ct);
        var report = await new GetEmployeeCycleTimeWorkItemsQueryHandler(accessor.Context, _calendar).Handle(new GetEmployeeCycleTimeWorkItemsQuery(employeeId), ct);

        // Assert
        backlog.Value.Should().BeEmpty();
        assigned.Should().BeEmpty();
        report.Value.WorkItems.Should().BeEmpty();
        backlogCount.Count.Should().Be(0);
        doneCount.Count.Should().Be(0);
        summary.OpenWorkItemsCount.Should().Be(0);
        summary.CycleTime.WorkItemsCount.Should().Be(0);
    }

    [Fact]
    public async Task EmployeeSummary_NothingAssigned_HasNoAverage()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var accessor = new WaydDbContextAccessor(_fixture);

        // Act
        var summary = await new GetEmployeeWorkSummaryQueryHandler(accessor.Context, _calendar).Handle(new GetEmployeeWorkSummaryQuery(Guid.NewGuid()), ct);

        // Assert
        summary.OpenWorkItemsCount.Should().Be(0);
        summary.CycleTime.WorkItemsCount.Should().Be(0);
        summary.CycleTime.AverageCycleTimeDays.Should().BeNull();
    }

    private async Task<Guid> AddEmployee(CancellationToken ct)
    {
        var id = Guid.CreateVersion7();
        var number = $"E-{UniqueKeys.Next()}";
        await using var context = _fixture.CreateContext();
        await context.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO [Organization].[Employees]
                ([Id], [FirstName], [LastName], [EmployeeNumber], [Email], [IsActive], [IsDeleted],
                 [SystemCreated], [SystemLastModified])
            VALUES ({id}, 'Avery', 'Chen', {number}, {number + "@acme.example"}, 1, 0, SYSUTCDATETIME(), SYSUTCDATETIME());
            """,
            ct);
        return id;
    }

    private async Task AddAssigned(
        ForecastSeeder seeder,
        Guid employeeId,
        CancellationToken ct,
        StatusCategory statusCategory = StatusCategory.Proposed,
        Instant? done = null,
        Instant? activated = null,
        bool epic = false)
    {
        var (id, _) = await seeder.AddItem(null, ct, statusCategory, epic: epic, done: done, activated: activated);
        await using var context = _fixture.CreateContext();
        await context.Database.ExecuteSqlAsync($"UPDATE [Work].[WorkItems] SET [AssignedToId] = {employeeId} WHERE [Id] = {id};", ct);
    }
}
