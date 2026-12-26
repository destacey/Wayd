using AwesomeAssertions;
using NodaTime;
using Wayd.Common.Application.BusinessOrganizations.Dtos;
using Wayd.Common.Application.BusinessOrganizations.Ownership.Queries;
using Wayd.Common.Application.Requests.Organization;
using Wayd.Common.Application.Requests.ProjectPortfolioManagement;
using Wayd.Common.Domain.Enums.Organization;
using Wayd.Work.Application.WorkTeams;
using Wayd.Work.Application.WorkTeams.Dtos;
using Wayd.Work.Application.WorkTeams.WorkDistribution;
using Xunit;

namespace Wayd.Work.Application.Tests.Sut.WorkTeams.WorkDistribution;

public sealed class WorkDistributionCalculatorTests
{
    private static readonly LocalDate From = new(2026, 7, 1);
    private static readonly LocalDate To = new(2026, 9, 28);
    private static readonly LocalDate Early = new(2026, 7, 10);
    private static readonly LocalDate Late = new(2026, 9, 10);

    private static readonly PpmRecordReference PortfolioA = new(Guid.NewGuid(), 1, "Customer Experience");
    private static readonly PpmRecordReference PortfolioB = new(Guid.NewGuid(), 2, "Platform Modernization");
    private static readonly PpmRecordReference ProgramA = new(Guid.NewGuid(), 10, "Digital Onboarding");
    private static readonly PpmRecordReference ThemeGrow = new(Guid.NewGuid(), 20, "Grow self-serve revenue");
    private static readonly PpmRecordReference ThemeTrust = new(Guid.NewGuid(), 21, "Trust & compliance");

    private static readonly TeamStructureTeam Root = new(Guid.NewGuid(), 1, "ART", "Platform ART", TeamType.TeamOfTeams);
    private static readonly TeamStructureTeam Engineering = new(Guid.NewGuid(), 2, "ENG", "Engineering", TeamType.TeamOfTeams);
    private static readonly TeamStructureTeam Experience = new(Guid.NewGuid(), 3, "EXP", "Experience", TeamType.TeamOfTeams);
    private static readonly TeamStructureTeam Payments = new(Guid.NewGuid(), 4, "PAY", "Payments Team", TeamType.Team);
    private static readonly TeamStructureTeam Mobile = new(Guid.NewGuid(), 5, "MOB", "Mobile Team", TeamType.Team);

    private static readonly WorkTeamNavigationDto RootNavigation = new()
    {
        Id = Root.Id,
        Key = Root.Key,
        Name = Root.Name,
        Code = Root.Code,
        Type = "Team of Teams",
    };

    private static readonly WorkDistributionOptions ItemsByPortfolio = new(
        WorkDistributionDimension.Portfolio, WorkDistributionMeasure.Count, UnestimatedHandling.Exclude, ThemeCounting.SplitEvenly);

    private readonly Dictionary<Guid, ProjectClassification> _projects = [];

    /// <summary>Payments sizes in points and Mobile by count; both sit under Engineering the whole window.</summary>
    private static TeamStructure Structure(IEnumerable<TeamStructureMembership>? memberships = null) => new(
        Root.Id,
        [Root, Engineering, Experience, Payments, Mobile],
        memberships?.ToList() ??
        [
            new(Engineering.Id, Root.Id, From.PlusYears(-1), null),
            new(Experience.Id, Root.Id, From.PlusYears(-1), null),
            new(Payments.Id, Engineering.Id, From.PlusYears(-1), null),
            new(Mobile.Id, Engineering.Id, From.PlusYears(-1), null),
        ],
        [
            new(Payments.Id, From.PlusYears(-1), null, SizingMethod.StoryPoints),
            new(Mobile.Id, From.PlusYears(-1), null, SizingMethod.Count),
        ]);

    private ProjectClassification Project(string key, PpmRecordReference portfolio, PpmRecordReference? program = null, params PpmRecordReference[] themes)
    {
        var project = new ProjectClassification(Guid.NewGuid(), key, $"Project {key}", portfolio, program, themes, false);
        _projects[project.ProjectId] = project;
        return project;
    }

