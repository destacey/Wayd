namespace Wayd.ProjectPortfolioManagement.Domain.Models;

/// <summary>
/// The structural rules a plan's dependencies must keep, checked against a proposed shape of the plan before a
/// dependency is added or a task is moved.
/// </summary>
/// <remarks>
/// A dependency on a summary task applies to every leaf beneath it, as the critical path reads it, so loops are
/// found between leaves: a task moved under a summary task takes on that summary's dependencies, and can close a
/// loop no single dependency shows. Each dependency runs through a node of its own, so one between two summary tasks
/// costs the sum of their leaves rather than the product.
/// <para>
/// A change is refused only for a loop it creates or widens; a plan that already holds a loop can still be edited,
/// so bad data never blocks unrelated work, but two existing loops cannot be joined into one.
/// </para>
/// </remarks>
internal static class TaskDependencyRules
{
    /// <summary>One task's place in the plan.</summary>
    /// <param name="Id">The task.</param>
    /// <param name="ParentId">Its parent task, or null for a top-level task.</param>
    internal sealed record PlanTask(Guid Id, Guid? ParentId);

    /// <summary>An active dependency: <paramref name="PredecessorId"/> finishes before <paramref name="SuccessorId"/> starts.</summary>
    internal sealed record Link(Guid PredecessorId, Guid SuccessorId);

    /// <summary>
    /// Whether <paramref name="after"/> holds a loop that <paramref name="before"/> did not: a loop with a leaf that
    /// was on none before, or one joining leaves that were on different loops. A summary task that becomes a leaf
    /// counts as on the loops its former leaves were on, since it now carries their dependencies.
    /// </summary>
    internal static bool CreatesLoop(
        IReadOnlyCollection<PlanTask> before, IReadOnlyCollection<Link> beforeLinks,
        IReadOnlyCollection<PlanTask> after, IReadOnlyCollection<Link> afterLinks)
    {
        var loopsAfter = LoopOf(after, afterLinks);
        if (loopsAfter.Count == 0)
            return false;

        var loopsBefore = LoopOf(before, beforeLinks);
        var childrenBefore = ChildrenOf(before);
        IEnumerable<int> EarlierLoops(Guid leaf) => loopsBefore.TryGetValue(leaf, out var earlier)
            ? [earlier]
            : LeavesBeneath(leaf, childrenBefore).Select(l => loopsBefore.TryGetValue(l, out var loop) ? loop : -1);

        return loopsAfter
            .GroupBy(l => l.Value, l => l.Key)
            .Any(loop =>
            {
                var earlier = loop.SelectMany(EarlierLoops).Distinct().Take(2).ToList();
                return earlier.Count != 1 || earlier[0] == -1;
            });
    }

    /// <summary>Each task's children in the plan shaped as <paramref name="tasks"/>.</summary>
    private static ILookup<Guid, Guid> ChildrenOf(IReadOnlyCollection<PlanTask> tasks) => tasks
        .Where(t => t.ParentId is not null)
        .ToLookup(t => t.ParentId!.Value, t => t.Id);

    /// <summary>The leaves at or beneath <paramref name="id"/>; a parent cycle in bad data is walked once.</summary>
    private static List<Guid> LeavesBeneath(Guid id, ILookup<Guid, Guid> children)
    {
        var leaves = new List<Guid>();
        var visited = new HashSet<Guid>();
        var pending = new Stack<Guid>([id]);
        while (pending.TryPop(out var current))
        {
            if (!visited.Add(current))
                continue;
            if (children[current].Any())
            {
                foreach (var child in children[current])
                    pending.Push(child);
            }
            else
            {
                leaves.Add(current);
            }
        }

        return leaves;
    }

    /// <summary>
    /// A test of whether a link joins a task to one of its own ancestors, in either direction, in the plan shaped
    /// as <paramref name="tasks"/>. Such a link has no meaning: a summary task spans its subtasks.
    /// </summary>
    internal static Func<Link, bool> WithinOneBranch(IReadOnlyCollection<PlanTask> tasks)
    {
        var parents = tasks.ToDictionary(t => t.Id, t => t.ParentId);
        return l => IsAncestor(l.PredecessorId, l.SuccessorId, parents) || IsAncestor(l.SuccessorId, l.PredecessorId, parents);
    }

