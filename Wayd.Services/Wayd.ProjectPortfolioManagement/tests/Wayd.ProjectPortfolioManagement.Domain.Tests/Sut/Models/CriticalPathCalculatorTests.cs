using AwesomeAssertions;
using Wayd.ProjectPortfolioManagement.Domain.Enums;
using Wayd.ProjectPortfolioManagement.Domain.Models;
using NodaTime;
using TaskStatus = Wayd.ProjectPortfolioManagement.Domain.Enums.TaskStatus;

namespace Wayd.ProjectPortfolioManagement.Domain.Tests.Sut.Models;

public sealed class CriticalPathCalculatorTests
{
    private static LocalDate Day(int day) => new(2026, 3, day);

    private static CriticalPathTask Task(Guid id, int? start, int? end, params Guid[] successors)
        => new(id, null, ProjectTaskType.Task, TaskStatus.NotStarted,
            start is null ? null : Day(start.Value), end is null ? null : Day(end.Value), null, successors);

    private static CriticalPathTask Milestone(Guid id, int day, params Guid[] successors)
        => new(id, null, ProjectTaskType.Milestone, TaskStatus.NotStarted, null, null, Day(day), successors);

    [Fact]
    public void Calculate_ShouldReturnEveryTaskInOrder_ForASimpleChain()
    {
        // Arrange
        Guid a = Guid.NewGuid(), b = Guid.NewGuid(), c = Guid.NewGuid();
        var tasks = new[]
        {
            Task(c, 11, 15),
            Task(b, 6, 10, c),
            Task(a, 1, 5, b),
        };

        // Act
        var result = CriticalPathCalculator.Calculate(tasks);

        // Assert
        result.TaskIds.Should().Equal(a, b, c);
        result.CyclicTaskIds.Should().BeEmpty();
    }

    [Fact]
    public void Calculate_ShouldLeaveOutTheShorterBranch_WhenBranchesRunInParallel()
    {
        // Arrange
        Guid a = Guid.NewGuid(), longBranch = Guid.NewGuid(), shortBranch = Guid.NewGuid(), d = Guid.NewGuid();
        var tasks = new[]
        {
            Task(a, 1, 5, longBranch, shortBranch),
            Task(longBranch, 6, 15, d),
            Task(shortBranch, 6, 8, d),
            Task(d, 16, 20),
        };

        // Act
        var result = CriticalPathCalculator.Calculate(tasks);

        // Assert
        result.TaskIds.Should().Equal(a, longBranch, d);
    }

    [Fact]
    public void Calculate_ShouldReturnBothBranches_WhenParallelBranchesAreEquallyLong()
    {
        // Arrange
        Guid a = Guid.NewGuid(), first = Guid.NewGuid(), second = Guid.NewGuid(), d = Guid.NewGuid();
        var tasks = new[]
        {
            Task(a, 1, 5, first, second),
            Task(first, 6, 10, d),
            Task(second, 6, 10, d),
            Task(d, 11, 12),
        };

        // Act
        var result = CriticalPathCalculator.Calculate(tasks);

        // Assert
        result.TaskIds.Should().Equal(a, first, second, d);
    }

    [Fact]
    public void Calculate_ShouldReturnOnlyTheLastToFinish_WhenTasksAreIndependent()
    {
        // Arrange
        Guid early = Guid.NewGuid(), late = Guid.NewGuid();
        var tasks = new[] { Task(early, 1, 5), Task(late, 3, 9) };

        // Act
        var result = CriticalPathCalculator.Calculate(tasks);

        // Assert
        result.TaskIds.Should().Equal(late);
    }

    [Fact]
    public void Calculate_ShouldLeaveOutUndatedAndOpenEndedTasks()
    {
        // Arrange
        Guid a = Guid.NewGuid(), undated = Guid.NewGuid(), openEnded = Guid.NewGuid(), b = Guid.NewGuid();
        var tasks = new[]
        {
            Task(a, 1, 5, undated, openEnded, b),
            Task(undated, null, null, b),
            Task(openEnded, 2, null, b),
            Task(b, 6, 10),
        };

        // Act
        var result = CriticalPathCalculator.Calculate(tasks);

        // Assert
        result.TaskIds.Should().Equal(a, b);
    }

