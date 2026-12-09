using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NodaTime;
using Wayd.Common.Models;
using Wayd.ProjectPortfolioManagement.Application.ProjectTasks.Queries;
using Wayd.ProjectPortfolioManagement.Domain.Enums;
using Wayd.ProjectPortfolioManagement.Domain.Models;
using Wayd.ProjectPortfolioManagement.Domain.Models.Authorization;
using Wayd.ProjectPortfolioManagement.IntegrationTests.Infrastructure;

namespace Wayd.ProjectPortfolioManagement.IntegrationTests.Sut;

/// <summary>
/// Integration tests for <see cref="GetCriticalPathQueryHandler"/> against a real SQL Server container. The query
/// projects owned planned dates and each task's active successors, which the in-memory fake cannot prove translate.
/// </summary>
[Collection(SqlServerTestCollection.Name)]
public sealed class GetCriticalPathQueryHandlerTests(SqlServerDbContextFixture fixture)
{
    private readonly SqlServerDbContextFixture _fixture = fixture;

    [Fact]
    public async Task Handle_ReadsDatesAndDependenciesFromTheDatabase()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var plan = await ProposedProjectWithLinkedPlan.Seed(_fixture, ct);
        Guid build, review, release;
        await using (var context = _fixture.CreateContext())
        {
            var project = await context.Projects
                .Include(p => p.Stages)
                .Include(p => p.Tasks).ThenInclude(t => t.Successors)
                .SingleAsync(p => p.Id == plan.ProjectId, ct);
            var stageId = project.Stages.Single().Id;

            ProjectTask Create(int number, ProjectTaskType type, FlexibleDateRange? range, LocalDate? date) =>
                project.CreateTask(PpmActor.System, ProjectAncestryRoles.None, number, $"Task {number}", null, type,
                    Domain.Enums.TaskStatus.NotStarted, TaskPriority.Medium, null, stageId, range, date, null, null).Value;

            build = Create(4, ProjectTaskType.Task, new FlexibleDateRange(new LocalDate(2026, 3, 1), new LocalDate(2026, 3, 5)), null).Id;
            review = Create(5, ProjectTaskType.Task, new FlexibleDateRange(new LocalDate(2026, 3, 6), new LocalDate(2026, 3, 10)), null).Id;
            release = Create(6, ProjectTaskType.Milestone, null, new LocalDate(2026, 3, 10)).Id;
            var hypercare = Create(7, ProjectTaskType.Task, new FlexibleDateRange(new LocalDate(2026, 3, 1), new LocalDate(2026, 3, 5)), null).Id;

            void Depend(Guid predecessor, Guid successor) =>
                project.AddTaskDependency(PpmActor.System, ProjectAncestryRoles.None, predecessor, successor).IsSuccess.Should().BeTrue();
            Depend(plan.DesignId, build);
            Depend(build, review);
            Depend(review, release);
            Depend(release, hypercare);
            project.RemoveTaskDependency(PpmActor.System, ProjectAncestryRoles.None, release, hypercare, SqlServerDbContextFixture.FixedNow)
                .IsSuccess.Should().BeTrue();
            await context.SaveChangesAsync(ct);
        }

        // Act
        CriticalPath result;
        await using (var context = _fixture.CreateContext())
        {
            var handler = new GetCriticalPathQueryHandler(context, NullLogger<GetCriticalPathQueryHandler>.Instance);
            result = await handler.Handle(new GetCriticalPathQuery(plan.ProjectKey), ct);
        }

        // Assert: the undated Design is left out, and the removed dependency no longer pushes hypercare past the release.
        result.TaskIds.Should().Equal(build, review, release);
    }
}
