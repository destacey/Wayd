namespace Wayd.Common.Application.Interfaces.ExternalWork;

public interface IExternalWorkItem
{
    int Id { get; }
    string Title { get; }
    string WorkType { get; }
    string WorkStatus { get; }
    int? ParentId { get; }
    IExternalUserRef? AssignedTo { get; }
    Instant Created { get; }
    IExternalUserRef? CreatedBy { get; }
    Instant LastModified { get; }
    IExternalUserRef? LastModifiedBy { get; }
    int? Priority { get; }
    double StackRank { get; }
    Instant? ActivatedTimestamp { get; }
    Instant? DoneTimestamp { get; }
    public Guid? TeamId { get; set; }
    string? ExternalTeamIdentifier { get; }
    int? IterationId { get; }
    /// <summary>The story points estimate; null when the item has none.</summary>
    double? StoryPoints { get; }

    /// <summary>The effort estimate; null when the item has none.</summary>
    double? Effort { get; }

    /// <summary>The size estimate; null when the item has none.</summary>
    double? Size { get; }

    IReadOnlyCollection<string> Tags { get; }

    /// <summary>The item's description as Markdown; null when it has none or the source does not sync it.</summary>
    string? Description => null;

    /// <summary>The item's acceptance criteria as Markdown; null when it has none.</summary>
    string? AcceptanceCriteria => null;

    /// <summary>A bug's steps to reproduce as Markdown; null when the item has none.</summary>
    string? ReproSteps => null;
}
