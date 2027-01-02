using Mapster;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Wayd.Common.Application.Employees.Dtos;
using Wayd.Common.Application.Models;
using Wayd.Common.Domain.Enums.Planning;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Models;
using Wayd.Common.Domain.Models.Planning.Iterations;
using Wayd.Common.Models;
using Wayd.Work.Application.Iterations.Dtos;
using Wayd.Work.Application.WorkItemDependencies.Dtos;
using Wayd.Work.Application.WorkItems.Dtos;
using Wayd.Work.Application.WorkItems.Queries;
using Wayd.Work.Application.WorkProjects.Dtos;
using Wayd.Work.Application.WorkTeams.Dtos;
using Wayd.Work.Domain.Models;
using Wayd.Work.IntegrationTests.Infrastructure;

namespace Wayd.Work.IntegrationTests.Sut;

/// <summary>
/// Holds the work item projections to the columns they return and to the values they show. Runs against real SQL
/// Server because which columns are read, and how the JSON tags are, is decided by the provider.
/// </summary>
[Collection(SqlServerTestCollection.Name)]
public sealed class WorkItemProjectionTests(SqlServerDbContextFixture fixture)
{
    private static readonly LocalDate SprintStart = new(2026, 9, 14);

    private readonly SqlServerDbContextFixture _fixture = fixture;

    /// <summary>What the list, sprint backlog and team backlog DTOs all show of a work item's references.</summary>
    private sealed record Row(EmployeeNavigationDto? AssignedTo, WorkIterationNavigationDto? Sprint, WorkProjectNavigationDto? Project, List<string> Tags);

    public static TheoryData<string> Dtos => [nameof(WorkItemListDto), nameof(SprintBacklogItemDto), nameof(WorkItemBacklogItemDto)];

    [Theory]
    [MemberData(nameof(Dtos))]
    public async Task Projection_WithEveryReference_ReturnsThemAndTheTagsInOrder(string dto)
    {
        // Arrange — the item's own project wins over its parent's, and the tags are in no sorted order
        var ct = TestContext.Current.CancellationToken;
        var seeder = await Reset(ct);
        var (teamId, _) = await seeder.AddTeam(ct);
        var sprintId = await seeder.AddSprint(teamId, SprintStart, ct);
        var projectId = await seeder.AddProject(ct);
        var parentProjectId = await seeder.AddProject(ct);
        await RenameProject(projectId, "Own Project", ct);
        var assignee = await AddEmployee("Avery", ct);
        var (id, _) = await seeder.AddItem(teamId, ct, projectId: projectId, parentProjectId: parentProjectId, iterationId: sprintId);
        await SetPeople(id, assignee.Id, null, null, ct);
        await SetTags(id, """[{"Value":"zebra"},{"Value":"apple"},{"Value":"mango"}]""", ct);

        // Act
        var row = (await Read(dto, ct)).Single();

        // Assert
        row.AssignedTo.Should().Be(assignee);
        row.Sprint.Should().Be(await ExpectedSprint(sprintId, ct));
        row.Sprint!.Team!.Id.Should().Be(teamId);
        row.Project.Should().Be(await ExpectedProject(projectId, ct));
        row.Project!.Name.Should().Be("Own Project");
        row.Tags.Should().Equal("zebra", "apple", "mango");
    }

    [Theory]
    [MemberData(nameof(Dtos))]
    public async Task Projection_WithNoReferences_ReturnsNullsAndNoTags(string dto)
    {
        // Arrange — one item whose tags were never written, and one holding an empty list
        var ct = TestContext.Current.CancellationToken;
        var seeder = await Reset(ct);
        await seeder.AddItem(null, ct);
        var (emptied, _) = await seeder.AddItem(null, ct);
        await SetTags(emptied, "[]", ct);

        // Act
        var rows = await Read(dto, ct);

        // Assert
        rows.Should().HaveCount(2);
        rows.Should().AllSatisfy(row =>
        {
            row.AssignedTo.Should().BeNull();
            row.Sprint.Should().BeNull();
            row.Project.Should().BeNull();
            row.Tags.Should().NotBeNull().And.BeEmpty();
        });
    }

    [Theory]
    [MemberData(nameof(Dtos))]
    public async Task Projection_InAnIterationThatIsNoSprint_ReturnsNoSprint(string dto)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var seeder = await Reset(ct);
        var (teamId, _) = await seeder.AddTeam(ct);
        var iterationId = await AddIteration(teamId, ct);
        await seeder.AddItem(teamId, ct, iterationId: iterationId);

        // Act
        var row = (await Read(dto, ct)).Single();