    private static WorkDistributionItem Item(TeamStructureTeam team, ProjectClassification? project = null, double? points = null, LocalDate? doneOn = null, string type = "User Story", double? effort = null) =>
        new(Guid.NewGuid(), team.Id, type, doneOn ?? Early, project?.ProjectId, points, effort, null);

    private TeamWorkDistributionDto Calculate(IReadOnlyList<WorkDistributionItem> items, WorkDistributionOptions? options = null, TeamStructure? structure = null) =>
        WorkDistributionCalculator.Calculate(RootNavigation, From, To, TeamReportCalendar.Utc, structure ?? Structure(), items, _projects, options ?? ItemsByPortfolio);

    [Fact]
    public void Calculate_ByPortfolio_PutsNoProjectLastWithSharesOfTheTotal()
    {
        // Arrange
        var small = Project("SMALL", PortfolioA);
        var large = Project("LARGE", PortfolioB);
        List<WorkDistributionItem> items = [Item(Payments, small), Item(Payments, large), Item(Payments, large), Item(Payments)];

        // Act
        var result = Calculate(items);

        // Assert
        result.Groups.Select(g => g.Name).Should().Equal("Platform Modernization", "Customer Experience", "No project");
        result.Groups.Select(g => g.Share).Should().Equal(50, 25, 25);
        result.Groups[^1].Kind.Should().Be(WorkDistributionGroupKind.NoProject);
        result.Summary.ItemsCompleted.Should().Be(4);
        result.Summary.NoProjectItems.Should().Be(1);
        result.Summary.NoProjectShare.Should().Be(25);
    }

    [Fact]
    public void Calculate_TeamOfTeams_RollsWorkUpEveryLevel()
    {
        // Arrange
        var project = Project("ONE", PortfolioA);
        List<WorkDistributionItem> items = [Item(Payments, project), Item(Mobile, project), Item(Mobile)];

        // Act
        var result = Calculate(items);

        // Assert
        result.Teams.Select(r => (r.Name, r.Level)).Should().Equal(
            ("Platform ART", 0), ("Engineering", 1), ("Mobile Team", 2), ("Payments Team", 2), ("Experience", 1));
        result.Teams.Single(r => r.TeamId == Root.Id).Items.Should().Be(3);
        result.Teams.Single(r => r.TeamId == Engineering.Id).Items.Should().Be(3);
        result.Teams.Single(r => r.TeamId == Mobile.Id).Cells.Select(c => c.Share).Should().Equal(50, 50);
    }

    [Fact]
    public void Calculate_TeamThatMoved_RollsUpToItsParentOnTheDayTheWorkWasDone()
    {
        // Arrange
        var moveDate = new LocalDate(2026, 8, 15);
        var structure = Structure(
        [
            new(Engineering.Id, Root.Id, From.PlusYears(-1), null),
            new(Experience.Id, Root.Id, From.PlusYears(-1), null),
            new(Payments.Id, Engineering.Id, From.PlusYears(-1), null),
            new(Mobile.Id, Engineering.Id, From.PlusYears(-1), moveDate.PlusDays(-1)),
            new(Mobile.Id, Experience.Id, moveDate, null),
        ]);
        List<WorkDistributionItem> items = [Item(Mobile, doneOn: Early), Item(Mobile, doneOn: Late), Item(Mobile, doneOn: Late)];

        // Act
        var result = Calculate(items, structure: structure);

        // Assert
        result.Teams.Single(r => r.TeamId == Engineering.Id).Items.Should().Be(1);
        result.Teams.Single(r => r.TeamId == Experience.Id).Items.Should().Be(2);
        result.Teams.Single(r => r.TeamId == Mobile.Id).ParentId.Should().Be(Experience.Id);
    }

    [Fact]
    public void Calculate_WorkDoneOutsideTheWindow_IsLeftOut()
    {
        // Arrange
        var project = Project("ONE", PortfolioA);
        List<WorkDistributionItem> items =
        [
            Item(Payments, project, doneOn: From.PlusDays(-1)),
            Item(Payments, project, doneOn: From),
            Item(Payments, project, doneOn: To),
            Item(Payments, project, doneOn: To.PlusDays(1)),
        ];

        // Act
        var result = Calculate(items);

        // Assert
        result.Summary.ItemsCompleted.Should().Be(2);
        result.Periods.Sum(p => p.Items).Should().Be(2);
    }

