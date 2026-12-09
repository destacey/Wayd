using Mapster;
using Wayd.AppIntegration.Domain.Models.AzureOpenAI;

namespace Wayd.AppIntegration.Application.Connections.Dtos.AzureOpenAI;

/// <summary>An Azure OpenAI connection in a connection list, with the <c>$type</c> discriminator <c>azure-openai</c>.</summary>
public sealed record AzureOpenAIConnectionListDto : ConnectionListDto, IMapFrom<AzureOpenAIConnection>
{
    public override void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<AzureOpenAIConnection, AzureOpenAIConnectionListDto>()
            .Inherits<Connection, ConnectionListDto>();
    }
}
