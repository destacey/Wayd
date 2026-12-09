namespace Wayd.Work.Application.WorkItems.Dtos;

/// <summary>A compact reference to a work item named in a forecast.</summary>
public sealed record ForecastWorkItemDto
{
    /// <summary>The work item's id.</summary>
    public required Guid Id { get; init; }

    /// <summary>The work item's key, its workspace key and a number (for example <c>ABC-123</c>).</summary>
    public required string Key { get; init; }

    /// <summary>The key of the workspace the work item belongs to.</summary>
    public required string WorkspaceKey { get; init; }

    /// <summary>The work item's title.</summary>
    public required string Title { get; init; }
}
