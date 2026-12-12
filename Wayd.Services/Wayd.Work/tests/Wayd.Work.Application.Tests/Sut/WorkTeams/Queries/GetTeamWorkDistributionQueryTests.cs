using AwesomeAssertions;
using Moq;
using NodaTime;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Requests.Organization;
using Wayd.Common.Application.Requests.ProjectPortfolioManagement;
using Wayd.Common.Domain.Enums.Organization;
using Wayd.Common.Domain.StatusWorkflows.Enums;
using Wayd.Common.Models;
using Wayd.Tests.Shared;
using Wayd.Work.Application.Tests.Infrastructure;
using Wayd.Work.Application.WorkTeams.Queries;
using Wayd.Work.Application.WorkTeams.WorkDistribution;
using Wayd.Work.Domain.Models;
using Wayd.Work.Domain.Tests.Data;
using Xunit;

namespace Wayd.Work.Application.Tests.Sut.WorkTeams.Queries;

public sealed class GetTeamWorkDistributionQueryTests : IDisposable
{
    private static readonly LocalDate From = new(2026, 7, 1);
    private static readonly LocalDate To = new(2026, 9, 30);
    private static readonly Instant InWindow = Instant.FromUtc(2026, 8, 3, 15, 0);

    private static readonly WorkDistributionOptions ItemsByProject = new(
        WorkDistributionDimension.Project, WorkDistributionMeasure.Count, UnestimatedHandling.Exclude, ThemeCounting.SplitEvenly);

    private readonly FakeWorkDbContext _context = new();
    private readonly Mock<IDispatcher> _dispatcher = new();

    // UTC unless a test changes it, so a team with no operating model keeps the window's edges on UTC days.
    private readonly TestingSystemCalendar _systemCalendar = new(new TestingDateTimeProvider(new DateTime(2026, 11, 29, 12, 0, 0, DateTimeKind.Utc)), "UTC");
    private readonly Workspace _workspace = new WorkspaceFaker().AsExternal().WithKey(new WorkspaceKey("TEST")).Generate();
    private readonly WorkType _story = new WorkTypeFaker().AsStory().Generate();
    private readonly WorkType _feature = new WorkTypeFaker().AsFeature().Generate();
    private readonly WorkTeam _team;
    private readonly ProjectClassification _project;
    private int _nextNumber = 1;

