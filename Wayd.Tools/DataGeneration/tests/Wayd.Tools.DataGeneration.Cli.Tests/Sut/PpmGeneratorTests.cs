using AwesomeAssertions;
using Wayd.Tools.DataGeneration.Cli.Generation;

namespace Wayd.Tools.DataGeneration.Cli.Tests.Sut;

public class PpmGeneratorTests
{
    /// <summary>
    /// Today, read once for the whole class. Nearly every assertion here is about where work sits relative
    /// to now — what has finished, what is in flight, what has not started — so a fixed date would freeze
    /// the very relationship being asserted. But reading the clock per call means a run crossing UTC
    /// midnight anchors two contexts to different days, and several tests build their org and their PPM
    /// from separate calls, so the two halves of one dataset would disagree about when now is.
    /// </summary>
    private static readonly DateOnly _asOf = DateOnly.FromDateTime(DateTime.UtcNow);

    /// <summary>A context for one test, all of them sharing the class's single today.</summary>
    private static GenerationContext ContextOf(int seed) =>
        new() { AsOf = _asOf, Seed = seed };

    private static GeneratedPpm Generate(PpmOptions? ppmOptions = null, OrgOptions? orgOptions = null, int seed = 1234)
    {
        var context = ContextOf(seed);
        var org = new OrgGenerator(orgOptions ?? new OrgOptions { ValueStreams = 3, Teams = 15 }, context).Generate();
        return new PpmGenerator(org.Structure, ppmOptions ?? new PpmOptions(), context).Generate();
    }

    private static IEnumerable<string> Split(string? value) =>
        string.IsNullOrWhiteSpace(value) ? [] : value.Split(';');

    [Fact]
    public void Generate_EveryProjectCarriesExactlyTheTransitionDatesItsStatusAllows()
    {
        // Arrange — the import rejects a date for a state the project never reached, and rejects a
        // missing one for a state it did, so a mismatch here fails the whole file at upload
        var ppm = Generate();

        // Act
        var wrong = ppm.Projects
            .Where(p => p.ActivatedOn.HasValue != Reached(p.Status) || p.ClosedOn.HasValue != Closed(p.Status))
            .Select(p => $"{p.Key} ({p.Status})")
            .ToList();

        // Assert
        wrong.Should().BeEmpty();
    }

    [Fact]
    public void Generate_AFinishedProjectsDeliverablesAreAllClosed()
    {
        // Arrange — the import refuses an open deliverable on a completed or canceled project, so one here
        // fails that project's whole group at upload
        var ppm = Generate();
        var finished = ppm.Projects.Where(p => Closed(p.Status)).Select(p => p.Key).ToHashSet();

        // Act
        var open = ppm.ProjectDeliverables
            .Where(d => finished.Contains(d.ProjectKey) && d.Status is not ("Accepted" or "Descoped"))
            .Select(d => $"{d.ProjectKey}: {d.Name} ({d.Status})")
            .ToList();

        // Assert
        finished.Should().NotBeEmpty();
        open.Should().BeEmpty();
    }

    [Fact]
    public void Generate_DescopedDeliverablesSayWhyAndOthersStateNoReason()
    {
        // Arrange — descoping needs a reason, so a descoped row without one is refused
        var ppm = Generate();

        // Act
        var descoped = ppm.ProjectDeliverables.Where(d => d.Status == "Descoped").ToList();
        var others = ppm.ProjectDeliverables.Where(d => d.Status != "Descoped").ToList();

        // Assert
        descoped.Should().NotBeEmpty().And.AllSatisfy(d => d.StatusReason.Should().NotBeNullOrWhiteSpace());
        others.Should().NotBeEmpty().And.AllSatisfy(d => d.StatusReason.Should().BeNull());
    }

    [Fact]
    public void Generate_AProjectNotYetStartedHasStartedNoDeliverable()
    {
        // Arrange
        var ppm = Generate();
        var notStarted = ppm.Projects.Where(p => !Reached(p.Status)).Select(p => p.Key).ToHashSet();

        // Act
        var deliverables = ppm.ProjectDeliverables.Where(d => notStarted.Contains(d.ProjectKey)).ToList();

        // Assert
        deliverables.Should().NotBeEmpty().And.AllSatisfy(d => d.Status.Should().Be("NotStarted"));
    }

