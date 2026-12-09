using Mapster;
using Wayd.AppIntegration.Domain.Models.Workday;

namespace Wayd.AppIntegration.Application.Connections.Dtos.Workday;

/// <summary>A Workday connection in a connection list, with the <c>$type</c> discriminator <c>workday</c>.</summary>
public sealed record WorkdayConnectionListDto : ConnectionListDto, IMapFrom<WorkdayConnection>
{
    public override void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<WorkdayConnection, WorkdayConnectionListDto>()
            .Inherits<Connection, ConnectionListDto>();
    }
}