    public GetTeamWorkDistributionQueryTests()
    {
        MapsterTestConfiguration.Ensure();
        _team = new WorkTeamFaker(TeamType.Team).Generate();
        _context.AddWorkTeam(_team);

        var portfolio = new PpmRecordReference(Guid.NewGuid(), 1, "Customer Experience");
        _project = new ProjectClassification(Guid.NewGuid(), "ONE", "Project One", portfolio, null, [], false);

        _dispatcher
            .Setup(d => d.Send(It.IsAny<GetTeamStructureQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((GetTeamStructureQuery q, CancellationToken _) => new TeamStructure(
                q.TeamId,
                [new TeamStructureTeam(_team.Id, _team.Key, _team.Code.Value, _team.Name, TeamType.Team)],
                [],
                []));
        _dispatcher
            .Setup(d => d.Send(It.IsAny<GetProjectClassificationsQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((GetProjectClassificationsQuery q, CancellationToken _) =>
                q.ProjectIds.Contains(_project.ProjectId) ? [_project] : []);
    }

    public void Dispose() => _context.Dispose();

    private GetTeamWorkDistributionQueryHandler Handler() => new(_context, _dispatcher.Object, _systemCalendar);

    private GetTeamWorkDistributionQuery Query(Guid? teamId = null) => new(teamId ?? _team.Id, From, To, ItemsByProject);

    private WorkItem AddItem(
        StatusCategory statusCategory = StatusCategory.Done,
        Instant? done = null,
        WorkType? type = null,
        Guid? projectId = null,
        Guid? parentProjectId = null)
    {
        var item = new WorkItemFaker()
            .WithWorkspace(_workspace)
            .WithKey(new WorkItemKey(_workspace.Key, _nextNumber++))
            .WithType(type ?? _story)
            .WithTeamId(_team.Id)
            .WithStatusCategory(statusCategory)
            .WithDoneTimestamp(done ?? InWindow)
            .WithProjectId(projectId)
            .WithParentProjectId(parentProjectId)
            .Generate();

        _context.AddWorkItem(item);
        return item;
    }

    [Fact]
    public async Task Handle_UnknownTeam_ReturnsNull()
    {
        // Act
        var result = await Handler().Handle(Query(Guid.NewGuid()), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeNull();
    }

    [Fact]
    public async Task Handle_CountsOnlyRequirementItemsDoneInsideTheWindow()
    {
        // Arrange
        AddItem();
        AddItem(done: Instant.FromUtc(2026, 9, 30, 23, 59));
        AddItem(done: Instant.FromUtc(2026, 10, 1, 0, 0));
        AddItem(done: Instant.FromUtc(2026, 6, 30, 23, 59));
        AddItem(StatusCategory.Removed);
        AddItem(StatusCategory.Active);
        AddItem(type: _feature);

        // Act
        var result = await Handler().Handle(Query(), TestContext.Current.CancellationToken);

        // Assert
        result.Value!.Summary.ItemsCompleted.Should().Be(2);
        result.Value.TimeZone.Should().Be("UTC");
    }

    [Fact]
    public async Task Handle_CountsTheRangeInTheTeamsTimeZone()
    {
        // Arrange
        _dispatcher
            .Setup(d => d.Send(It.Is<GetTeamTimeZoneHistoryQuery>(q => q.TeamId == _team.Id), It.IsAny<CancellationToken>()))
            .ReturnsAsync([new TeamTimeZonePeriod(new LocalDate(2026, 1, 1), null, "America/New_York")]);
        AddItem(done: Instant.FromUtc(2026, 10, 1, 3, 0));
        AddItem(done: Instant.FromUtc(2026, 7, 1, 3, 0));

        // Act
        var result = await Handler().Handle(Query(), TestContext.Current.CancellationToken);

        // Assert
        var distribution = result.Value!;
        distribution.TimeZone.Should().Be("America/New_York");
        distribution.Summary.ItemsCompleted.Should().Be(1);
        distribution.Periods[^1].Items.Should().Be(1);
    }

    [Fact]
    public async Task Handle_TeamWithNoOperatingModel_CountsTheRangeInTheSystemTimeZone()
    {
        // Arrange — Chicago is on UTC−5:00, so its September 30th ends at 05:00 UTC on October 1st
        _systemCalendar.TimeZone = "America/Chicago";
        AddItem(done: Instant.FromUtc(2026, 10, 1, 4, 0));
        AddItem(done: Instant.FromUtc(2026, 7, 1, 4, 0));

        // Act
        var result = await Handler().Handle(Query(), TestContext.Current.CancellationToken);

        // Assert
        var distribution = result.Value!;
        distribution.TimeZone.Should().Be("America/Chicago");
        distribution.Summary.ItemsCompleted.Should().Be(1);
    }

    [Fact]
    public async Task Handle_UsesTheProjectInheritedFromTheParent()
    {
        // Arrange
        AddItem(parentProjectId: _project.ProjectId);
        AddItem(projectId: _project.ProjectId);
        AddItem();

        // Act
        var result = await Handler().Handle(Query(), TestContext.Current.CancellationToken);

        // Assert
        result.Value!.Groups.Select(g => (g.Name, g.Items)).Should().Equal(("Project One", 2.0), ("No project", 1.0));
    }

    [Fact]
    public async Task Handle_NoLinkedProjects_DoesNotAskForClassifications()
    {
        // Arrange
        AddItem();

        // Act
        await Handler().Handle(Query(), TestContext.Current.CancellationToken);

        // Assert
        _dispatcher.Verify(d => d.Send(It.IsAny<GetProjectClassificationsQuery>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
