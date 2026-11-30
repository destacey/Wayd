using Microsoft.EntityFrameworkCore;
using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.Enums.Organization;
using Wayd.Common.Domain.Enums.Planning;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Interfaces.Organization;
using Wayd.Common.Domain.Interfaces.ProjectPortfolioManagement;
using Wayd.Common.Domain.Models;
using Wayd.Common.Domain.Models.Organizations;
using Wayd.Common.Domain.Models.Planning.Iterations;
using Wayd.Common.Domain.Models.ProjectPortfolioManagement;
using Wayd.Common.Domain.StatusWorkflows.Enums;
using Wayd.Work.Domain.Models;

namespace Wayd.Work.IntegrationTests.Infrastructure;

/// <summary>
/// Seeds forecast scenarios: teams, a workspace with story and epic types, work items with the
/// columns forecasts read, completion history, dependencies, references and projects.
/// </summary>
/// <remarks>
/// Work items go straight through SQL, like <see cref="WorkItemSeeder"/>: a valid WorkItem needs a
/// process, types and statuses the forecast only reads by tier. Replicas, dependencies and
/// references go through their domain constructors, since the forecast reads their shapes.
/// </remarks>
public sealed class ForecastSeeder(SqlServerDbContextFixture fixture)
{
    public const string WorkspaceKey = "FCAST";

    /// <summary>The forecasts' "now"; completion history is laid out on the days before it.</summary>
    public static readonly Instant Now = Instant.FromUtc(2026, 9, 22, 12, 0);

    /// <summary>The first simulated day for <see cref="Now"/>.</summary>
    public static readonly LocalDate Start = new(2026, 9, 22);

    private readonly SqlServerDbContextFixture _fixture = fixture;
    private Guid _workspaceId;
    private int _nextNumber = 1;

    public async Task Reset(CancellationToken cancellationToken)
    {
        await _fixture.ResetWorkData(cancellationToken);

        _workspaceId = Guid.CreateVersion7();
        var workProcessId = Guid.CreateVersion7();

        await using var context = _fixture.CreateContext();
        await context.Database.ExecuteSqlRawAsync(
            """
            IF NOT EXISTS (SELECT 1 FROM [Work].[WorkTypeLevels] WHERE [Name] = 'Forecast Stories')
                INSERT INTO [Work].[WorkTypeLevels]
                    ([Name], [Tier], [Ownership], [Order], [SystemCreated], [SystemLastModified])
                VALUES ('Forecast Stories', 'Requirement', 0, 1, SYSUTCDATETIME(), SYSUTCDATETIME());

            IF NOT EXISTS (SELECT 1 FROM [Work].[WorkTypeLevels] WHERE [Name] = 'Forecast Epics')
                INSERT INTO [Work].[WorkTypeLevels]
                    ([Name], [Tier], [Ownership], [Order], [SystemCreated], [SystemLastModified])
                VALUES ('Forecast Epics', 'Portfolio', 0, 2, SYSUTCDATETIME(), SYSUTCDATETIME());

            IF NOT EXISTS (SELECT 1 FROM [Work].[WorkTypes] WHERE [Name] = 'Forecast Story')
                INSERT INTO [Work].[WorkTypes]
                    ([Name], [IsActive], [IsDeleted], [LevelId], [SystemCreated], [SystemLastModified])
                SELECT 'Forecast Story', 1, 0, MAX([Id]), SYSUTCDATETIME(), SYSUTCDATETIME()
                FROM [Work].[WorkTypeLevels] WHERE [Name] = 'Forecast Stories';

            IF NOT EXISTS (SELECT 1 FROM [Work].[WorkTypes] WHERE [Name] = 'Forecast Epic')
                INSERT INTO [Work].[WorkTypes]
                    ([Name], [IsActive], [IsDeleted], [LevelId], [SystemCreated], [SystemLastModified])
                SELECT 'Forecast Epic', 1, 0, MAX([Id]), SYSUTCDATETIME(), SYSUTCDATETIME()
                FROM [Work].[WorkTypeLevels] WHERE [Name] = 'Forecast Epics';


            INSERT INTO [Work].[WorkProcesses]
                ([Id], [Name], [Ownership], [IsActive], [IsDeleted], [SystemCreated], [SystemLastModified])
            VALUES ({0}, 'Forecast Process', 'Managed', 1, 0, SYSUTCDATETIME(), SYSUTCDATETIME());

            INSERT INTO [Work].[Workspaces]
                ([Id], [Key], [Name], [Ownership], [WorkProcessId], [IsActive], [IsDeleted],
                 [SystemCreated], [SystemLastModified])
            VALUES ({1}, 'FCAST', 'Forecast Workspace', 'Managed', {0}, 1, 0,
                    SYSUTCDATETIME(), SYSUTCDATETIME());
            """,
            [workProcessId, _workspaceId], cancellationToken);
    }