    [Fact]
    public void Calculate_WorkDoneWhileOutsideTheHierarchy_IsLeftOut()
    {
        // Arrange
        var joined = new LocalDate(2026, 8, 1);
        var structure = Structure(
        [
            new(Engineering.Id, Root.Id, From.PlusYears(-1), null),
            new(Payments.Id, Engineering.Id, joined, null),
        ]);
        List<WorkDistributionItem> items = [Item(Payments, doneOn: Early), Item(Payments, doneOn: Late)];

        // Act
        var result = Calculate(items, structure: structure);

        // Assert
        result.Summary.ItemsCompleted.Should().Be(1);
    }

    [Fact]
    public void Calculate_ByProgram_SeparatesAProjectWithNoProgramFromNoProject()
    {
        // Arrange
        var inProgram = Project("IN", PortfolioA, ProgramA);
        var direct = Project("DIRECT", PortfolioA);
        List<WorkDistributionItem> items = [Item(Payments, inProgram), Item(Payments, direct), Item(Payments)];

        // Act
        var result = Calculate(items, ItemsByPortfolio with { Dimension = WorkDistributionDimension.Program });

        // Assert
        result.Groups.Select(g => (g.Name, g.Kind)).Should().Equal(
            ("Digital Onboarding", WorkDistributionGroupKind.Record),
            ("No program", WorkDistributionGroupKind.MissingLevel),
            ("No project", WorkDistributionGroupKind.NoProject));
        result.Groups[1].ProjectKeys.Should().Equal("DIRECT");
        result.Groups[0].Portfolio!.Name.Should().Be(PortfolioA.Name);
    }

    [Fact]
    public void Calculate_ThemesSplitEvenly_AddsUpToAHundred()
    {
        // Arrange
        var both = Project("BOTH", PortfolioA, null, ThemeGrow, ThemeTrust);
        var grow = Project("GROW", PortfolioA, null, ThemeGrow);
        List<WorkDistributionItem> items = [Item(Payments, both), Item(Payments, grow)];

        // Act
        var result = Calculate(items, ItemsByPortfolio with { Dimension = WorkDistributionDimension.StrategicTheme });

        // Assert
        result.Groups.Select(g => (g.Name, g.Items)).Should().Equal((ThemeGrow.Name, 1.5), (ThemeTrust.Name, 0.5));
        result.Groups.Sum(g => g.Share).Should().Be(100);
    }

    [Fact]
    public void Calculate_ThemesCountedFully_CreditsEachThemeInFull()
    {
        // Arrange
        var both = Project("BOTH", PortfolioA, null, ThemeGrow, ThemeTrust);
        var grow = Project("GROW", PortfolioA, null, ThemeGrow);
        List<WorkDistributionItem> items = [Item(Payments, both), Item(Payments, grow)];
        var options = ItemsByPortfolio with { Dimension = WorkDistributionDimension.StrategicTheme, ThemeCounting = ThemeCounting.CountFully };

        // Act
        var result = Calculate(items, options);

        // Assert
        result.Groups.Select(g => (g.Name, g.Share)).Should().Equal((ThemeGrow.Name, 100.0), (ThemeTrust.Name, 50.0));
    }

    [Fact]
    public void Calculate_ProjectWithoutThemes_IsNoTheme()
    {
        // Arrange
        var bare = Project("BARE", PortfolioA);
        List<WorkDistributionItem> items = [Item(Payments, bare), Item(Payments)];

        // Act
        var result = Calculate(items, ItemsByPortfolio with { Dimension = WorkDistributionDimension.StrategicTheme });

        // Assert
        result.Groups.Select(g => (g.Name, g.Kind)).Should().Equal(
            ("No theme", WorkDistributionGroupKind.MissingLevel),
            ("No project", WorkDistributionGroupKind.NoProject));
    }

