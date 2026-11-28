namespace Wayd.Common.Application.Models;

/// <summary>
/// What Azure DevOps says of an iteration beyond its id, name and dates, kept as the iteration's external metadata.
/// </summary>
public sealed class AzdoIterationMetadata
{
    /// <summary>The project the iteration belongs to.</summary>
    public Guid ProjectId { get; set; }

    /// <summary>The iteration node's GUID, beside the integer id Wayd keys it by.</summary>
    public Guid Identifier { get; set; }

    /// <summary>The iteration's path within the project, starting with the project name.</summary>
    public required string Path { get; set; }

    /// <summary>
    /// The name of the Azure DevOps team whose iteration this is, when Wayd maps it to a team. A sprint's page in
    /// Azure DevOps is that team's view of the iteration, so its link is built from the name.
    /// </summary>
    public string? TeamName { get; set; }
}
