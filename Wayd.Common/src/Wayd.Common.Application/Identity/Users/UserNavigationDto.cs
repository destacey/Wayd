using Mapster;
using Wayd.Common.Domain.Identity;

namespace Wayd.Common.Application.Identity.Users;

/// <summary>A compact reference to a user account: id, user name and display name.</summary>
public sealed record UserNavigationDto : IMapFrom<User>
{
    /// <summary>The user's id.</summary>
    public required Guid Id { get; set; }

    /// <summary>The user's user name.</summary>
    public required string UserName { get; set; }

    /// <summary>The user's display name; null when none is set.</summary>
    public string? Name { get; set; }

    public void ConfigureMapping(TypeAdapterConfig config)
    {
        config.NewConfig<User, UserNavigationDto>()
            .Map(dest => dest.Name, src => src.DisplayName);
    }
}