    [Fact]
    public void Calculate_StoryPoints_LeavesOutCountSizedTeamsAndUnestimatedItems()
    {
        // Arrange
        var project = Project("ONE", PortfolioA);
        List<WorkDistributionItem> items = [Item(Payments, project, 5), Item(Payments, project), Item(Mobile, project)];
        var options = ItemsByPortfolio with { Measure = WorkDistributionMeasure.StoryPoints };

        // Act
        var result = Calculate(items, options);

        // Assert
        result.Groups.Should().ContainSingle().Which.Value.Should().Be(5);
        result.Summary.ItemsInPointSizedTeams.Should().Be(2);
        result.Summary.EstimatedItems.Should().Be(1);
        result.Summary.ExcludedTeams.Select(t => t.Id).Should().Equal(Mobile.Id);
        result.Teams.Single(r => r.TeamId == Mobile.Id).Excluded.Should().BeTrue();
        result.Teams.Single(r => r.TeamId == Engineering.Id).Excluded.Should().BeFalse();
    }

    [Fact]
    public void Calculate_TeamAverage_FillsFromTheSameTeamAndWorkType()
    {
        // Arrange
        var project = Project("ONE", PortfolioA);
        List<WorkDistributionItem> items =
        [
            Item(Payments, project, 8),
            Item(Payments, project, 1, type: "Bug"),
            Item(Payments, project, 3, type: "Bug"),
            Item(Payments, project, type: "Bug"),
        ];
        var options = ItemsByPortfolio with { Measure = WorkDistributionMeasure.StoryPoints, Unestimated = UnestimatedHandling.TeamAverage };

        // Act
        var result = Calculate(items, options);

        // Assert
        result.Summary.StoryPoints.Should().Be(12);
        result.Summary.FilledItems.Should().Be(1);
        result.Summary.FilledStoryPoints.Should().Be(2);
        result.Groups.Single().Value.Should().Be(14);
        result.Groups.Single().FilledStoryPoints.Should().Be(2);
    }

    [Fact]
    public void Calculate_TeamEffort_WeighsEachTeamByItsShareOfItems()
    {
        // Arrange
        var x = Project("X", PortfolioA);
        var y = Project("Y", PortfolioB);
        List<WorkDistributionItem> items = [Item(Payments, x, 1), Item(Payments, y, 3), Item(Mobile, y), Item(Mobile, y)];
        var options = ItemsByPortfolio with { Measure = WorkDistributionMeasure.TeamEffort };

        // Act
        var result = Calculate(items, options);

        // Assert
        result.Groups.Select(g => (g.Name, g.Share)).Should().Equal((PortfolioB.Name, 87.5), (PortfolioA.Name, 12.5));
        result.Summary.ExcludedTeams.Should().BeEmpty();
    }

    [Fact]
    public void Calculate_StoryPoints_CountsZeroAsAnEstimateAndDoesNotFillIt()
    {
        // Arrange
        var project = Project("ONE", PortfolioA);
        List<WorkDistributionItem> items = [Item(Payments, project, 0), Item(Payments, project, 4)];
        var options = ItemsByPortfolio with { Measure = WorkDistributionMeasure.StoryPoints, Unestimated = UnestimatedHandling.TeamAverage };

        // Act
        var result = Calculate(items, options);

        // Assert
        result.Summary.EstimatedItems.Should().Be(2);
        result.Summary.FilledItems.Should().Be(0);
        result.Groups.Single().Value.Should().Be(4);
    }

    [Fact]
    public void Calculate_StoryPoints_LeavesOutTeamsSizingInEffortEvenWithStoryPoints()
    {
        // Arrange
        var project = Project("ONE", PortfolioA);
        var structure = Structure() with
        {
            SizingPeriods =
            [
                new(Payments.Id, From.PlusYears(-1), null, SizingMethod.StoryPoints),
                new(Mobile.Id, From.PlusYears(-1), null, SizingMethod.Effort),
            ],
        };
        List<WorkDistributionItem> items = [Item(Payments, project, 5), Item(Mobile, project, 8, effort: 20)];
        var options = ItemsByPortfolio with { Measure = WorkDistributionMeasure.StoryPoints };

        // Act
        var result = Calculate(items, options, structure);

        // Assert
        result.Groups.Single().Value.Should().Be(5);
        result.Summary.ExcludedTeams.Select(t => t.Id).Should().Equal(Mobile.Id);
    }

