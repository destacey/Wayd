using Mapster;
using Wayd.AppIntegration.Domain.Models.Entra;

namespace Wayd.AppIntegration.Application.Connections.Dtos.Entra;

/// <summary>A Microsoft Entra ID connection in a connection list, with the <c>$type</c> discriminator <c>entra</c>.</summary>
public sealed record EntraConnectionListDto : ConnectionListDto, IMapFrom<EntraConnection>
{
    public override void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<EntraConnection, EntraConnectionListDto>()
            .Inherits<Connection, ConnectionListDto>();
    }
}
