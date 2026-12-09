using Mapster;
using Wayd.AppIntegration.Domain.Models.Teams;

namespace Wayd.AppIntegration.Application.Connections.Dtos.Teams;

/// <summary>A Microsoft Teams connection in a connection list, with the <c>$type</c> discriminator <c>teams</c>.</summary>
public sealed record TeamsConnectionListDto : ConnectionListDto, IMapFrom<TeamsConnection>
{
    public override void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<TeamsConnection, TeamsConnectionListDto>()
            .Inherits<Connection, ConnectionListDto>();
    }
}