    [Fact]
    public void Calculate_TeamEffort_MeasuresEachTeamInItsOwnSizingMethod()
    {
        // Arrange
        var x = Project("X", PortfolioA);
        var y = Project("Y", PortfolioB);
        var structure = Structure() with
        {
            SizingPeriods =
            [
                new(Payments.Id, From.PlusYears(-1), null, SizingMethod.StoryPoints),
                new(Mobile.Id, From.PlusYears(-1), null, SizingMethod.Effort),
            ],
        };
        List<WorkDistributionItem> items =
        [
            Item(Payments, x, 1),
            Item(Payments, y, 1),
            Item(Mobile, x, 9, effort: 30),
            Item(Mobile, y, 1, effort: 10),
        ];
        var options = ItemsByPortfolio with { Measure = WorkDistributionMeasure.TeamEffort };

        // Act
        var result = Calculate(items, options, structure);

        // Assert: Payments splits evenly by points (25 + 25), Mobile 3:1 by effort, not its points (37.5 + 12.5).
        result.Groups.Select(g => (g.Name, g.Share)).Should().Equal((PortfolioA.Name, 62.5), (PortfolioB.Name, 37.5));
    }

    [Fact]
    public void Calculate_TeamEffort_EffortFilledFromTheTeamAverage_IsNotReportedAsStoryPoints()
    {
        // Arrange
        var project = Project("ONE", PortfolioA);
        var structure = Structure() with
        {
            SizingPeriods =
            [
                new(Payments.Id, From.PlusYears(-1), null, SizingMethod.StoryPoints),
                new(Mobile.Id, From.PlusYears(-1), null, SizingMethod.Effort),
            ],
        };
        List<WorkDistributionItem> items = [Item(Mobile, project, effort: 10), Item(Mobile, project)];
        var options = ItemsByPortfolio with { Measure = WorkDistributionMeasure.TeamEffort, Unestimated = UnestimatedHandling.TeamAverage };

        // Act
        var result = Calculate(items, options, structure);

        // Assert
        result.Summary.FilledItems.Should().Be(1);
        result.Summary.FilledStoryPoints.Should().Be(0);
        result.Groups.Single().FilledStoryPoints.Should().Be(0);
    }

    [Fact]
    public void Calculate_TeamEffort_TeamThatChangedSizingMethod_NeverAddsItsUnitsTogether()
    {
        // Arrange
        var x = Project("X", PortfolioA);
        var y = Project("Y", PortfolioB);
        var switchedToEffort = new LocalDate(2026, 8, 1);
        var structure = Structure() with
        {
            SizingPeriods =
            [
                new(Payments.Id, From.PlusYears(-1), switchedToEffort.PlusDays(-1), SizingMethod.StoryPoints),
                new(Payments.Id, switchedToEffort, null, SizingMethod.Effort),
            ],
        };
        List<WorkDistributionItem> items =
        [
            Item(Payments, x, 1, doneOn: Early),
            Item(Payments, y, 3, doneOn: Early),
            Item(Payments, x, doneOn: Late, effort: 30),
            Item(Payments, y, doneOn: Late, effort: 10),
        ];
        var options = ItemsByPortfolio with { Measure = WorkDistributionMeasure.TeamEffort };

        // Act
        var result = Calculate(items, options, structure);

        // Assert: each unit carries half the items, so x = 50 × 1/4 + 50 × 30/40, and y the rest. Adding the
        // raw values (1 + 30 of 44) would give x about 70%.
        result.Groups.Select(g => (g.Name, g.Share)).Should().Equal((PortfolioA.Name, 50.0), (PortfolioB.Name, 50.0));
    }

    [Fact]
    public void Calculate_ByWorkType_ReportsTheNoProjectPartOfEachType()
    {
        // Arrange
        var project = Project("ONE", PortfolioA);
        List<WorkDistributionItem> items =
        [
            Item(Payments, project, type: "Bug"),
            Item(Payments, type: "Bug"),
            Item(Payments, type: "bug "),
            Item(Payments, project),
        ];

        // Act
        var result = Calculate(items, ItemsByPortfolio with { Dimension = WorkDistributionDimension.WorkType });

        // Assert
        var bug = result.Groups.First();
        bug.Name.Should().Be("Bug");
        bug.Items.Should().Be(3);
        bug.NoProjectShare.Should().BeApproximately(66.67, 0.01);
        result.Groups.Should().NotContain(g => g.Kind == WorkDistributionGroupKind.NoProject);
    }