    [Fact]
    public void Calculate_ShouldReturnEmpty_WhenNoTaskIsDated()
    {
        // Arrange
        Guid a = Guid.NewGuid(), b = Guid.NewGuid();
        var tasks = new[] { Task(a, null, null, b), Task(b, null, null) };

        // Act
        var result = CriticalPathCalculator.Calculate(tasks);

        // Assert
        result.TaskIds.Should().BeEmpty();
    }

    [Fact]
    public void Calculate_ShouldLeaveOutCanceledTasksAndTheirChildren()
    {
        // Arrange
        Guid kept = Guid.NewGuid(), canceledParent = Guid.NewGuid(), child = Guid.NewGuid();
        var tasks = new[]
        {
            Task(kept, 1, 5),
            Task(canceledParent, 1, 20) with { Status = TaskStatus.Canceled },
            Task(child, 1, 20) with { ParentId = canceledParent },
        };

        // Act
        var result = CriticalPathCalculator.Calculate(tasks);

        // Assert
        result.TaskIds.Should().Equal(kept);
    }

    [Fact]
    public void Calculate_ShouldApplyASummaryTasksDependenciesToItsLeaves()
    {
        // Arrange
        Guid summary = Guid.NewGuid(), first = Guid.NewGuid(), second = Guid.NewGuid(), after = Guid.NewGuid();
        var tasks = new[]
        {
            Task(summary, 1, 10, after),
            Task(first, 1, 4) with { ParentId = summary },
            Task(second, 5, 10) with { ParentId = summary },
            Task(after, 11, 15),
            Task(Guid.NewGuid(), 1, 3),
        };

        // Act
        var result = CriticalPathCalculator.Calculate(tasks);

        // Assert
        result.TaskIds.Should().Equal(second, after);
    }

    [Fact]
    public void Calculate_ShouldLetAMilestoneShareADayWithTheWorkAroundIt()
    {
        // Arrange
        Guid build = Guid.NewGuid(), release = Guid.NewGuid(), hypercare = Guid.NewGuid();
        var tasks = new[]
        {
            Task(build, 1, 10, release),
            Milestone(release, 10, hypercare),
            Task(hypercare, 10, 14),
        };

        // Act
        var result = CriticalPathCalculator.Calculate(tasks);

        // Assert
        result.TaskIds.Should().Equal(build, release, hypercare);
    }

    [Fact]
    public void Calculate_ShouldPushASuccessorPlannedBeforeItsPredecessorFinishes()
    {
        // Arrange
        Guid a = Guid.NewGuid(), b = Guid.NewGuid(), independent = Guid.NewGuid();
        var tasks = new[]
        {
            Task(a, 1, 10, b),
            Task(b, 5, 9),
            Task(independent, 1, 12),
        };

        // Act
        var result = CriticalPathCalculator.Calculate(tasks);

        // Assert
        result.TaskIds.Should().Equal(a, b);
    }

    [Fact]
    public void Calculate_ShouldLeaveOutTasksInACycle()
    {
        // Arrange
        Guid a = Guid.NewGuid(), b = Guid.NewGuid(), independent = Guid.NewGuid();
        var tasks = new[]
        {
            Task(a, 1, 5, b),
            Task(b, 6, 30, a),
            Task(independent, 1, 3),
        };

        // Act
        var result = CriticalPathCalculator.Calculate(tasks);

        // Assert
        result.TaskIds.Should().Equal(independent);
        result.CyclicTaskIds.Should().BeEquivalentTo([a, b]);
    }

    [Fact]
    public void Calculate_ShouldCarryAChainThroughAnUndatedTask()
    {
        // Arrange
        Guid a = Guid.NewGuid(), undated = Guid.NewGuid(), b = Guid.NewGuid(), independent = Guid.NewGuid();
        var tasks = new[]
        {
            Task(a, 1, 10, undated),
            Task(undated, null, null, b),
            Task(b, 5, 6),
            Task(independent, 1, 11),
        };

        // Act
        var result = CriticalPathCalculator.Calculate(tasks);

        // Assert
        result.TaskIds.Should().Equal(a, b);
    }

