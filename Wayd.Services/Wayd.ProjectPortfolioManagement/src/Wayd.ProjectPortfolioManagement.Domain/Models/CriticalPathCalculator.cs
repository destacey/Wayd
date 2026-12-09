using Wayd.ProjectPortfolioManagement.Domain.Enums;
using NodaTime;

namespace Wayd.ProjectPortfolioManagement.Domain.Models;

/// <summary>
/// What <see cref="CriticalPathCalculator"/> reads of one plan task.
/// </summary>
/// <param name="Id">The task.</param>
/// <param name="ParentId">Its parent task, or null for a top-level task.</param>
/// <param name="Type">Whether it is a task or a milestone.</param>
/// <param name="Status">Its status; a canceled task is left out.</param>
/// <param name="PlannedStart">A task's planned first day.</param>
/// <param name="PlannedEnd">A task's planned last day; a task is scheduled only with both ends.</param>
/// <param name="PlannedDate">A milestone's planned date.</param>
/// <param name="SuccessorIds">The tasks that depend on it through an active dependency.</param>
public sealed record CriticalPathTask(
    Guid Id,
    Guid? ParentId,
    ProjectTaskType Type,
    Enums.TaskStatus Status,
    LocalDate? PlannedStart,
    LocalDate? PlannedEnd,
    LocalDate? PlannedDate,
    IReadOnlyCollection<Guid> SuccessorIds);

/// <summary>
/// The outcome of <see cref="CriticalPathCalculator.Calculate"/>.
/// </summary>
/// <param name="TaskIds">The critical tasks, earliest first.</param>
/// <param name="CyclicTaskIds">
/// Dated tasks left out because they sit in, or after, a dependency loop, which has no schedule; in plan order.
/// </param>
public sealed record CriticalPath(IReadOnlyList<Guid> TaskIds, IReadOnlyList<Guid> CyclicTaskIds);

/// <summary>
/// Finds a project plan's critical path with the Critical Path Method: the tasks with no slack, which cannot
/// slip a day without moving the plan's finish.
/// </summary>
/// <remarks>
/// Only dated leaf tasks are scheduled: a task with a start and an end, or a milestone. A summary task's dates
/// come from its children, so a dependency on a summary task applies to every leaf beneath it. An undated or
/// open-ended leaf has no duration of its own but still passes its predecessors' finish on to its successors, so it
/// does not break a chain; it is never reported as critical. Canceled tasks, with everything beneath them, are left
/// out with their dependencies, as is a dependency between a task and its own summary task.
/// <para>
/// The forward pass starts each task at its planned start or, when later, the day its predecessors allow; the plan
/// finishes when its last task does. The backward pass works back from that finish. Days are calendar days.
/// A milestone sits at the end of its day: a task may end on the day of the milestone that follows it, and start
/// on the day of the milestone it follows.
/// </para>
/// <para>
/// Each dependency runs through a node of its own, so a dependency between two summary tasks costs the sum of their
/// leaves rather than the product.
/// </para>
/// </remarks>
public static class CriticalPathCalculator
{
    private static readonly LocalDate Epoch = new(1970, 1, 1);

    /// <summary>Calculates the critical path over every task of a project's plan.</summary>
    public static CriticalPath Calculate(IEnumerable<CriticalPathTask> planTasks)
    {
        var tasks = planTasks.ToList();
        var byId = tasks.ToDictionary(t => t.Id);
        var children = tasks
            .Where(t => t.ParentId is not null)
            .ToLookup(t => t.ParentId!.Value);

        var leaves = new Dictionary<Guid, Node>();
        for (var i = 0; i < tasks.Count; i++)
        {
            var task = tasks[i];
            if (IsCanceled(task, byId) || children[task.Id].Any(c => c.Status != Enums.TaskStatus.Canceled))
                continue;

            leaves.Add(task.Id, ToNode(task, i));
        }

        if (!leaves.Values.Any(n => n.Kind != NodeKind.PassThrough))
            return new CriticalPath([], []);

        List<Node> nodes = [.. leaves.Values];
        var leavesBeneath = new Dictionary<Guid, List<Node>>();
        foreach (var task in tasks)
        {
            if (task.SuccessorIds.Count == 0)
                continue;

            var from = LeavesBeneath(task.Id, children, leaves, leavesBeneath);
            if (from.Count == 0)
                continue;

            foreach (var successorId in task.SuccessorIds)
            {
                var to = LeavesBeneath(successorId, children, leaves, leavesBeneath);
                if (to.Count == 0 || to.Intersect(from).Any())
                    continue;

                var link = new Node(Guid.Empty, tasks.Count + nodes.Count, NodeKind.PassThrough, 0, 0);
                nodes.Add(link);
                foreach (var predecessor in from)
                    Connect(predecessor, link);
                foreach (var successor in to)
                    Connect(link, successor);
            }
        }

        var ordered = ForwardPass(nodes);
        var cyclic = leaves.Values
            .Where(n => !n.IsScheduled && n.Kind != NodeKind.PassThrough)
            .OrderBy(n => n.Index)
            .Select(n => n.Id)
            .ToList();

        var scheduled = ordered.Where(n => n.Kind != NodeKind.PassThrough).ToList();
        if (scheduled.Count == 0)
            return new CriticalPath([], cyclic);

        BackwardPass(ordered, scheduled.Max(n => n.EarlyFinish));

        var critical = scheduled
            .Where(n => n.LateStart == n.EarlyStart)
            .Select(n => n.Id)
            .ToList();

        return new CriticalPath(critical, cyclic);
    }