    [Fact]
    public void Calculate_ThreeMonthWindow_BucketsInTwoWeeks()
    {
        // Arrange
        var project = Project("ONE", PortfolioA);
        List<WorkDistributionItem> items = [Item(Payments, project, doneOn: From), Item(Payments, doneOn: To)];

        // Act
        var result = Calculate(items);

        // Assert
        result.Periods.Should().HaveCount(7);
        result.Periods[0].Should().Match<WorkDistributionPeriodDto>(p => p.Start == From && p.End == From.PlusDays(13) && p.Items == 1);
        result.Periods[^1].End.Should().Be(To);
        result.Periods[^1].NoProjectShare.Should().Be(100);
        result.Periods[0].Shares.Should().Equal(100, 0);
    }

    [Fact]
    public void Calculate_NamesTheTeamThatDidTheMostInEachGroup()
    {
        // Arrange
        var project = Project("ONE", PortfolioA);
        List<WorkDistributionItem> items = [Item(Payments, project), Item(Mobile, project), Item(Mobile, project)];

        // Act
        var result = Calculate(items);

        // Assert
        result.Groups.Single().LargestContributor.Should().Be(new WorkDistributionContributorDto(Mobile.Id, Mobile.Code, Mobile.Name, 2, 2));
    }

    private static readonly BusinessOrganizationReferenceDto Emea = new(Guid.NewGuid(), 1, "EMEA", "Europe");
    private static readonly BusinessOrganizationReferenceDto Apac = new(Guid.NewGuid(), 2, "APAC", "Asia Pacific");
    private static readonly LocalDate HandOver = new(2026, 8, 15);
    private static readonly LocalDate Today = new(2026, 11, 29);

    private static WorkDistributionOwners Owners(params (TeamStructureTeam Team, BusinessOrganizationReferenceDto Owner, LocalDate Start, LocalDate End)[] periods) => new(
        new RecordOwners(
            [.. periods.Select(p => new ResolvedOwnerPeriod(p.Team.Id, p.Owner.Id, p.Start, p.End, null))],
            new[] { Emea, Apac }.ToDictionary(o => o.Id)),
        Today,
        new CurrentTeamOwners(periods.GroupBy(p => p.Team.Id).ToDictionary(g => g.Key, g => g.MaxBy(p => p.Start).Owner)));

    private TeamWorkDistributionDto CalculateByOwner(
        IReadOnlyList<WorkDistributionItem> items, WorkDistributionOwners owners, TeamRelationships relationships, TeamStructure? structure = null) =>
        WorkDistributionCalculator.Calculate(
            RootNavigation, From, To, TeamReportCalendar.Utc, structure ?? Structure(), items, _projects,
            ItemsByPortfolio with { Dimension = WorkDistributionDimension.BusinessOrganization, TeamRelationships = relationships }, owners);

    [Theory]
    [InlineData(TeamRelationships.Current, 0, 3)]
    [InlineData(TeamRelationships.Historical, 2, 1)]
    public void Calculate_ByBusinessOrganization_PutsWorkUnderTheOwnerOfTheRelationships(TeamRelationships relationships, double emea, double apac)
    {
        // Arrange — one item on the last day under Europe, one on the first under Asia Pacific
        var owners = Owners((Payments, Emea, From, HandOver.PlusDays(-1)), (Payments, Apac, HandOver, Today));
        List<WorkDistributionItem> items =
            [Item(Payments, doneOn: Early), Item(Payments, doneOn: HandOver.PlusDays(-1)), Item(Payments, doneOn: HandOver)];

        // Act
        var result = CalculateByOwner(items, owners, relationships);

        // Assert
        (result.Groups.SingleOrDefault(g => g.RecordId == Emea.Id)?.Items ?? 0).Should().Be(emea);
        var group = result.Groups.Single(g => g.RecordId == Apac.Id);
        (group.Items, group.Name, group.RecordKey, group.RecordCode, group.Kind).Should().Be((apac, "Asia Pacific", "2", "APAC", WorkDistributionGroupKind.Record));
        (result.Dimension, result.TeamRelationships).Should().Be((WorkDistributionDimension.BusinessOrganization, relationships));
    }

