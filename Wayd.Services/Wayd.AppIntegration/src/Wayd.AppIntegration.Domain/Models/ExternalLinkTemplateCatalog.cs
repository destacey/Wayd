using Wayd.Common.Domain.Enums.AppIntegrations;
using Wayd.Common.Domain.Models;

namespace Wayd.AppIntegration.Domain.Models;

/// <summary>
/// Where each kind of outside system shows its records, as the link templates an <see cref="ExternalSystem"/> holds.
/// The page shapes are facts about the vendor; the system's base URL places them in one instance of it.
/// </summary>
internal static class ExternalLinkTemplateCatalog
{
    /// <summary>
    /// The templates for a system of <paramref name="connector"/> reached at <paramref name="baseUrl"/>, or
    /// <see cref="ExternalLinkTemplates.None"/> when the system has no address or no pages Wayd links to.
    /// </summary>
    public static ExternalLinkTemplates For(Connector connector, string? baseUrl)
    {
        if (string.IsNullOrWhiteSpace(baseUrl))
            return ExternalLinkTemplates.None;

        var root = baseUrl.Trim().TrimEnd('/');

        return connector switch
        {
            // Work item pages resolve at the organization, whichever project holds the item. A project's page takes
            // its id as well as its name, so a renamed project keeps its link. A sprint's page is one team's view of
            // an iteration, addressed by its path.
            Connector.AzureDevOps => new ExternalLinkTemplates(
                WorkItem: $"{root}/_workitems/edit/{{externalId}}",
                Workspace: $"{root}/{{externalId}}",
                Sprint: $"{root}/{{projectId}}/_sprints/taskboard/{{team}}/{{path}}"),

            _ => ExternalLinkTemplates.None,
        };
    }
}
