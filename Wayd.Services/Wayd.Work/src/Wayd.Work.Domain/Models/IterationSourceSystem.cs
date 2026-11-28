namespace Wayd.Work.Domain.Models;

/// <summary>
/// The outside system an iteration corresponds to, as Work's <see cref="WorkExternalSystem"/> copy describes it, with
/// the iteration's external metadata a sprint's page is addressed by. Read-only: a join worked out when a query runs,
/// never stored.
/// </summary>
/// <remarks>
/// Absent for an iteration with no external reference, or whose system Work holds no copy of yet.
/// </remarks>
public sealed class IterationSourceSystem
{
    private IterationSourceSystem() { }

    /// <summary>The iteration this describes the system of.</summary>
    public Guid IterationId { get; private set; }

    /// <summary>The system's name, which labels links to it.</summary>
    public string SystemName { get; private set; } = default!;

    /// <summary>Where the system shows a sprint; see <see cref="ExternalLinkTemplates.Sprint"/>.</summary>
    public string? SprintUrlTemplate { get; private set; }

    /// <summary>The <c>ProjectId</c> external metadata: the Azure DevOps project the iteration belongs to.</summary>
    public string? ProjectId { get; private set; }

    /// <summary>The <c>Team</c> external metadata: the Azure DevOps team whose iteration this is.</summary>
    public string? Team { get; private set; }

    /// <summary>The <c>Path</c> external metadata, with <c>/</c> between its levels as a web address takes them.</summary>
    public string? Path { get; private set; }

    /// <summary>The values a sprint template's placeholders besides <c>{externalId}</c> are filled from.</summary>
    /// <remarks>Azure DevOps stores a path with a leading separator, which in a link would leave an empty segment.</remarks>
    public IReadOnlyDictionary<string, string?> LinkValues() => new Dictionary<string, string?>
    {
        ["projectId"] = ProjectId,
        ["team"] = Team,
        ["path"] = Path?.Trim('/'),
    };
}
