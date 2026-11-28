namespace Wayd.Common.Domain.Models;

/// <summary>
/// The web addresses an outside system shows its records at, one per kind of record Wayd links back to. Each is an
/// absolute URL holding placeholders that <see cref="ExternalLink.Build"/> fills from a record when it is read.
/// </summary>
/// <remarks>
/// Every template takes <c>{externalId}</c>, the record's id in the outside system; a kind whose page needs more
/// than that names the extra placeholders on its property. A null template means the system has no page for that
/// kind of record, so it gets no link.
/// </remarks>
/// <param name="WorkItem">The page of a work item.</param>
/// <param name="Workspace">The page of a workspace, such as an Azure DevOps project.</param>
/// <param name="Sprint">
/// The page of a sprint. Besides <c>{externalId}</c> it may take <c>{projectId}</c>, <c>{team}</c> and
/// <c>{path}</c>, read from the sprint's external metadata.
/// </param>
public sealed record ExternalLinkTemplates(string? WorkItem, string? Workspace, string? Sprint)
{
    /// <summary>The longest template the database holds.</summary>
    public const int TemplateMaxLength = 1024;

    /// <summary>Templates for a system that has no pages Wayd links to.</summary>
    public static ExternalLinkTemplates None { get; } = new(null, null, null);
}