    [Fact]
    public void Generate_DeliverableNamesAreUniqueWithinAProjectAndInDeliveryOrder()
    {
        // Arrange — the import refuses two deliverables of one project with the same name
        var ppm = Generate();

        // Act
        var byProject = ppm.ProjectDeliverables.GroupBy(d => d.ProjectKey).ToList();

        // Assert
        byProject.Should().NotBeEmpty().And.AllSatisfy(g =>
        {
            g.Select(d => d.Name).Should().OnlyHaveUniqueItems();
            g.Select(d => d.TargetDate).Should().BeInAscendingOrder();
        });
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(4, 2, 6)]
    public void Generate_GivesEachProjectAboutTheAskedNumberOfDeliverables(int perProject, int min, int max)
    {
        // Arrange
        var options = new PpmOptions { DeliverablesPerProject = perProject };

        // Act
        var ppm = Generate(options);
        var counts = ppm.Projects.Select(p => ppm.ProjectDeliverables.Count(d => d.ProjectKey == p.Key)).ToList();

        // Assert
        counts.Should().NotBeEmpty().And.AllSatisfy(c => c.Should().BeInRange(min, max));
    }

    [Fact]
    public void Generate_AddingDeliverablesLeavesTheRestOfTheDatasetUnchanged()
    {
        // Arrange — deliverables draw from their own stream, so adding them leaves a seed's projects unchanged
        var without = Generate(new PpmOptions { DeliverablesPerProject = 0 });

        // Act
        var with = Generate(new PpmOptions { DeliverablesPerProject = 4 });

        // Assert
        with.Projects.Select(p => (p.Key, p.Status, p.Owners)).Should().Equal(without.Projects.Select(p => (p.Key, p.Status, p.Owners)));
        with.ProjectTasks.Count.Should().Be(without.ProjectTasks.Count);
    }

    [Fact]
    public void Generate_MostTopLevelTasksServeOneDeliverableAFewTwoAndSomeNone()
    {
        // Arrange
        var ppm = Generate();

        // Act
        var topLevel = ppm.ProjectTasks.Where(t => t.ParentTaskName is null).ToList();
        var servedBy = topLevel.Select(t => Split(t.Deliverables).Count()).ToList();

        // Assert
        topLevel.Should().NotBeEmpty();
        servedBy.Should().NotBeEmpty().And.OnlyContain(n => n <= 2);
        servedBy.Count(n => n == 1).Should().BeGreaterThan(servedBy.Count / 2, "most top-level tasks serve one deliverable");
        servedBy.Should().Contain(2, "a few serve two");
        servedBy.Should().Contain(0, "some serve none");
    }

    [Fact]
    public void Generate_OnlyTopLevelTasksServeDeliverablesAndOnlyTheirOwnProjects()
    {
        // Arrange — a subtask already counts toward its parent's deliverable, and the import rejects a
        // deliverable of another project
        var ppm = Generate();
        var deliverablesByProject = ppm.ProjectDeliverables.ToLookup(d => d.ProjectKey, d => d.Name);

        // Act
        var subtasksLinked = ppm.ProjectTasks.Where(t => t.ParentTaskName is not null && t.Deliverables is not null).ToList();
        var foreign = ppm.ProjectTasks
            .SelectMany(t => Split(t.Deliverables).Select(name => (t.ProjectKey, name)))
            .Where(link => !deliverablesByProject[link.ProjectKey].Contains(link.name))
            .ToList();

        // Assert
        subtasksLinked.Should().BeEmpty();
        foreign.Should().BeEmpty();
    }

    [Fact]
    public void Generate_LinkingTasksLeavesTheTasksAndDeliverablesUnchanged()
    {
        // Arrange — links draw from their own stream, so linking tasks to deliverables leaves the tasks and
        // deliverables a seed produces unchanged
        var without = Generate(new PpmOptions { DeliverablesPerProject = 0 });

        // Act
        var with = Generate(new PpmOptions { DeliverablesPerProject = 4 });

        // Assert
        without.ProjectTasks.Should().NotBeEmpty().And.OnlyContain(t => t.Deliverables == null);
        with.ProjectTasks.Select(t => (t.ProjectKey, t.Name, t.Status, t.Progress))
            .Should().Equal(without.ProjectTasks.Select(t => (t.ProjectKey, t.Name, t.Status, t.Progress)));
    }