    private static void Connect(Node predecessor, Node successor)
    {
        predecessor.Successors.Add(successor);
        successor.Predecessors.Add(predecessor);
    }

    /// <summary>Whether the task, or any task above it, is canceled.</summary>
    private static bool IsCanceled(CriticalPathTask task, Dictionary<Guid, CriticalPathTask> byId)
    {
        // Bounded by the plan's size, so a parent cycle in bad data cannot loop forever.
        for (var (current, depth) = (task, 0); depth <= byId.Count; depth++)
        {
            if (current.Status == Enums.TaskStatus.Canceled)
                return true;
            if (current.ParentId is not { } parentId || !byId.TryGetValue(parentId, out var parent))
                return false;
            current = parent;
        }

        return false;
    }

    /// <summary>
    /// The leaf as a schedule node, in whole days from <see cref="Epoch"/> with an exclusive finish; a pass-through
    /// node when it has no duration.
    /// </summary>
    private static Node ToNode(CriticalPathTask task, int index)
    {
        if (task.Type == ProjectTaskType.Milestone)
        {
            return task.PlannedDate is { } date
                ? new Node(task.Id, index, NodeKind.Milestone, DayNumber(date) + 1, 0)
                : new Node(task.Id, index, NodeKind.PassThrough, 0, 0);
        }

        if (task.PlannedStart is not { } first || task.PlannedEnd is not { } last || last < first)
            return new Node(task.Id, index, NodeKind.PassThrough, 0, 0);

        var start = DayNumber(first);
        return new Node(task.Id, index, NodeKind.Work, start, DayNumber(last) + 1 - start);
    }

    private static int DayNumber(LocalDate date) => Period.DaysBetween(Epoch, date);

    /// <summary>
    /// The leaves a dependency on <paramref name="taskId"/> reaches: the task itself when it is a leaf, otherwise
    /// every leaf beneath it. Cached, as one task can take part in many dependencies.
    /// </summary>
    private static List<Node> LeavesBeneath(
        Guid taskId, ILookup<Guid, CriticalPathTask> children, Dictionary<Guid, Node> leaves, Dictionary<Guid, List<Node>> cache)
    {
        if (cache.TryGetValue(taskId, out var cached))
            return cached;

        List<Node> found = [];
        var visited = new HashSet<Guid>();
        var pending = new Stack<Guid>();
        pending.Push(taskId);

        while (pending.TryPop(out var id))
        {
            if (!visited.Add(id))
                continue;

            if (leaves.TryGetValue(id, out var node))
            {
                found.Add(node);
                continue;
            }

            foreach (var child in children[id])
                pending.Push(child.Id);
        }

        cache[taskId] = found;
        return found;
    }

    /// <summary>
    /// Sets each node's early times and returns the nodes in schedule order: every node after its predecessors,
    /// tasks otherwise by the day they start, then by plan order. A node is ready once its last predecessor is
    /// placed, so its early start is known before it is queued; pass-through nodes go first, as they hold no day.
    /// Nodes in or after a loop are never ready and are missing from the result.
    /// </summary>
    private static List<Node> ForwardPass(List<Node> nodes)
    {
        var remaining = nodes.ToDictionary(n => n, n => n.Predecessors.Count);
        var ready = new PriorityQueue<Node, (int Day, int Index)>();
        foreach (var node in nodes.Where(n => remaining[n] == 0))
            Enqueue(node);

        List<Node> ordered = [];
        while (ready.TryDequeue(out var node, out _))
        {
            node.IsScheduled = true;
            ordered.Add(node);
            foreach (var successor in node.Successors)
            {
                if (--remaining[successor] == 0)
                    Enqueue(successor);
            }
        }

        return ordered;

        void Enqueue(Node node)
        {
            if (node.Kind == NodeKind.PassThrough)
            {
                foreach (var predecessor in node.Predecessors)
                {
                    node.ReleaseForWork = Math.Max(node.ReleaseForWork, predecessor.ReleaseForWork);
                    node.ReleaseForMilestone = Math.Max(node.ReleaseForMilestone, predecessor.ReleaseForMilestone);
                }

                ready.Enqueue(node, (int.MinValue, node.Index));
                return;
            }

            node.EarlyStart = node.PlannedStart;
            foreach (var predecessor in node.Predecessors)
                node.EarlyStart = Math.Max(node.EarlyStart, node.Kind == NodeKind.Milestone ? predecessor.ReleaseForMilestone : predecessor.ReleaseForWork);

            // Work may start on the day of a milestone, which sits at the end of that day.
            node.ReleaseForWork = node.Kind == NodeKind.Milestone ? node.EarlyFinish - 1 : node.EarlyFinish;
            node.ReleaseForMilestone = node.EarlyFinish;
            ready.Enqueue(node, (node.Day, node.Index));
        }
    }