    public async Task<(Guid Id, string Code)> AddTeam(CancellationToken cancellationToken, TeamType type = TeamType.Team)
    {
        var key = UniqueKeys.Next();
        var code = $"F{key}";
        var team = new WorkTeam(new SourceTeam(Guid.NewGuid(), key, $"Team {key}", new TeamCode(code), type, true), Now);

        await using var context = _fixture.CreateContext();
        context.WorkTeams.Add(team);
        await context.SaveChangesAsync(cancellationToken);

        return (team.Id, code);
    }

    /// <summary>A two-week Wayd-owned sprint for the team, starting on <paramref name="start"/>.</summary>
    public async Task<Guid> AddSprint(Guid teamId, LocalDate start, CancellationToken cancellationToken)
    {
        var sprint = Iteration.Create($"Sprint {UniqueKeys.Next()}", IterationType.Sprint, new IterationDateRange(start, start.PlusDays(13)),
            teamId, OwnershipInfo.CreateWaydOwned(), [], EventActor.System, Now);

        await using var context = _fixture.CreateContext();
        context.Iterations.Add(sprint);
        await context.SaveChangesAsync(cancellationToken);

        return sprint.Id;
    }

    /// <summary>Records when the team started and, when given, completed one of its sprints.</summary>
    public async Task RecordSprintDates(Guid sprintId, Instant started, Instant? completed, CancellationToken cancellationToken)
    {
        var startedAt = started.ToDateTimeUtc();
        var completedAt = completed?.ToDateTimeUtc();

        await using var context = _fixture.CreateContext();
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [Work].[Iterations] SET [Started] = {startedAt}, [Completed] = {completedAt} WHERE [Id] = {sprintId};",
            cancellationToken);
    }

    public async Task<Guid> AddProject(CancellationToken cancellationToken)
    {
        var project = new WorkProject(new SourceProject(Guid.NewGuid(), new ProjectKey($"FP{UniqueKeys.Next()}"), "Forecast Project", "A project to forecast."), Now);

        await using var context = _fixture.CreateContext();
        context.WorkProjects.Add(project);
        await context.SaveChangesAsync(cancellationToken);

        return project.Id;
    }

    /// <summary>One item finished on each of the given number of days before today.</summary>
    public async Task AddHistory(Guid teamId, CancellationToken cancellationToken, int days = 90)
    {
        for (var day = 1; day <= days; day++)
            await AddItem(teamId, cancellationToken, StatusCategory.Done, done: Now.Minus(Duration.FromDays(day)));
    }

    public async Task<(Guid Id, string Key)> AddItem(
        Guid? teamId,
        CancellationToken cancellationToken,
        StatusCategory statusCategory = StatusCategory.Proposed,
        double stackRank = 1,
        bool epic = false,
        Instant? done = null,
        Guid? parentId = null,
        Guid? projectId = null,
        Guid? parentProjectId = null,
        double? storyPoints = null,
        Instant? activated = null,
        Guid? iterationId = null)
    {
        var id = Guid.CreateVersion7();
        var number = _nextNumber++;
        var key = $"{WorkspaceKey}-{number}";
        var typeName = epic ? "Forecast Epic" : "Forecast Story";
        var category = statusCategory.ToString();
        // Rows are created in order, so creation date breaks rank ties the way it would in a sync.
        var created = Instant.FromUtc(2026, 1, 1, 0, 0).Plus(Duration.FromMinutes(number)).ToDateTimeUtc();
        var doneAt = done?.ToDateTimeUtc();
        var activatedAt = activated?.ToDateTimeUtc();

        await using var context = _fixture.CreateContext();
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"""
            DECLARE @TypeId int = (SELECT TOP 1 [Id] FROM [Work].[WorkTypes] WHERE [Name] = {typeName});
            DECLARE @StatusId uniqueidentifier = '00000000-0000-0000-0000-000000000000';
            DECLARE @StatusName nvarchar(64) = 'Forecast Status';

            INSERT INTO [Work].[WorkItems]
                ([Id], [Key], [Title], [WorkspaceId], [ExternalId], [TypeId], [StatusId], [StatusName],
                 [StatusCategory], [Created], [LastModified], [StackRank], [ActivatedTimestamp], [DoneTimestamp],
                 [TeamId], [ParentId], [ProjectId], [ParentProjectId], [StoryPoints], [IterationId],
                 [SystemCreated], [SystemLastModified])
            VALUES ({id}, {key}, {"Item " + key}, {_workspaceId}, {number}, @TypeId, @StatusId, @StatusName,
                    {category}, {created}, {created}, {stackRank}, {activatedAt}, {doneAt},
                    {teamId}, {parentId}, {projectId}, {parentProjectId}, {storyPoints}, {iterationId},
                    SYSUTCDATETIME(), SYSUTCDATETIME());
            """,
            cancellationToken);

        return (id, key);
    }

    /// <summary>Has Wayd last written the item's row at <paramref name="at"/>, as SaveChanges stamps it.</summary>
    public async Task StampLastWrite(Guid workItemId, Instant at, CancellationToken cancellationToken)
    {
        var writtenAt = at.ToDateTimeUtc();

        await using var context = _fixture.CreateContext();
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [Work].[WorkItems] SET [SystemLastModified] = {writtenAt} WHERE [Id] = {workItemId};",
            cancellationToken);
    }

    /// <summary>One history period of a seeded item, as a "Forecast Story" in <paramref name="statusCategory"/>.</summary>
    /// <param name="iterationId">The sprint the item was in over the period; none when not given.</param>
    public async Task AddPeriod(Guid workItemId, int revision, Instant from, Instant? to, StatusCategory statusCategory, CancellationToken cancellationToken, double? storyPoints = null, Guid? iterationId = null)
    {
        var validFrom = from.ToDateTimeUtc();
        var validTo = to?.ToDateTimeUtc();
        var category = statusCategory.ToString();

        await using var context = _fixture.CreateContext();
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO [Work].[WorkItemStateHistory]
                ([WorkItemId], [WorkspaceId], [Revision], [ValidFrom], [ValidTo],
                 [StatusName], [StatusCategory], [WorkTypeId], [WorkTypeName], [StoryPoints], [IterationId])
            SELECT {workItemId}, {_workspaceId}, {revision}, {validFrom}, {validTo},
                   {category}, {category}, [Id], [Name], {storyPoints}, {iterationId}
            FROM [Work].[WorkTypes] WHERE [Name] = 'Forecast Story';
            """,
            cancellationToken);
    }

    /// <summary>
    /// Marks the seeded workspace as synced from an Azure DevOps system, so the dependency sync commands find it
    /// by <paramref name="systemId"/> and its items by <paramref name="externalId"/> and their external ids.
    /// </summary>
    public async Task LinkWorkspaceToSystem(string systemId, Guid externalId, CancellationToken cancellationToken)
    {
        var workspaceExternalId = externalId.ToString();
        await using var context = _fixture.CreateContext();
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [Work].[Workspaces] SET [Connector] = 'AzureDevOps', [SystemId] = {systemId}, [ExternalId] = {workspaceExternalId} WHERE [Id] = {_workspaceId};", cancellationToken);
    }

    /// <summary>Records that the seeded workspace's history has been read through to the end.</summary>
    public async Task MarkHistoryReadToEnd(CancellationToken cancellationToken)
    {
        await using var context = _fixture.CreateContext();
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE [Work].[Workspaces] SET [WorkItemHistoryBackfilledOn] = SYSUTCDATETIME() WHERE [Id] = {_workspaceId};", cancellationToken);
    }

    /// <param name="createdOn">When the link was made; <see cref="Now"/> when not given.</param>
    /// <param name="predecessorPlan">The predecessor's planned dates, which health is calculated from; none when not given.</param>
    /// <param name="successorPlan">The successor's planned dates; none when not given.</param>
    public async Task AddDependency(
        Guid predecessorId,
        Guid successorId,
        CancellationToken cancellationToken,
        bool removed = false,
        Instant? createdOn = null,
        (LocalDate Start, LocalDate End)? predecessorPlan = null,
        (LocalDate Start, LocalDate End)? successorPlan = null)
    {
        await using var context = _fixture.CreateContext();
        var infos = await context.WorkItems
            .Where(w => w.Id == predecessorId || w.Id == successorId)
            .Select(w => new DependencyWorkItemInfo { WorkItemId = w.Id, StatusCategory = w.StatusCategory })
            .ToListAsync(cancellationToken);

        context.WorkItemDependencies.Add(WorkItemDependency.Create(
            WithPlan(infos.Single(i => i.WorkItemId == predecessorId), predecessorPlan),
            WithPlan(infos.Single(i => i.WorkItemId == successorId), successorPlan),
            createdOn ?? Now, null, removed ? Now : null, null, null));
        await context.SaveChangesAsync(cancellationToken);
    }

    private static DependencyWorkItemInfo WithPlan(DependencyWorkItemInfo info, (LocalDate Start, LocalDate End)? plan) =>
        plan is { } p ? info with { PlannedStart = p.Start, PlannedOn = p.End } : info;

    public async Task AddReference(Guid workItemId, Guid objectId, CancellationToken cancellationToken)
    {
        await using var context = _fixture.CreateContext();
        context.WorkItemReferences.Add(WorkItemReference.Create(workItemId, objectId, SystemContext.PlanningPlanningIntervalObjective));
        await context.SaveChangesAsync(cancellationToken);
    }

    private sealed record SourceTeam(Guid Id, int Key, string Name, TeamCode Code, TeamType Type, bool IsActive) : ISimpleTeam;

    private sealed record SourceProject(Guid Id, ProjectKey Key, string Name, string Description) : ISimpleProject;
}