        // Assert
        row.Sprint.Should().BeNull();
    }

    [Theory]
    [MemberData(nameof(Dtos))]
    public async Task Projection_InASprintWithNoTeam_ReturnsTheSprintWithoutOne(string dto)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var seeder = await Reset(ct);
        var sprintId = await WorkItemHistorySeeder.SeedSprint(_fixture, SprintStart, SprintStart.PlusDays(13), ct);
        await seeder.AddItem(null, ct, iterationId: sprintId);

        // Act
        var row = (await Read(dto, ct)).Single();

        // Assert
        row.Sprint.Should().Be(await ExpectedSprint(sprintId, ct));
        row.Sprint!.Team.Should().BeNull();
    }

    [Theory]
    [MemberData(nameof(Dtos))]
    public async Task Projection_WithOnlyAParentProject_ReturnsIt(string dto)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var seeder = await Reset(ct);
        var parentProjectId = await seeder.AddProject(ct);
        await seeder.AddItem(null, ct, parentProjectId: parentProjectId);

        // Act
        var row = (await Read(dto, ct)).Single();

        // Assert
        row.Project.Should().Be(await ExpectedProject(parentProjectId, ct));
    }

    [Fact]
    public async Task Details_WithThreePeople_ReturnsEachInTheirOwnField()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var seeder = await Reset(ct);
        var (assignee, creator, modifier) = (await AddEmployee("Avery", ct), await AddEmployee("Blake", ct), await AddEmployee("Casey", ct));
        var (id, _) = await seeder.AddItem(null, ct);
        await SetPeople(id, assignee.Id, creator.Id, modifier.Id, ct);
        await using var context = _fixture.CreateContext();

        // Act
        var details = await context.WorkItems.ProjectWorkItemsTo<WorkItemDetailsDto>().SingleAsync(ct);

        // Assert
        details.AssignedTo.Should().Be(assignee);
        details.CreatedBy.Should().Be(creator);
        details.LastModifiedBy.Should().Be(modifier);
    }

    [Fact]
    public async Task Links_WithACreatorAndRemover_ReturnEachInTheirOwnField()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var seeder = await Reset(ct);
        var (creator, remover) = (await AddEmployee("Avery", ct), await AddEmployee("Blake", ct));
        var (predecessor, _) = await seeder.AddItem(null, ct);
        var (successor, _) = await seeder.AddItem(null, ct);
        await seeder.AddDependency(predecessor, successor, ct, removed: true);
        await using var context = _fixture.CreateContext();
        await context.Database.ExecuteSqlAsync(
            $"UPDATE [Work].[WorkItemLinks] SET [CreatedById] = {creator.Id}, [RemovedById] = {remover.Id} WHERE [SourceId] = {predecessor};", ct);

        // Act
        var dependency = await context.WorkItemDependencies.ProjectToType<DependencyDto>().SingleAsync(ct);
        var link = await context.WorkItemDependencies.ProjectToType<WorkItemLinkDto>().SingleAsync(ct);

        // Assert
        dependency.CreatedBy.Should().Be(creator);
        link.CreatedBy.Should().Be(creator);
        link.RemovedBy.Should().Be(remover);
    }

    public static TheoryData<string> AllDtos =>
    [
        nameof(WorkItemListDto), nameof(SprintBacklogItemDto), nameof(WorkItemBacklogItemDto), nameof(WorkItemDetailsDto),
        nameof(BacklogHealthWorkItemDto), nameof(WorkItemDetailsNavigationDto), nameof(DependencyDto), nameof(WorkItemLinkDto),
    ];

    [Theory]
    [MemberData(nameof(AllDtos))]
    public void Projection_ReadsOnlyTheColumnsItReturns(string dto)
    {
        // Arrange
        MapsterConfiguration.Ensure();
        using var context = _fixture.CreateContext();

        // Act
        var sql = dto switch
        {
            nameof(WorkItemListDto) => context.WorkItems.ProjectWorkItemsTo<WorkItemListDto>().ToQueryString(),
            nameof(SprintBacklogItemDto) => context.WorkItems.ProjectWorkItemsTo<SprintBacklogItemDto>().ToQueryString(),
            nameof(WorkItemBacklogItemDto) => context.WorkItems.ProjectWorkItemsTo<WorkItemBacklogItemDto>().ToQueryString(),
            nameof(WorkItemDetailsDto) => context.WorkItems.ProjectWorkItemsTo<WorkItemDetailsDto>().ToQueryString(),
            nameof(BacklogHealthWorkItemDto) => context.WorkItems.ProjectToType<BacklogHealthWorkItemDto>().ToQueryString(),
            nameof(WorkItemDetailsNavigationDto) => context.WorkItems.ProjectToType<WorkItemDetailsNavigationDto>().ToQueryString(),
            nameof(DependencyDto) => context.WorkItemDependencies.ProjectToType<DependencyDto>().ToQueryString(),
            nameof(WorkItemLinkDto) => context.WorkItemDependencies.ProjectToType<WorkItemLinkDto>().ToQueryString(),
            _ => throw new ArgumentOutOfRangeException(nameof(dto), dto, null),
        };
        TestContext.Current.TestOutputHelper!.WriteLine(sql);

        // Assert
        sql.Should().NotContain("OPENJSON", "a join on the tags returns the item once per tag")
            .And.NotContain("ORDER BY")
            .And.NotContain("[Watermarks]")
            .And.NotContain("[EmployeeNumber]")
            .And.NotContain("[TeamDaysOff]");
        if (dto != nameof(WorkItemDetailsDto))
            sql.Should().NotContain("[Description]");
    }

    /// <summary>
    /// Runs the handlers against SQL Server, because a tracking query that reads the tags whole throws only there.
    /// </summary>
    [Fact]
    public async Task ListQueries_ItemWithTags_ReturnThem()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var seeder = await Reset(ct);
        var (teamId, _) = await seeder.AddTeam(ct);
        var sprintId = await seeder.AddSprint(teamId, SprintStart, ct);
        var projectId = await seeder.AddProject(ct);
        var objectId = Guid.NewGuid();
        var (parentId, parentKey) = await seeder.AddItem(null, ct, epic: true);
        var (id, key) = await seeder.AddItem(teamId, ct, parentId: parentId, projectId: projectId, iterationId: sprintId);
        await seeder.AddReference(id, objectId, ct);
        await SetTags(id, """[{"Value":"zebra"},{"Value":"apple"}]""", ct);
        await using var accessor = new WaydDbContextAccessor(_fixture);
        var db = accessor.Context;
        var workspace = new WorkspaceKey(ForecastSeeder.WorkspaceKey);

        // Act
        var results = new Dictionary<string, List<string>>
        {
            ["children"] = (await new GetChildWorkItemsQueryHandler(db, NullLogger<GetChildWorkItemsQueryHandler>.Instance)
                .Handle(new GetChildWorkItemsQuery(workspace, new WorkItemKey(parentKey)), ct)).Value.Single(w => w.Id == id).Tags,
            ["external object"] = (await new GetExternalObjectWorkItemsQueryHandler(db)
                .Handle(new GetExternalObjectWorkItemsQuery(objectId), ct)).WorkItems.Single(w => w.Id == id).Tags,
            ["project"] = (await new GetProjectWorkItemsQueryHandler(db)
                .Handle(new GetProjectWorkItemsQuery(projectId), ct)).Value.Single(w => w.Id == id).Tags,
            ["sprint backlog"] = (await new GetSprintBacklogQueryHandler(db, NullLogger<GetSprintBacklogQueryHandler>.Instance)
                .Handle(new GetSprintBacklogQuery(new IdOrKey(sprintId.ToString())), ct))!.Single(w => w.Id == id).Tags,
            ["sprints backlog"] = (await new GetSprintsBacklogQueryHandler(db, NullLogger<GetSprintsBacklogQueryHandler>.Instance)
                .Handle(new GetSprintsBacklogQuery([sprintId]), ct)).Single(w => w.Id == id).Tags,
            ["team"] = (await new GetTeamWorkItemsQueryHandler(db)
                .Handle(new GetTeamWorkItemsQuery(teamId.ToString()), ct)).Single(w => w.Id == id).Tags,
            ["workspace"] = (await new GetWorkItemsQueryHandler(db, NullLogger<GetWorkItemsQueryHandler>.Instance)
                .Handle(new GetWorkItemsQuery(workspace), ct)).Value.Single(w => w.Id == id).Tags,
            ["search"] = (await new SearchWorkItemsQueryHandler(db)
                .Handle(new SearchWorkItemsQuery(key, 10), ct)).Value.Single(w => w.Id == id).Tags,
            ["details"] = (await new GetWorkItemQueryHandler(db, NullLogger<GetWorkItemQueryHandler>.Instance)
                .Handle(new GetWorkItemQuery(workspace, new WorkItemKey(key)), ct)).Value!.Tags,
        };

        // Assert
        results.Should().AllSatisfy(r => r.Value.Should().Equal(["zebra", "apple"], "the {0} query returns them", r.Key));
    }

    private async Task<ForecastSeeder> Reset(CancellationToken ct)
    {
        MapsterConfiguration.Ensure();
        var seeder = new ForecastSeeder(_fixture);
        await seeder.Reset(ct);
        return seeder;
    }

    private async Task<List<Row>> Read(string dto, CancellationToken ct)
    {
        await using var context = _fixture.CreateContext();
        return dto switch
        {
            nameof(WorkItemListDto) => [.. (await context.WorkItems.ProjectWorkItemsTo<WorkItemListDto>().ToListAsync(ct))
                .Select(w => new Row(w.AssignedTo, w.Sprint, w.Project, w.Tags))],
            nameof(SprintBacklogItemDto) => [.. (await context.WorkItems.ProjectWorkItemsTo<SprintBacklogItemDto>().ToListAsync(ct))
                .Select(w => new Row(w.AssignedTo, w.Sprint, w.Project, w.Tags))],
            nameof(WorkItemBacklogItemDto) => [.. (await context.WorkItems.ProjectWorkItemsTo<WorkItemBacklogItemDto>().ToListAsync(ct))
                .Select(w => new Row(w.AssignedTo, w.Sprint, w.Project, w.Tags))],
            _ => throw new ArgumentOutOfRangeException(nameof(dto), dto, null),
        };
    }

    // Read through the reference DTO's own mapping, so a field added there and not to WorkItemProjections shows up.
    private async Task<WorkProjectNavigationDto> ExpectedProject(Guid id, CancellationToken ct)
    {
        await using var context = _fixture.CreateContext();
        return await context.WorkProjects.Where(p => p.Id == id).ProjectToType<WorkProjectNavigationDto>().SingleAsync(ct);
    }

    private async Task<WorkIterationNavigationDto> ExpectedSprint(Guid id, CancellationToken ct)
    {
        await using var context = _fixture.CreateContext();
        return await context.Iterations.Where(i => i.Id == id).ProjectToType<WorkIterationNavigationDto>().SingleAsync(ct);
    }

    private async Task RenameProject(Guid id, string name, CancellationToken ct)
    {
        await using var context = _fixture.CreateContext();
        await context.Database.ExecuteSqlAsync($"UPDATE [Work].[WorkProjects] SET [Name] = {name} WHERE [Id] = {id};", ct);
    }

    private async Task<Guid> AddIteration(Guid teamId, CancellationToken ct)
    {
        var iteration = Iteration.Create("Plain iteration", IterationType.Iteration,
            new IterationDateRange(SprintStart, SprintStart.PlusDays(13)), teamId,
            OwnershipInfo.CreateWaydOwned(), [], EventActor.System, SqlServerDbContextFixture.FixedNow);
        await using var context = _fixture.CreateContext();
        context.Iterations.Add(iteration);
        await context.SaveChangesAsync(ct);
        return iteration.Id;
    }

    /// <summary>An employee whose title, middle name and suffix are no part of the name a reference shows.</summary>
    private async Task<EmployeeNavigationDto> AddEmployee(string firstName, CancellationToken ct)
    {
        var id = Guid.CreateVersion7();
        var number = $"E-{UniqueKeys.Next()}";
        await using var context = _fixture.CreateContext();
        await context.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO [Organization].[Employees]
                ([Id], [Title], [FirstName], [MiddleName], [LastName], [Suffix], [EmployeeNumber], [Email], [IsActive], [IsDeleted],
                 [SystemCreated], [SystemLastModified])
            VALUES ({id}, 'Dr', {firstName}, 'Quinn', 'Chen', 'Jr', {number}, {number + "@acme.example"}, 1, 0,
                    SYSUTCDATETIME(), SYSUTCDATETIME());
            """,
            ct);
        var key = await context.Employees.Where(e => e.Id == id).Select(e => e.Key).SingleAsync(ct);
        return new EmployeeNavigationDto { Id = id, Key = key, Name = $"{firstName} Chen" };
    }

    private async Task SetPeople(Guid workItemId, Guid? assignedToId, Guid? createdById, Guid? lastModifiedById, CancellationToken ct)
    {
        await using var context = _fixture.CreateContext();
        await context.Database.ExecuteSqlAsync(
            $"""
            UPDATE [Work].[WorkItems]
            SET [AssignedToId] = {assignedToId}, [CreatedById] = {createdById}, [LastModifiedById] = {lastModifiedById}
            WHERE [Id] = {workItemId};
            """,
            ct);
    }

    private async Task SetTags(Guid workItemId, string json, CancellationToken ct)
    {
        await using var context = _fixture.CreateContext();
        await context.Database.ExecuteSqlAsync($"UPDATE [Work].[WorkItems] SET [Tags] = {json} WHERE [Id] = {workItemId};", ct);
    }
}