    /// <summary>Sets each scheduled node's late times, working back from <paramref name="finish"/>.</summary>
    private static void BackwardPass(List<Node> ordered, int finish)
    {
        for (var i = ordered.Count - 1; i >= 0; i--)
        {
            var node = ordered[i];
            var successors = node.Successors.Where(s => s.IsScheduled);

            if (node.Kind == NodeKind.PassThrough)
            {
                foreach (var successor in successors)
                {
                    node.DeadlineForWork = Math.Min(node.DeadlineForWork, successor.DeadlineForWork);
                    node.DeadlineForMilestone = Math.Min(node.DeadlineForMilestone, successor.DeadlineForMilestone);
                }

                continue;
            }

            node.LateFinish = finish;
            foreach (var successor in successors)
                node.LateFinish = Math.Min(node.LateFinish, node.Kind == NodeKind.Milestone ? successor.DeadlineForMilestone : successor.DeadlineForWork);

            node.DeadlineForWork = node.LateStart;
            node.DeadlineForMilestone = node.Kind == NodeKind.Milestone ? node.LateStart : node.LateStart + 1;
        }
    }

    /// <summary>What a schedule node stands for.</summary>
    private enum NodeKind
    {
        /// <summary>A task with a planned start and end.</summary>
        Work,

        /// <summary>A dated milestone, which sits at the end of its day.</summary>
        Milestone,

        /// <summary>
        /// An undated or open-ended task, or a dependency: no duration, it only passes times through.
        /// </summary>
        PassThrough,
    }

    /// <summary>
    /// One node of the schedule, its times in whole days with an exclusive finish. A class, not a record: nodes key
    /// hash sets while their times change, so they must compare by reference.
    /// </summary>
    private sealed class Node(Guid id, int index, NodeKind kind, int plannedStart, int duration)
    {
        /// <summary>The task, or <see cref="Guid.Empty"/> for a dependency's node.</summary>
        public Guid Id { get; } = id;

        /// <summary>Its position in the plan, which breaks ties between tasks on the same day.</summary>
        public int Index { get; } = index;

        /// <summary>What it stands for.</summary>
        public NodeKind Kind { get; } = kind;

        /// <summary>The earliest it may start, from its own planned dates.</summary>
        public int PlannedStart { get; } = plannedStart;

        /// <summary>Its length in days; zero for a milestone or a pass-through node.</summary>
        public int Duration { get; } = duration;

        /// <summary>The nodes it depends on.</summary>
        public HashSet<Node> Predecessors { get; } = [];

        /// <summary>The nodes that depend on it.</summary>
        public HashSet<Node> Successors { get; } = [];

        /// <summary>Whether the forward pass reached it; false for a node in or after a loop.</summary>
        public bool IsScheduled { get; set; }

        /// <summary>The earliest it can start, given its plan and its predecessors.</summary>
        public int EarlyStart { get; set; }

        /// <summary>The earliest it can finish, exclusive.</summary>
        public int EarlyFinish => EarlyStart + Duration;

        /// <summary>The earliest a work task that follows it may start.</summary>
        public int ReleaseForWork { get; set; } = int.MinValue;

        /// <summary>The earliest a milestone that follows it may fall, exclusive of its day.</summary>
        public int ReleaseForMilestone { get; set; } = int.MinValue;

        /// <summary>The latest it can finish, exclusive, without moving the plan's finish.</summary>
        public int LateFinish { get; set; }

        /// <summary>The latest it can start without moving the plan's finish.</summary>
        public int LateStart => LateFinish - Duration;

        /// <summary>The latest exclusive finish a work task before it may have.</summary>
        public int DeadlineForWork { get; set; } = int.MaxValue;

        /// <summary>The latest exclusive finish a milestone before it may have.</summary>
        public int DeadlineForMilestone { get; set; } = int.MaxValue;

        /// <summary>The calendar day it starts on, or a milestone's own day.</summary>
        public int Day => Kind == NodeKind.Milestone ? EarlyStart - 1 : EarlyStart;
    }
}