    [Theory]
    [InlineData(TeamRelationships.Current)]
    [InlineData(TeamRelationships.Historical)]
    public void Calculate_ByBusinessOrganization_NamesAChangeOnceForEveryTeamThatChangedWithIt(TeamRelationships relationships)
    {
        // Arrange
        var owners = Owners(
            (Payments, Emea, From, HandOver.PlusDays(-1)), (Payments, Apac, HandOver, Today),
            (Mobile, Emea, From, HandOver.PlusDays(-1)), (Mobile, Apac, HandOver, Today));

        // Act
        var result = CalculateByOwner([Item(Payments), Item(Mobile)], owners, relationships);

        // Assert
        var change = result.OwnerChanges.Should().ContainSingle().Subject;
        (change.Date, change.From, change.To).Should().Be((HandOver, Emea, Apac));
        change.Teams.Select(t => t.Name).Should().Equal("Mobile Team", "Payments Team");
    }

    [Fact]
    public void Calculate_ByBusinessOrganization_LeavesOutChangesOutsideTheRangeAndOfTeamsWithNoWork()
    {
        // Arrange — Payments changes the day after the range, Mobile inside it but without completed work
        var owners = Owners(
            (Payments, Emea, From, To), (Payments, Apac, To.PlusDays(1), Today),
            (Mobile, Emea, From, HandOver.PlusDays(-1)), (Mobile, Apac, HandOver, Today));

        // Act
        var result = CalculateByOwner([Item(Payments)], owners, TeamRelationships.Historical);

        // Assert
        result.OwnerChanges.Should().BeEmpty();
        result.Groups.Select(g => g.Name).Should().Equal("Europe");
    }

    [Fact]
    public void Calculate_ByBusinessOrganization_ATeamThatTakesItsOwnerByJoiningHasNotChangedOwner()
    {
        // Arrange
        var structure = Structure(
        [
            new(Engineering.Id, Root.Id, From.PlusYears(-1), null),
            new(Mobile.Id, Engineering.Id, HandOver, null),
        ]);
        var owners = Owners((Mobile, Emea, From, HandOver.PlusDays(-1)), (Mobile, Apac, HandOver, Today));

        // Act
        var result = CalculateByOwner([Item(Mobile, doneOn: Late)], owners, TeamRelationships.Historical, structure);

        // Assert
        result.Summary.ItemsCompleted.Should().Be(1);
        result.OwnerChanges.Should().BeEmpty();
    }

    [Fact]
    public void Calculate_ByBusinessOrganization_OnATeamsOwnReport_ComparesOnlyTheDaysItWasActive()
    {
        // Arrange — the tree's top answers for the days before the team existed and after it closed
        var opened = new LocalDate(2026, 7, 15);
        var closed = new LocalDate(2026, 9, 15);
        var structure = new TeamStructure(Payments.Id, [Payments with { ActiveFrom = opened, ActiveTo = closed }], [], []);
        var owners = Owners(
            (Payments, Emea, From, opened.PlusDays(-1)),
            (Payments, Apac, opened, HandOver.PlusDays(-1)),
            (Payments, Emea, HandOver, closed),
            (Payments, Apac, closed.PlusDays(1), Today));

        // Act
        var result = CalculateByOwner([Item(Payments, doneOn: Late)], owners, TeamRelationships.Historical, structure);

        // Assert
        result.OwnerChanges.Select(c => (c.Date, c.From.Code, c.To.Code)).Should().Equal((HandOver, "APAC", "EMEA"));
    }

    [Fact]
    public void Calculate_ByBusinessOrganization_NamesAMoveBetweenParentsWithDifferentOwners()
    {
        // Arrange
        var structure = Structure(
        [
            new(Engineering.Id, Root.Id, From.PlusYears(-1), null),
            new(Experience.Id, Root.Id, From.PlusYears(-1), null),
            new(Mobile.Id, Engineering.Id, From.PlusYears(-1), HandOver.PlusDays(-1)),
            new(Mobile.Id, Experience.Id, HandOver, null),
        ]);
        var owners = Owners((Mobile, Emea, From, HandOver.PlusDays(-1)), (Mobile, Apac, HandOver, Today));

        // Act
        var result = CalculateByOwner([Item(Mobile)], owners, TeamRelationships.Current, structure);

        // Assert
        result.OwnerChanges.Select(c => (c.Date, c.From.Code, c.To.Code)).Should().Equal((HandOver, "EMEA", "APAC"));
    }

