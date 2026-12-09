using Mapster;
using Wayd.AppIntegration.Domain.Models.Workday;

namespace Wayd.AppIntegration.Application.Connections.Dtos.Workday;

/// <summary>
/// A Workday connection with its configuration, returned by the get-connection operation with the <c>$type</c>
/// discriminator <c>workday</c>.
/// </summary>
public sealed record WorkdayConnectionDetailsDto : ConnectionDetailsDto, IMapFrom<WorkdayConnection>
{
    /// <summary>
    /// The configuration for the Workday connection.
    /// </summary>
    public required WorkdayConnectionConfigurationDto Configuration { get; set; }

    public override void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<WorkdayConnection, WorkdayConnectionDetailsDto>()
            .Inherits<Connection, ConnectionDetailsDto>();
    }
}
