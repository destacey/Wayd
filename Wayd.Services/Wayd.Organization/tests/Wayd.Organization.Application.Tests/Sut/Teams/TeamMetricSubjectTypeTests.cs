using Moq;
using NodaTime;
using NodaTime.Testing;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.SystemSettings;
using Wayd.Common.Domain.Employees;
using Wayd.Common.Domain.Enums.Organization;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Kpis;
using Wayd.Common.Domain.Metrics;
using Wayd.Common.Domain.Models.Organizations;
using Wayd.Common.Domain.Settings;
using Wayd.Common.Domain.Tests.Data;
using Wayd.Organization.Application.Teams;
using Wayd.Organization.Application.Tests.Infrastructure;
using Wayd.Organization.Domain.Models;
using Wayd.Organization.Domain.Tests.Data;
using Wayd.Tests.Shared;

namespace Wayd.Organization.Application.Tests.Sut.Teams;

public sealed class TeamMetricSubjectTypeTests : IDisposable
{
    private static readonly LocalDate ActiveDate = new(2024, 1, 1);
    private static readonly Instant Timestamp = Instant.FromUtc(2024, 1, 1, 0, 0);

    /// <summary>Scrum only, first in its default set.</summary>
    private static readonly MetricDescriptor Pace = Metric("test.team-metric-subject.pace", "Pace",
        new TeamMetricRule(Methodology.Scrum, DefaultPosition: 1));

    /// <summary>Both methodologies; second for Scrum, first for Kanban.</summary>
    private static readonly MetricDescriptor Flow = Metric("test.team-metric-subject.flow", "Flow",
        new TeamMetricRule(Methodology.Scrum, DefaultPosition: 2),
        new TeamMetricRule(Methodology.Kanban, DefaultPosition: 1));

    /// <summary>Kanban only with a cadence, second in its default set.</summary>
    private static readonly MetricDescriptor Cadenced = Metric("test.team-metric-subject.cadenced", "Cadenced",
        new TeamMetricRule(Methodology.Kanban, RequiresCadence: true, DefaultPosition: 2));

    private readonly FakeOrganizationDbContext _dbContext = new();
    private readonly Mock<ICurrentPrincipal> _currentPrincipal = new();
    private readonly Mock<ISettings<TeamMetricDefaultsSettings>> _defaults = new();
    private readonly TestingDateTimeProvider _dateTimeProvider = new(new FakeClock(Instant.FromUtc(2026, 12, 19, 12, 0)));
    private readonly TeamFaker _teamFaker = new();
    private readonly TeamOfTeamsFaker _teamOfTeamsFaker = new();
    private readonly EmployeeFaker _employeeFaker = new();