    [Fact]
    public void Calculate_ShouldKeepTheMilestoneDayRule_ThroughAnUndatedTask()
    {
        // Arrange
        Guid release = Guid.NewGuid(), undated = Guid.NewGuid(), hypercare = Guid.NewGuid(), independent = Guid.NewGuid();
        var tasks = new[]
        {
            Milestone(release, 10, undated),
            Task(undated, null, null, hypercare),
            Task(hypercare, 10, 14),
            Task(independent, 1, 14),
        };

        // Act
        var result = CriticalPathCalculator.Calculate(tasks);

        // Assert: hypercare starts on the release day, so neither is pushed and both finish with the plan.
        result.TaskIds.Should().Equal(independent, release, hypercare);
    }

    [Fact]
    public void Calculate_ShouldPushAMilestonePastItsDate_WhenItsPredecessorEndsLater()
    {
        // Arrange
        Guid build = Guid.NewGuid(), release = Guid.NewGuid();
        var tasks = new[] { Task(build, 1, 12, release), Milestone(release, 10) };

        // Act
        var result = CriticalPathCalculator.Calculate(tasks);

        // Assert
        result.TaskIds.Should().Equal(build, release);
    }

    [Fact]
    public void Calculate_ShouldScheduleASummaryTaskFromItsOwnDates_WhenEveryChildIsCanceled()
    {
        // Arrange
        Guid summary = Guid.NewGuid(), child = Guid.NewGuid(), early = Guid.NewGuid();
        var tasks = new[]
        {
            Task(summary, 1, 20),
            Task(child, 1, 30) with { ParentId = summary, Status = TaskStatus.Canceled },
            Task(early, 1, 5),
        };

        // Act
        var result = CriticalPathCalculator.Calculate(tasks);

        // Assert
        result.TaskIds.Should().Equal(summary);
    }

    [Fact]
    public void Calculate_ShouldTerminate_WhenParentsFormACycle()
    {
        // Arrange
        Guid first = Guid.NewGuid(), second = Guid.NewGuid(), dated = Guid.NewGuid();
        var tasks = new[]
        {
            Task(first, 1, 5, dated) with { ParentId = second },
            Task(second, 1, 5) with { ParentId = first },
            Task(dated, 6, 9),
        };

        // Act
        var result = CriticalPathCalculator.Calculate(tasks);

        // Assert
        result.TaskIds.Should().Equal(dated);
    }

    [Fact]
    public void Calculate_ShouldReportTasksAfterALoop_AndKeepTheirOtherPredecessorsOffThePath()
    {
        // Arrange
        Guid a = Guid.NewGuid(), b = Guid.NewGuid(), after = Guid.NewGuid(), feeder = Guid.NewGuid(), longest = Guid.NewGuid();
        var tasks = new[]
        {
            Task(a, 1, 5, b),
            Task(b, 6, 10, a, after),
            Task(feeder, 1, 3, after),
            Task(after, 11, 30),
            Task(longest, 1, 8),
        };

        // Act
        var result = CriticalPathCalculator.Calculate(tasks);

        // Assert
        result.CyclicTaskIds.Should().Equal(a, b, after);
        result.TaskIds.Should().Equal(longest);
    }

    [Fact]
    public void Calculate_ShouldLinkEveryLeaf_WhenTwoSummaryTasksDependOnEachOther()
    {
        // Arrange
        Guid design = Guid.NewGuid(), build = Guid.NewGuid();
        var designLeaves = Enumerable.Range(0, 300).Select(i => Task(Guid.NewGuid(), 1, 1 + i % 10) with { ParentId = design }).ToList();
        var buildLeaves = Enumerable.Range(0, 300).Select(i => Task(Guid.NewGuid(), 11, 11 + i % 10) with { ParentId = build }).ToList();
        var tasks = new[] { Task(design, 1, 10, build), Task(build, 11, 20) }.Concat(designLeaves).Concat(buildLeaves);

        // Act
        var result = CriticalPathCalculator.Calculate(tasks);

        // Assert: the longest design leaves feed the longest build leaves, which finish last.
        result.TaskIds.Should().HaveCount(60);
        result.TaskIds.Should().NotBeEmpty().And.OnlyContain(id =>
            designLeaves.Any(t => t.Id == id && t.PlannedEnd == new LocalDate(2026, 3, 10))
            || buildLeaves.Any(t => t.Id == id && t.PlannedEnd == new LocalDate(2026, 3, 20)));
    }
}