    [Fact]
    public void Generate_NothingIsProposedOnADayThatHasNotHappened()
    {
        // Arrange — the window runs two years ahead, so a record starting in the future would otherwise
        // be dated from that start and claim it was proposed then. A future project was still proposed by
        // now, and a status history showing "Proposed" as a future event is plainly wrong.
        var ppm = Generate();

        // Act
        var future = ppm.Projects.Where(p => p.CreatedOn > _asOf).Select(p => p.Key)
            .Concat(ppm.Programs.Where(p => p.CreatedOn > _asOf).Select(p => p.Name))
            .Concat(ppm.Portfolios.Where(p => p.CreatedOn > _asOf).Select(p => p.Name))
            .ToList();

        // Assert
        future.Should().BeEmpty();
    }

    [Fact]
    public void Generate_EveryProjectsTransitionDatesRunForwards()
    {
        // Arrange — the import also rejects an activation before creation, or a closure before either
        var ppm = Generate();

        // Act
        var outOfOrder = ppm.Projects
            .Where(p => (p.ActivatedOn is { } a && a < p.CreatedOn)
                || (p.ClosedOn is { } c && c < (p.ActivatedOn ?? p.CreatedOn)))
            .Select(p => p.Key)
            .ToList();

        // Assert
        outOfOrder.Should().BeEmpty();
    }

    [Fact]
    public void Generate_EveryPortfolioAndProgramIsCreatedBeforeItIsActivated()
    {
        // Arrange
        var ppm = Generate();

        // Act
        var portfolios = ppm.Portfolios.Where(p => p.ActivatedOn is { } a && a < p.CreatedOn).Select(p => p.Name);
        var programs = ppm.Programs.Where(p => p.ActivatedOn is { } a && a < p.CreatedOn).Select(p => p.Name);

        // Assert
        portfolios.Concat(programs).Should().BeEmpty();
    }

    [Fact]
    public void Generate_ProposedWorkIsNeverGivenAnActivationDate()
    {
        // Arrange — a project that has not started did not activate, and inventing a date would put a
        // stretch of delivery into its history that never happened
        var ppm = Generate();

        // Act
        var claimed = ppm.Projects
            .Where(p => !Reached(p.Status) && p.ActivatedOn is not null)
            .Select(p => p.Key)
            .ToList();

        // Assert
        claimed.Should().BeEmpty();
    }

    /// <summary>Whether a project in this status has been activated — the generator never cancels one that did not run.</summary>
    private static bool Reached(string status) =>
        status is "Active" or "Completed" or "Canceled";

    private static bool Closed(string status) => status is "Completed" or "Canceled";

