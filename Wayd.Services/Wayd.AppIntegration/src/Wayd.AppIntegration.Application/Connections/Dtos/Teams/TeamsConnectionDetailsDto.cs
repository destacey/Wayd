using Mapster;
using Wayd.AppIntegration.Domain.Models.Teams;

namespace Wayd.AppIntegration.Application.Connections.Dtos.Teams;

/// <summary>
/// A Microsoft Teams communication connection with its configuration, returned by the get-connection operation
/// with the <c>$type</c> discriminator <c>teams</c>.
/// </summary>
public sealed record TeamsConnectionDetailsDto : ConnectionDetailsDto, IMapFrom<TeamsConnection>
{
    /// <summary>The configuration for the Teams connection.</summary>
    public required TeamsConnectionConfigurationDto Configuration { get; set; }

    public override void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<TeamsConnection, TeamsConnectionDetailsDto>()
            .Inherits<Connection, ConnectionDetailsDto>();
    }
}
