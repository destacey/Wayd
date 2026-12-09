using System.Text.Json.Serialization;
using Wayd.Common.Domain.Models;
using Wayd.Common.Extensions;

namespace Wayd.AppIntegration.Domain.Models;

public sealed class AzureDevOpsBoardsWorkspace : IntegrationObject<Guid>
{
    private AzureDevOpsBoardsWorkspace() { }

    [JsonConstructor]
    private AzureDevOpsBoardsWorkspace(Guid externalId, string name, string? description, Guid? workProcessId, IntegrationState<Guid>? integrationState)
    {
        ExternalId = externalId;
        Name = name;
        Description = description;
        WorkProcessId = workProcessId;
        IntegrationState = integrationState;
    }

    public Guid ExternalId { get; private init; }

    /// <summary>The Azure DevOps project's name, trimmed.</summary>
    public string Name
    {
        get;
        private set => field = Guard.Against.NullOrWhiteSpace(value, nameof(Name)).Trim();
    } = null!;

    /// <summary>The Azure DevOps project's description, trimmed; null when blank.</summary>
    public string? Description
    {
        get;
        private set => field = value.NullIfWhiteSpacePlusTrim();
    }

    /// <summary>The external id of the Azure DevOps process the project uses.</summary>
    public Guid? WorkProcessId { get; private set; }

    public Result Update(string name, string? description, Guid? workProcessId)
    {
        Name = name;
        Description = description;
        WorkProcessId = workProcessId;

        return Result.Success();
    }

    public static AzureDevOpsBoardsWorkspace Create(Guid externalId, string name, string? description, Guid? workProcessId)
    {
        return new AzureDevOpsBoardsWorkspace(externalId, name, description, workProcessId, null);
    }
}