    [Fact]
    public void Generate_EmitsAFinalizationForEveryProgramThatShouldEndClosed()
    {
        // Arrange — a program is imported active whatever it ends up as, because it cannot close until
        // its projects are. The finalize file is the only thing that finishes the job, so a program the
        // timeline says is over but that emits no row stays active forever. Program windows are drawn at
        // random against today, so one seed can leave every program running on some days; several cannot.
        var runs = Enumerable.Range(1234, 5).Select(seed => Generate(seed: seed)).ToList();

        // Act
        var outcomes = runs
            .Select(ppm => (
                ShouldClose: ppm.Programs
                    .Where(p => p.End is { } end && end < _asOf)
                    .Select(p => p.Name)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase),
                Finalized: ppm.Finalizations
                    .Where(f => f.Type == "Program")
                    .Select(f => f.Name)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase)))
            .ToList();

        // Assert
        outcomes.SelectMany(o => o.ShouldClose).Should()
            .NotBeEmpty("the four-year window puts some programs in the past");
        outcomes.Should().AllSatisfy(o => o.Finalized.Should().BeEquivalentTo(o.ShouldClose));
    }

    [Fact]
    public void Generate_FinalizesEveryProgramIntoAClosedStatusOnItsOwnEndDate()
    {
        // Arrange
        var ppm = Generate();
        var programEnds = ppm.Programs.ToDictionary(p => p.Name, p => p.End, StringComparer.OrdinalIgnoreCase);

        // Act
        var wrong = ppm.Finalizations
            .Where(f => f.Status is not ("Completed" or "Canceled") || f.EndDate != programEnds[f.Name])
            .Select(f => $"{f.Name} ({f.Status}, {f.EndDate:yyyy-MM-dd})")
            .ToList();

        // Assert
        wrong.Should().BeEmpty();
    }

    [Fact]
    public void Generate_FinalizesNoProgramWhileItStillHoldsAnOpenProject()
    {
        // Arrange — the domain refuses to complete or cancel a program with an open project, so a
        // finalize row naming one would fail the whole file
        var ppm = Generate();
        var finalized = ppm.Finalizations.Select(f => f.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Act
        var blocked = ppm.Projects
            .Where(p => p.ProgramName is not null
                && finalized.Contains(p.ProgramName)
                && p.Status is not ("Completed" or "Canceled"))
            .Select(p => $"{p.Key} ({p.Status}) in {p.ProgramName}")
            .ToList();

        // Assert
        blocked.Should().BeEmpty();
    }

    [Fact]
    public void Generate_EveryProgramReferencesAnExistingPortfolio()
    {
        // Arrange
        var ppm = Generate();
        var portfolioNames = ppm.Portfolios.Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Act
        var dangling = ppm.Programs.Where(p => !portfolioNames.Contains(p.PortfolioName)).ToList();

        // Assert
        dangling.Should().BeEmpty();
    }

    [Fact]
    public void Generate_EveryProjectReferencesAnExistingPortfolio()
    {
        // Arrange
        var ppm = Generate();
        var portfolioNames = ppm.Portfolios.Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Act
        var dangling = ppm.Projects.Where(p => !portfolioNames.Contains(p.PortfolioName)).ToList();

        // Assert
        dangling.Should().BeEmpty();
    }

    [Fact]
    public void Generate_EveryProjectProgramReferenceResolves()
    {
        // Arrange
        var ppm = Generate();
        var programNames = ppm.Programs.Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Act
        var dangling = ppm.Projects
            .Where(p => p.ProgramName is not null && !programNames.Contains(p.ProgramName))
            .ToList();

        // Assert
        dangling.Should().BeEmpty();
    }

    [Fact]
    public void Generate_EachPortfolioHasSeveralThematicPrograms()
    {
        // Arrange — programs are the portfolio's thematic groupings, so a portfolio runs a handful, not one.
        var ppm = Generate();
        // Value-stream portfolios are the ones with programs; function portfolios are portfolio-direct. The
        // value-stream description ends "… value stream." (singular), while function ones say "value streams".
        var valueStreamPortfolios = ppm.Portfolios
            .Where(p => p.Description.EndsWith("value stream."))
            .Select(p => p.Name)
            .ToList();

        // Act
        var programCounts = valueStreamPortfolios
            .ToDictionary(name => name, name => ppm.Programs.Count(pr => string.Equals(pr.PortfolioName, name, StringComparison.OrdinalIgnoreCase)));

        // Assert — every value-stream portfolio has more than one program.
        programCounts.Values.Should().NotBeEmpty().And.OnlyContain(c => c > 1);
    }

    [Fact]
    public void Generate_ProgramNamesAreThematic()
    {
        // Arrange — program names are built from a theme (Modernization, Integrations, …), not an ART.
        var ppm = Generate();
        var themeWords = PpmVocabulary.ProgramThemes.Select(t => t.Name);

        // Act / Assert — every program name contains one of the theme names.
        ppm.Programs.Should().NotBeEmpty().And.OnlyContain(p => themeWords.Any(t => p.Name.Contains(t)));
    }

    [Fact]
    public void Generate_AssignedProgramWindowCoversTheProject()
    {
        // Arrange — a project can only belong to a program whose own window contains the project's window.
        var ppm = Generate();
        var programsByName = ppm.Programs.ToDictionary(p => p.Name, StringComparer.OrdinalIgnoreCase);

        // Act
        var violations = ppm.Projects
            .Where(p => p.ProgramName is not null)
            .Where(p =>
            {
                var program = programsByName[p.ProgramName!];
                return program.Start > p.Start || program.End < p.End;
            })
            .ToList();

        // Assert
        violations.Should().BeEmpty();
    }

    [Fact]
    public void Generate_SomeProjectsArePortfolioDirect()
    {
        // Arrange — a minority of projects are standalone (no program), which is realistic.
        var ppm = Generate();

        // Act
        var portfolioDirect = ppm.Projects.Count(p => p.ProgramName is null);

        // Assert — present, but the clear minority.
        portfolioDirect.Should().BeGreaterThan(0);
        ((double)portfolioDirect / ppm.Projects.Count).Should().BeLessThan(0.5);
    }

    [Fact]
    public void Generate_ProgramCountScalesWithConcurrency()
    {
        // Arrange — the knob is concurrency and the total is derived, so more concurrent programs yields more.
        var context = ContextOf(4242);
        var org = new OrgGenerator(new OrgOptions { ValueStreams = 2, Teams = 12 }, context).Generate();

        // Act
        var few = new PpmGenerator(org.Structure, new PpmOptions { ConcurrentProgramsPerPortfolio = 2 }, context).Generate();
        var many = new PpmGenerator(org.Structure, new PpmOptions { ConcurrentProgramsPerPortfolio = 5 }, context).Generate();

        // Assert
        many.Programs.Count.Should().BeGreaterThan(few.Programs.Count);
    }

    [Fact]
    public void Generate_ProjectKeysAreUnique()
    {
        // Arrange
        var ppm = Generate();

        // Act / Assert
        ppm.Projects.Select(p => p.Key).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void Generate_ProjectKeysAreValidFormat()
    {
        // Arrange — project keys are 2-20 uppercase alphanumeric characters.
        var ppm = Generate();

        // Act / Assert
        ppm.Projects.Select(p => p.Key).Should().NotBeEmpty().And.OnlyContain(k => System.Text.RegularExpressions.Regex.IsMatch(k, "^[A-Z0-9]{2,20}$"));
    }

    [Fact]
    public void Generate_EveryThemeReferenceOnProgramsAndProjectsResolves()
    {
        // Arrange
        var ppm = Generate();
        var themeNames = ppm.StrategicThemes.Select(t => t.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Act
        var badRefs = ppm.Programs.SelectMany(p => Split(p.StrategicThemes))
            .Concat(ppm.Projects.SelectMany(p => Split(p.StrategicThemes)))
            .Where(t => !themeNames.Contains(t))
            .ToList();

        // Assert
        badRefs.Should().BeEmpty();
    }

    [Fact]
    public void Generate_AllStrategicThemesAreActive()
    {
        // Arrange — only active themes can be attached to programs and projects.
        var ppm = Generate();

        // Act / Assert
        ppm.StrategicThemes.Should().NotBeEmpty().And.OnlyContain(t => t.State == "Active");
    }

    [Fact]
    public void Generate_EveryTaskReferencesAnExistingProject()
    {
        // Arrange
        var ppm = Generate();
        var projectKeys = ppm.Projects.Select(p => p.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Act
        var dangling = ppm.ProjectTasks.Where(t => !projectKeys.Contains(t.ProjectKey)).ToList();

        // Assert
        dangling.Should().BeEmpty();
    }

    [Fact]
    public void Generate_EveryTaskStageIsOnTheLifecycle()
    {
        // Arrange
        var ppm = Generate();
        var stageNames = ppm.Lifecycle.Stages.Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Act
        var badStages = ppm.ProjectTasks.Where(t => !stageNames.Contains(t.StageName)).ToList();

        // Assert
        badStages.Should().BeEmpty();
    }

    [Fact]
    public void Generate_EveryTaskParentIsNamedWithinItsProject()
    {
        // Arrange — a child task's parent must be another task in the same project.
        var ppm = Generate();
        var tasksByProject = ppm.ProjectTasks
            .GroupBy(t => t.ProjectKey, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Select(t => t.Name).ToHashSet(StringComparer.OrdinalIgnoreCase), StringComparer.OrdinalIgnoreCase);

        // Act
        var dangling = ppm.ProjectTasks
            .Where(t => t.ParentTaskName is not null && !tasksByProject[t.ProjectKey].Contains(t.ParentTaskName))
            .ToList();

        // Assert
        dangling.Should().BeEmpty();
    }

    [Fact]
    public void Generate_TaskNamesAreUniqueWithinAProject()
    {
        // Arrange — names are how child rows reference parents, so they must be unambiguous per project.
        var ppm = Generate();

        // Act
        var duplicated = ppm.ProjectTasks
            .GroupBy(t => t.ProjectKey, StringComparer.OrdinalIgnoreCase)
            .SelectMany(g => g.GroupBy(t => t.Name, StringComparer.OrdinalIgnoreCase).Where(n => n.Count() > 1))
            .ToList();

        // Assert
        duplicated.Should().BeEmpty();
    }

    [Fact]
    public void Generate_MilestonesHaveADateAndNoRangeOrProgress()
    {
        // Arrange
        var ppm = Generate();

        // Act
        var milestones = ppm.ProjectTasks.Where(t => t.Type == "Milestone").ToList();

        // Assert
        milestones.Should().NotBeEmpty().And.OnlyContain(m => m.PlannedDate != null && m.PlannedStart == null && m.PlannedEnd == null && m.Progress == null);
    }

    [Fact]
    public void Generate_TasksHaveProgressAndARangeButNoSingleDate()
    {
        // Arrange
        var ppm = Generate();

        // Act
        var tasks = ppm.ProjectTasks.Where(t => t.Type == "Task").ToList();

        // Assert
        tasks.Should().NotBeEmpty().And.OnlyContain(t => t.Progress != null && t.PlannedDate == null);
    }

    [Fact]
    public void Generate_ProposedAndApprovedProjectsHaveNoTasks()
    {
        // Arrange — a project needs to be past the proposal stage before it has a work breakdown.
        var ppm = Generate();
        var projectsWithTasks = ppm.ProjectTasks.Select(t => t.ProjectKey).ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Act
        var proposedWithTasks = ppm.Projects
            .Where(p => (p.Status == "Proposed" || p.Status == "Approved") && projectsWithTasks.Contains(p.Key))
            .ToList();

        // Assert
        proposedWithTasks.Should().BeEmpty();
    }

    [Fact]
    public void Generate_EmitsAStageRowForEveryStageOfATaskedProject()
    {
        // Arrange — the stage-status import is separate data, so a project with tasks needs a stage row per
        // lifecycle stage.
        var ppm = Generate();
        var stageNames = ppm.Lifecycle.Stages.Select(p => p.Name).ToList();
        var taskedProjects = ppm.ProjectTasks.Select(t => t.ProjectKey).ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Act / Assert — every project that has tasks has a stage row for each lifecycle stage.
        foreach (var key in taskedProjects)
        {
            var stages = ppm.ProjectStages.Where(p => string.Equals(p.ProjectKey, key, StringComparison.OrdinalIgnoreCase)).Select(p => p.StageName);
            stages.Should().BeEquivalentTo(stageNames);
        }
    }

    [Fact]
    public void Generate_StageStatusMatchesTheRollupOfItsTasks()
    {
        // Arrange — the generator owns the rollup rule (the import applies stage status verbatim), so each
        // emitted stage status must equal the rollup of that stage's own tasks.
        var ppm = Generate();

        static string RollUp(IReadOnlyCollection<string> statuses)
        {
            if (statuses.Count == 0) return "NotStarted";
            bool Closed(string s) => s is "Completed" or "Canceled";
            if (statuses.All(Closed) && statuses.Any(s => s == "Completed")) return "Completed";
            if (statuses.All(s => s == "NotStarted")) return "NotStarted";
            return "InProgress";
        }

        var tasksByStage = ppm.ProjectTasks
            .GroupBy(t => (t.ProjectKey, t.StageName))
            .ToDictionary(g => g.Key, g => g.Select(t => t.Status).ToList());

        // Act
        var mismatches = ppm.ProjectStages
            .Where(ph => tasksByStage.TryGetValue((ph.ProjectKey, ph.StageName), out var statuses)
                ? ph.Status != RollUp(statuses)
                : ph.Status != "NotStarted")
            .ToList();

        // Assert
        mismatches.Should().BeEmpty();
    }

    [Fact]
    public void Generate_EveryStageRowReferencesAnExistingProject()
    {
        // Arrange
        var ppm = Generate();
        var projectKeys = ppm.Projects.Select(p => p.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Act
        var dangling = ppm.ProjectStages.Where(p => !projectKeys.Contains(p.ProjectKey)).ToList();

        // Assert
        dangling.Should().BeEmpty();
    }

    [Fact]
    public void Generate_EveryInitiativeProjectReferenceResolves()
    {
        // Arrange
        var ppm = Generate();
        var projectKeys = ppm.Projects.Select(p => p.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Act
        var badRefs = ppm.StrategicInitiatives
            .SelectMany(i => Split(i.ProjectKeys))
            .Where(k => !projectKeys.Contains(k))
            .ToList();

        // Assert
        badRefs.Should().BeEmpty();
    }

    [Fact]
    public void Generate_EveryFinalizedProgramExistsAndBelongsToItsPortfolio()
    {
        // Arrange
        var ppm = Generate();
        var programsByPortfolio = ppm.Programs
            .Select(p => (p.Name, p.PortfolioName))
            .ToHashSet();

        // Act
        var badFinalizations = ppm.Finalizations
            .Where(f => f.Type == "Program" && !programsByPortfolio.Contains((f.Name, f.PortfolioName!)))
            .ToList();

        // Assert
        badFinalizations.Should().BeEmpty();
    }

    [Fact]
    public void Generate_ProducesAPortfolioPerValueStreamPlusTheFunctionPortfolios()
    {
        // Arrange
        var context = ContextOf(1234);
        var org = new OrgGenerator(new OrgOptions { ValueStreams = 3, Teams = 15 }, context).Generate();

        // Act
        var ppm = new PpmGenerator(org.Structure, new PpmOptions { FunctionPortfolios = 2 }, context).Generate();

        // Assert — one portfolio per value stream, plus the requested function portfolios.
        ppm.Portfolios.Should().HaveCount(org.Structure.ValueStreams.Count + 2);
        ppm.Portfolios.Select(p => p.Name).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void Generate_RoleAssignmentsReferenceGeneratedEmployeeNumbers()
    {
        // Arrange — every person referenced on a portfolio/program/project must be a generated employee.
        var org = new OrgGenerator(new OrgOptions { ValueStreams = 3, Teams = 15 }, ContextOf(1234)).Generate();
        var ppm = new PpmGenerator(org.Structure, new PpmOptions(), ContextOf(5678)).Generate();
        var employeeNumbers = org.Employees.Select(e => e.EmployeeNumber).ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Act
        var referenced = ppm.Portfolios.SelectMany(p => Split(p.Sponsors).Concat(Split(p.Owners)).Concat(Split(p.Managers)))
            .Concat(ppm.Programs.SelectMany(p => Split(p.Sponsors).Concat(Split(p.Owners)).Concat(Split(p.Managers))))
            .Concat(ppm.Projects.SelectMany(p => Split(p.Sponsors).Concat(Split(p.Owners)).Concat(Split(p.Managers)).Concat(Split(p.Members))))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Assert
        referenced.Should().NotBeEmpty().And.OnlyContain(n => employeeNumbers.Contains(n));
    }

    [Fact]
    public void Generate_MostProjectsAreMultiTeam()
    {
        // Arrange — projects are ART-scoped: a subset of the ART's teams collaborate, so single-team is the
        // minority. A team is a handful of people, so a project staffed from one team has far fewer members
        // than a multi-team one. Using a large employee base makes the member counts separable.
        var org = new OrgGenerator(new OrgOptions { ValueStreams = 3, Teams = 24 }, ContextOf(20240721)).Generate();
        var ppm = new PpmGenerator(org.Structure, new PpmOptions(), ContextOf(99)).Generate();

        // The smallest possible team has 5 members (3 ICs + EM + PO), so >9 members means two or more teams.
        var multiTeam = ppm.Projects.Count(p => Split(p.Members).Count() > 9);

        // Act
        var multiTeamShare = (double)multiTeam / ppm.Projects.Count;

        // Assert — the majority of projects span more than one team.
        multiTeamShare.Should().BeGreaterThan(0.5);
    }

    [Fact]
    public void Generate_ProjectMembersAreDistinctEmployeeNumbers()
    {
        // Arrange — a cross-team project's members are the union across its teams, with no duplicates even
        // when someone would otherwise appear via two teams.
        var ppm = Generate();

        // Act / Assert
        foreach (var project in ppm.Projects)
        {
            var members = Split(project.Members).ToList();
            members.Should().OnlyHaveUniqueItems();
        }
    }

    [Fact]
    public void Generate_ScalesProjectCountWithArtConcurrency()
    {
        // Arrange — the knob is concurrency, and the total is derived from it, so doubling the concurrent
        // load should roughly double the number of projects generated.
        var org = new OrgGenerator(new OrgOptions { ValueStreams = 2, Teams = 12 }, ContextOf(4242)).Generate();

        // Act
        var low = new PpmGenerator(org.Structure, new PpmOptions { ConcurrentProjectsPerArt = 5 }, ContextOf(7)).Generate();
        var high = new PpmGenerator(org.Structure, new PpmOptions { ConcurrentProjectsPerArt = 10 }, ContextOf(7)).Generate();

        // Assert — more concurrency yields materially more projects (not a strict 2x, but clearly higher).
        high.Projects.Count.Should().BeGreaterThan(low.Projects.Count);
    }

    [Fact]
    public void Generate_SomeProjectsSpanMultipleArts()
    {
        // Arrange — a minority of projects reach across ARTs within a value stream. Map each member's
        // employee number to the ART its team belongs to, then look for a project whose members come from
        // more than one ART. A large org and project count make the ~10% cross-ART slice reliably present.
        var org = new OrgGenerator(new OrgOptions { ValueStreams = 2, Teams = 24 }, ContextOf(20240721)).Generate();
        var ppm = new PpmGenerator(org.Structure, new PpmOptions(), ContextOf(314)).Generate();

        // employee number → ART team code (the ART the member's team sits under)
        var artByEmployee = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var vs in org.Structure.ValueStreams)
            foreach (var art in vs.Arts)
                foreach (var team in art.Teams)
                    foreach (var emp in team.MemberEmployeeNumbers)
                        artByEmployee[emp] = art.TeamCode!;

        // Act — projects whose members map to more than one ART.
        var crossArt = ppm.Projects.Count(p =>
            Split(p.Members)
                .Where(artByEmployee.ContainsKey)
                .Select(m => artByEmployee[m])
                .Distinct()
                .Count() > 1);

        // Assert — cross-ART projects exist, but stay a minority.
        crossArt.Should().BeGreaterThan(0);
        ((double)crossArt / ppm.Projects.Count).Should().BeLessThan(0.3);
    }

    [Fact]
    public void Generate_ProducesAHistoryAndARunway()
    {
        // Arrange — with a rich per-ART project count the window should hold finished work, in-flight work,
        // and not-yet-started work at once.
        var ppm = Generate();

        // Act
        var statuses = ppm.Projects.Select(p => p.Status).ToHashSet();

        // Assert
        statuses.Should().Contain("Completed");
        statuses.Should().Contain("Active");
        (statuses.Contains("Proposed") || statuses.Contains("Approved")).Should().BeTrue();
    }

    [Fact]
    public void Generate_IsReproducibleForAFixedSeed()
    {
        // Arrange / Act — the same seed reproduces the same generated project keys.
        var first = Generate();
        var second = Generate();

        // Assert
        second.Projects.Select(p => p.Key).Should().Equal(first.Projects.Select(p => p.Key));
        second.Portfolios.Select(p => p.Name).Should().Equal(first.Portfolios.Select(p => p.Name));
    }

    [Fact]
    public void Generate_NeverStartsAProjectOnAComponentAlreadyRetired()
    {
        // Arrange — a larger org, so the catalog holds retired components for projects to be tempted by
        var context = ContextOf(2468);
        var org = new OrgGenerator(new OrgOptions { ValueStreams = 4, Teams = 40 }, context).Generate();
        var retiredOn = ProductCatalog.From(org.Structure, context).Lines
            .SelectMany(l => l.Products).SelectMany(p => p.Components)
            .Where(c => c.RetiredOn is not null)
            .ToDictionary(c => c.Name, c => c.RetiredOn!.Value, StringComparer.OrdinalIgnoreCase);

        var ppm = new PpmGenerator(org.Structure, new PpmOptions(), context).Generate();

        // Act
        var afterRetirement = ppm.Projects
            .Where(p => retiredOn.Any(r => p.Name.EndsWith($" {r.Key}", StringComparison.Ordinal) && p.Start >= r.Value))
            .Select(p => $"{p.Key}: {p.Name}")
            .ToList();

        // Assert
        retiredOn.Should().NotBeEmpty();
        afterRetirement.Should().BeEmpty();
    }
}
