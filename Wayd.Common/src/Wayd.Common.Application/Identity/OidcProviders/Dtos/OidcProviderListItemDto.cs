namespace Wayd.Common.Application.Identity.OidcProviders.Dtos;


/// <summary>
/// An OIDC identity provider as it appears in the list of providers.
/// </summary>
/// <remarks>
/// Kept separate from the detail DTO so the API contract is explicit and the listing
/// endpoint stays stable if the detail shape grows fields later.
/// </remarks>
public sealed record OidcProviderListItemDto
{
    /// <summary>The identity provider's id.</summary>
    public Guid Id { get; set; }

    /// <summary>Stable key of the provider, recorded on every login identity that signed in through it.</summary>
    public required string Name { get; set; }

    /// <summary>Label shown for the provider on the login page.</summary>
    public required string DisplayName { get; set; }

    /// <summary>Kind of provider: MicrosoftEntraId or GenericOidc.</summary>
    public required string ProviderType { get; set; }

    /// <summary>The provider's HTTPS issuer base URL.</summary>
    public required string Authority { get; set; }

    /// <summary>Whether the provider is offered on the login page and accepts sign-ins.</summary>
    public bool IsEnabled { get; set; }
}
