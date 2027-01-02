using System.Linq.Expressions;
using Wayd.Common.Domain.Enums.Planning;
using Wayd.Work.Application.Iterations.Dtos;
using Wayd.Work.Application.WorkProjects.Dtos;
using Wayd.Work.Application.WorkTeams.Dtos;

namespace Wayd.Work.Application.WorkItems.Dtos;

/// <summary>
/// The work item mappings that Mapster's own configuration cannot express without a database projection reading
/// more than it returns, and the projection that uses them.
/// </summary>
/// <remarks>
/// A reference that is always mapped, such as the assignee, needs nothing here: <c>.Map(dest => dest.X, src => src.X)</c>
/// reads only the columns the reference's own mapping names. A conditional one
/// (<c>condition ? src.Iteration : null</c>, or a condition passed to <c>Map</c>) reads the whole row, so these
/// name their columns. They repeat the reference DTO's own mapping: a field added to one is added here too.
/// </remarks>
internal static class WorkItemProjections
{
    /// <summary>The sprint the work item is in; null when it is in none, or in an iteration that is no sprint.</summary>
    public static readonly Expression<Func<WorkItem, WorkIterationNavigationDto?>> Sprint = src =>
        src.Iteration == null || src.Iteration.Type != IterationType.Sprint
            ? null
            : new WorkIterationNavigationDto
            {
                Id = src.Iteration.Id,
                Key = src.Iteration.Key,
                Name = src.Iteration.Name,
                Team = src.Iteration.Team == null
                    ? null
                    : new WorkTeamNavigationDto
                    {
                        Id = src.Iteration.Team.Id,
                        Key = src.Iteration.Team.Key,
                        Name = src.Iteration.Team.Name,
                        Code = src.Iteration.Team.Code.Value,
                        Type = src.Iteration.Team.Type.GetDisplayName(),
                    },
            };

    /// <summary>The work item's own project, or else its parent's; null when neither is set.</summary>
    public static readonly Expression<Func<WorkItem, WorkProjectNavigationDto?>> Project = src =>
        src.Project != null
            ? new WorkProjectNavigationDto { Id = src.Project.Id, Key = src.Project.Key.Value, Name = src.Project.Name }
            : src.ParentProject != null
                ? new WorkProjectNavigationDto { Id = src.ParentProject.Id, Key = src.ParentProject.Key.Value, Name = src.ParentProject.Name }
                : null;

    /// <summary>The work item's tags in their stored order.</summary>
    /// <remarks>
    /// Handing the collection to a method reads its JSON column once per item; a <c>Select</c> on it joins the
    /// tags in SQL, repeating the item's row for each. Project a DTO that maps this with
    /// <see cref="ProjectWorkItemsTo{TDto}"/>.
    /// </remarks>
    public static readonly Expression<Func<WorkItem, List<string>>> Tags = src => TagValues(src.Tags);

    /// <summary>Projects work items to a DTO that maps <see cref="Tags"/>.</summary>
    /// <remarks>
    /// The tags are owned entities read without their owner. EF Core throws on a tracking query that does so, and
    /// only against a real provider, so a fake context does not catch a plain <c>ProjectToType</c>.
    /// </remarks>
    public static IQueryable<TDto> ProjectWorkItemsTo<TDto>(this IQueryable<WorkItem> workItems)
        => workItems.AsNoTracking().ProjectToType<TDto>();

    // Null when the column is, as it is for an item whose tags were never written.
    private static List<string> TagValues(IEnumerable<WorkItemTag>? tags) => tags is null ? [] : [.. tags.Select(t => t.Value)];
}