    /// <summary>Whether <paramref name="ancestorId"/> is above <paramref name="taskId"/>.</summary>
    private static bool IsAncestor(Guid ancestorId, Guid taskId, Dictionary<Guid, Guid?> parents)
    {
        // Bounded by the plan's size, so a parent cycle in bad data cannot loop forever.
        var current = taskId;
        for (var depth = 0; depth < parents.Count && parents.TryGetValue(current, out var parentId) && parentId is { } parent; depth++)
        {
            if (parent == ancestorId)
                return true;
            current = parent;
        }

        return false;
    }

    /// <summary>
    /// The leaves that sit on a loop, each mapped to its loop, where a dependency joins every leaf beneath its
    /// predecessor to every leaf beneath its successor. A dependency between a task and its own summary task joins
    /// nothing.
    /// </summary>
    private static Dictionary<Guid, int> LoopOf(IReadOnlyCollection<PlanTask> tasks, IReadOnlyCollection<Link> links)
    {
        if (links.Count == 0)
            return [];

        var children = ChildrenOf(tasks);
        var leavesOf = new Dictionary<Guid, List<Guid>>();
        List<Guid> Leaves(Guid id)
        {
            if (!leavesOf.TryGetValue(id, out var leaves))
                leavesOf[id] = leaves = LeavesBeneath(id, children);
            return leaves;
        }

        var successors = new Dictionary<Guid, HashSet<Guid>>();
        void Connect(Guid from, Guid to)
        {
            if (!successors.TryGetValue(from, out var next))
                successors[from] = next = [];
            next.Add(to);
        }

        var dependencyNodes = new HashSet<Guid>();
        foreach (var link in links)
        {
            var from = Leaves(link.PredecessorId);
            var to = Leaves(link.SuccessorId);
            if (from.Intersect(to).Any())
                continue;

            var node = Guid.NewGuid();
            dependencyNodes.Add(node);
            foreach (var leaf in from)
                Connect(leaf, node);
            foreach (var leaf in to)
                Connect(node, leaf);
        }

        return StronglyConnected(successors)
            .Where(c => !dependencyNodes.Contains(c.Key))
            .ToDictionary();
    }

    /// <summary>
    /// The nodes in a strongly connected component of more than one node — those on a loop — each mapped to its
    /// component, found with Tarjan's algorithm, iteratively so a long chain cannot overflow the stack.
    /// </summary>
    private static Dictionary<Guid, int> StronglyConnected(Dictionary<Guid, HashSet<Guid>> successors)
    {
        var index = new Dictionary<Guid, int>();
        var lowLink = new Dictionary<Guid, int>();
        var onStack = new HashSet<Guid>();
        var stack = new Stack<Guid>();
        var looped = new Dictionary<Guid, int>();
        var components = 0;
        var next = 0;

        IEnumerable<Guid> Next(Guid node) => successors.TryGetValue(node, out var s) ? s : [];

        foreach (var root in successors.Keys)
        {
            if (index.ContainsKey(root))
                continue;

            var work = new Stack<(Guid Node, IEnumerator<Guid> Successors)>();
            index[root] = lowLink[root] = next++;
            stack.Push(root);
            onStack.Add(root);
            work.Push((root, Next(root).GetEnumerator()));

            while (work.TryPeek(out var frame))
            {
                var (node, edges) = frame;
                if (edges.MoveNext())
                {
                    var successor = edges.Current;
                    if (!index.ContainsKey(successor))
                    {
                        index[successor] = lowLink[successor] = next++;
                        stack.Push(successor);
                        onStack.Add(successor);
                        work.Push((successor, Next(successor).GetEnumerator()));
                    }
                    else if (onStack.Contains(successor))
                    {
                        lowLink[node] = Math.Min(lowLink[node], index[successor]);
                    }

                    continue;
                }

                work.Pop();
                if (work.TryPeek(out var parent))
                    lowLink[parent.Node] = Math.Min(lowLink[parent.Node], lowLink[node]);

                if (lowLink[node] != index[node])
                    continue;

                List<Guid> component = [];
                Guid member;
                do
                {
                    member = stack.Pop();
                    onStack.Remove(member);
                    component.Add(member);
                } while (member != node);

                if (component.Count > 1)
                {
                    foreach (var looping in component)
                        looped[looping] = components;
                    components++;
                }
            }
        }

        return looped;
    }
}