    public TeamMetricSubjectTypeTests()
    {
        MetricCatalogue.Register(Pace, Flow, Cadenced);
        _currentPrincipal.Setup(p => p.HoldsPermission(TeamAuthorization.ViewPermission, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _defaults.Setup(d => d.Get(It.IsAny<CancellationToken>())).ReturnsAsync(new TeamMetricDefaultsSettings());
    }

    public void Dispose() => _dbContext.Dispose();

    private TeamMetricSubjectType CreateSut() => new(
        _dbContext, _currentPrincipal.Object, new TestingSystemCalendar(_dateTimeProvider), _dateTimeProvider, _defaults.Object);

    private static MetricDescriptor Metric(string code, string name, params TeamMetricRule[] rules) => new(
        code, name, $"{name} of widgets.", KpiMetricKind.Count, MetricUnit.Sizing, [TeamMetricRule.SubjectType], rules);

    private static IEnumerable<string> Ours(IEnumerable<MetricDescriptor> metrics) =>
        metrics.Select(m => m.Code).Where(c => c.StartsWith("test.team-metric-subject.", StringComparison.Ordinal));

    private Team TeamWith(params (LocalDate Start, Methodology Methodology, bool Cadence)[] models) =>
        TeamIn([.. models.Select(m => (m.Start, m.Methodology, m.Cadence, "Etc/UTC"))]);

    private Team TeamIn(params (LocalDate Start, Methodology Methodology, bool Cadence, string TimeZone)[] models)
    {
        var team = _teamFaker.WithActiveDate(ActiveDate).Generate();
        foreach (var (start, methodology, cadence, timeZone) in models)
        {
            var reporting = cadence ? ReportingCadence.Create(2, start).Value : null;
            team.SetOperatingModel(start, methodology, SizingMethod.StoryPoints, timeZone, 1, WorkingWeek.MondayToFriday, null, reporting, EventActor.System, Timestamp)
                .IsSuccess.Should().BeTrue();
        }

        _dbContext.AddTeam(team);
        return team;
    }

    [Fact]
    public async Task Resolve_ShouldWorkTheDefaultSetOutFromTheCurrentMethodology()
    {
        // Arrange
        var team = TeamWith((ActiveDate, Methodology.Scrum, false), (new LocalDate(2026, 6, 1), Methodology.Kanban, true));

        // Act
        var subject = await CreateSut().Resolve(team.Id, TestContext.Current.CancellationToken);

        // Assert
        subject.Should().NotBeNull();
        subject!.Name.Should().Be(team.Name);
        subject.Code.Should().Be(team.Code.Value);
        Ours(subject.DefaultSet).Should().Equal(Flow.Code, Cadenced.Code);
    }

    [Fact]
    public async Task Resolve_ShouldFollowTheOrganizationsDefaultSet()
    {
        // Arrange
        var team = TeamWith((ActiveDate, Methodology.Scrum, false));
        var chosen = new TeamMetricDefaultsSettings().Choose(Methodology.Scrum, [Flow], [Pace, Flow, Cadenced]);
        _defaults.Setup(d => d.Get(It.IsAny<CancellationToken>())).ReturnsAsync(chosen);

        // Act
        var subject = await CreateSut().Resolve(team.Id, TestContext.Current.CancellationToken);

        // Assert
        Ours(subject!.DefaultSet).Should().Equal(Flow.Code);
    }

    [Fact]
    public async Task Resolve_ShouldLeaveOutACadencedMetric_ForAKanbanTeamWithoutACadence()
    {
        // Arrange
        var team = TeamWith((ActiveDate, Methodology.Kanban, false));

        // Act
        var subject = await CreateSut().Resolve(team.Id, TestContext.Current.CancellationToken);

        // Assert
        Ours(subject!.DefaultSet).Should().Equal(Flow.Code);
        Ours(subject.Applicable).Should().BeEquivalentTo([Flow.Code]);
    }

    [Fact]
    public async Task Resolve_ShouldApplyOnlyTheMetricsTheCurrentModelAppliesTo_NotThoseOfAnEarlierOne()
    {
        // Arrange
        var team = TeamWith((ActiveDate, Methodology.Scrum, false), (new LocalDate(2026, 6, 1), Methodology.Kanban, true));

        // Act
        var subject = await CreateSut().Resolve(team.Id, TestContext.Current.CancellationToken);

        // Assert
        Ours(subject!.Applicable).Should().BeEquivalentTo([Flow.Code, Cadenced.Code]);
        subject.Applies(Pace).Should().BeFalse("a team that has left Scrum no longer reads its sprint metrics on its cards");
    }

    [Fact]
    public async Task Resolve_ShouldNotApplyAMetricOnlyAFutureOperatingModelAppliesTo()
    {
        // Arrange
        var team = TeamWith((ActiveDate, Methodology.Kanban, false), (new LocalDate(2027, 1, 1), Methodology.Scrum, false));

        // Act
        var subject = await CreateSut().Resolve(team.Id, TestContext.Current.CancellationToken);

        // Assert
        Ours(subject!.Applicable).Should().BeEquivalentTo([Flow.Code]);
        Ours(subject.DefaultSet).Should().Equal(Flow.Code);
    }

    [Fact]
    public async Task Resolve_ShouldHaveNoDefaultSet_WithoutAnOperatingModel()
    {
        // Arrange
        var team = TeamWith();

        // Act
        var subject = await CreateSut().Resolve(team.Id, TestContext.Current.CancellationToken);

        // Assert
        subject!.DefaultSet.Should().BeEmpty();
        Ours(subject.Applicable).Should().BeEmpty();
    }

    [Fact]
    public async Task Resolve_ShouldLetAMemberOfATeamOfTeamsAboveManage()
    {
        // Arrange
        var parent = _teamOfTeamsFaker.WithActiveDate(ActiveDate).Generate();
        var team = TeamWith((ActiveDate, Methodology.Scrum, false));
        team.AddTeamMembership(parent, new MembershipDateRange(ActiveDate, null), EventActor.System, Timestamp).IsSuccess.Should().BeTrue();
        _dbContext.AddTeamOfTeams(parent);
        var employee = SignedIn();
        parent.AddMember(employee, [Guid.NewGuid()], EventActor.System, Timestamp).IsSuccess.Should().BeTrue();

        // Act
        var subject = await CreateSut().Resolve(team.Id, TestContext.Current.CancellationToken);

        // Assert
        subject!.CanManage.Should().BeTrue();
    }

    [Fact]
    public async Task Resolve_ShouldNotLetSomeoneOutsideTheTeamManage()
    {
        // Arrange
        var team = TeamWith((ActiveDate, Methodology.Scrum, false));
        SignedIn();

        // Act
        var subject = await CreateSut().Resolve(team.Id, TestContext.Current.CancellationToken);

        // Assert
        subject!.CanManage.Should().BeFalse();
    }

    [Fact]
    public async Task Resolve_ShouldBeNull_ForATeamOfTeams()
    {
        // Arrange
        var teamOfTeams = _teamOfTeamsFaker.WithActiveDate(ActiveDate).Generate();
        _dbContext.AddTeamOfTeams(teamOfTeams);

        // Act
        var subject = await CreateSut().Resolve(teamOfTeams.Id, TestContext.Current.CancellationToken);

        // Assert
        subject.Should().BeNull();
    }

    [Fact]
    public async Task Resolve_ShouldBeNull_WithoutTheTeamsViewPermission()
    {
        // Arrange
        var team = TeamWith((ActiveDate, Methodology.Scrum, false));
        _currentPrincipal.Setup(p => p.HoldsPermission(TeamAuthorization.ViewPermission, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        // Act
        var subject = await CreateSut().Resolve(team.Id, TestContext.Current.CancellationToken);

        // Assert
        subject.Should().BeNull();
    }

    private Employee SignedIn()
    {
        var employee = _employeeFaker.Generate();
        _currentPrincipal.Setup(p => p.GetEmployeeId(It.IsAny<CancellationToken>())).ReturnsAsync(employee.Id);
        return employee;
    }

    [Fact]
    public async Task Resolve_ShouldApplyAModelThatHasBegunInItsOwnZone()
    {
        // Arrange: 12:00 UTC on 19 December is already 20 December in Kiritimati (UTC+14), and still the 19th in the
        // system calendar's zone.
        var team = TeamIn(
            (ActiveDate, Methodology.Scrum, false, "Etc/UTC"),
            (new LocalDate(2026, 12, 20), Methodology.Kanban, true, "Pacific/Kiritimati"));

        // Act
        var subject = await CreateSut().Resolve(team.Id, TestContext.Current.CancellationToken);

        // Assert
        Ours(subject!.DefaultSet).Should().Equal(Flow.Code, Cadenced.Code);
        Ours(subject.Applicable).Should().BeEquivalentTo([Flow.Code, Cadenced.Code]);
    }

    [Fact]
    public async Task Resolve_ShouldLetAMemberOfTheTeamItselfManage()
    {
        // Arrange
        var team = TeamWith((ActiveDate, Methodology.Scrum, false));
        var employee = SignedIn();
        team.AddMember(employee, [Guid.NewGuid()], EventActor.System, Timestamp).IsSuccess.Should().BeTrue();

        // Act
        var subject = await CreateSut().Resolve(team.Id, TestContext.Current.CancellationToken);

        // Assert
        subject!.CanManage.Should().BeTrue();
    }

    [Fact]
    public async Task Resolve_ShouldNotLetACallerWithNoLinkedEmployeeManage()
    {
        // Arrange
        var team = TeamWith((ActiveDate, Methodology.Scrum, false));
        _currentPrincipal.Setup(p => p.GetEmployeeId(It.IsAny<CancellationToken>())).ReturnsAsync((Guid?)null);

        // Act
        var subject = await CreateSut().Resolve(team.Id, TestContext.Current.CancellationToken);

        // Assert
        subject!.CanManage.Should().BeFalse();
    }
}