    [Fact]
    public void Calculate_ByBusinessOrganization_LeavesOutAPlannedChange()
    {
        // Arrange
        var owners = Owners((Payments, Emea, From, HandOver.PlusDays(-1)), (Payments, Apac, HandOver, To))
            with { Today = HandOver.PlusDays(-1) };

        // Act
        var result = CalculateByOwner([Item(Payments)], owners, TeamRelationships.Current);

        // Assert
        result.OwnerChanges.Should().BeEmpty();
    }

    private static readonly WorkDistributionOptions Current = ItemsByPortfolio with { TeamRelationships = TeamRelationships.Current };

    /// <summary>The structure by current relationships, with each team beneath the one parent it has now.</summary>
    private static TeamStructure CurrentStructure(IReadOnlyList<TeamStructureTeam> teams, params (TeamStructureTeam Child, TeamStructureTeam Parent)[] memberships) => new(
        Root.Id,
        [Root, .. teams],
        [.. memberships.Select(m => new TeamStructureMembership(m.Child.Id, m.Parent.Id, LocalDate.MinIsoValue, null))],
        []);

    [Fact]
    public void Calculate_ByCurrentRelationships_CountsAllOfATeamsWorkUnderItsPresentParent()
    {
        // Arrange — Mobile moved from Engineering to Experience between its two items
        var structure = CurrentStructure([Engineering, Experience, Mobile], (Engineering, Root), (Experience, Root), (Mobile, Experience));

        // Act
        var result = Calculate([Item(Mobile, doneOn: Early), Item(Mobile, doneOn: Late)], Current, structure);

        // Assert
        result.Teams.Select(t => (t.Name, t.Items)).Should().Equal(("Platform ART", 2), ("Engineering", 0), ("Experience", 2), ("Mobile Team", 2));
        result.TeamRelationships.Should().Be(TeamRelationships.Current);
        result.LeftOut.Should().BeNull();
    }

    [Fact]
    public void Calculate_ByCurrentRelationships_SaysWhatIsLeftOutBecauseItsTeamHasMovedOut()
    {
        // Arrange — Mobile was under the root until the hand-over, so only its early item was ever this report's work
        var historical = Structure(
        [
            new(Engineering.Id, Root.Id, From.PlusYears(-1), null),
            new(Payments.Id, Engineering.Id, From.PlusYears(-1), null),
            new(Mobile.Id, Engineering.Id, From.PlusYears(-1), HandOver.PlusDays(-1)),
        ]);
        var structure = CurrentStructure([Engineering, Payments], (Engineering, Root), (Payments, Engineering));

        // Act
        var result = WorkDistributionCalculator.Calculate(
            RootNavigation, From, To, TeamReportCalendar.Utc, structure,
            [Item(Payments), Item(Mobile, doneOn: Early), Item(Mobile, doneOn: Late)], _projects, Current, historical: historical);

        // Assert
        result.Summary.ItemsCompleted.Should().Be(1);
        result.LeftOut!.Items.Should().Be(1);
        result.LeftOut.Teams.Should().Equal(new WorkDistributionTeamReferenceDto(Mobile.Id, Mobile.Code, Mobile.Name));
    }

    [Fact]
    public void Calculate_ByCurrentRelationships_ListsTeamsClosedBeforeTheRangeOnlyWhenTheyHoldUpWork()
    {
        // Arrange — Engineering closed long ago but Payments, which did work, is still placed beneath it
        var longAgo = From.PlusYears(-1);
        var engineering = Engineering with { ActiveTo = longAgo };
        var experience = Experience with { ActiveTo = longAgo };
        var structure = CurrentStructure([engineering, experience, Payments, Mobile with { ActiveTo = longAgo }],
            (engineering, Root), (experience, Root), (Payments, engineering), (Mobile, experience));

        // Act
        var result = Calculate([Item(Payments)], Current, structure);

        // Assert
        result.Teams.Select(t => t.Name).Should().Equal("Platform ART", "Engineering", "Payments Team");
    }
}
