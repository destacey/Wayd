namespace Wayd.Web.Api.Models.AppIntegrations.Connections;

/// <summary>Maps Azure DevOps teams on a connection to Wayd teams; <c>connectionId</c> must match the connection id in the route.</summary>
public sealed record AzdoConnectionTeamMappingsRequest
{
    /// <summary>
    /// The unique identifier of the Azure DevOps connection.
    /// </summary>
    public Guid ConnectionId { get; set; }

    /// <summary>
    /// The Azure DevOps teams and the Wayd team each maps to.
    /// </summary>
    public List<AzdoWorkspaceTeamMappingRequest> TeamMappings { get; set; } = [];

    public UpdateAzureDevOpsConnectionTeamMappingsCommand ToUpdateAzureDevOpsConnectionTeamMappingsCommand(Guid[] validInternalTeamIds)
    {
        var teamMappings = TeamMappings
            .Select(t => t.ToAzureDevOpsWorkspaceTeamMappingDto())
            .ToList();
        return new UpdateAzureDevOpsConnectionTeamMappingsCommand(ConnectionId, teamMappings, validInternalTeamIds);
    }
}

public sealed class AzdoConnectionTeamMappingsRequestValidator : CustomValidator<AzdoConnectionTeamMappingsRequest>
{
    public AzdoConnectionTeamMappingsRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(t => t.ConnectionId)
            .NotEmpty();
    }
}
