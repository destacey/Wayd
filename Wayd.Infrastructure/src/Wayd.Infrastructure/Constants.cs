namespace Wayd.Infrastructure;

public static class ServiceEndpoints
{
    public const string AlivenessEndpointPath = "/alive";
    public const string HealthEndpointPath = "/api/health";
    public const string StartupEndpointPath = "/startup";

    /// <summary>The path every SignalR hub is mapped under, with its <c>negotiate</c> and <c>refresh</c> endpoints.</summary>
    public const string HubsPathPrefix = "/hubs";
}

public static class AuthConstants
{
    public const string ApiKeyHeaderName = "x-api-key";

    /// <summary>The authentication scheme for a Wayd-issued JWT, which every interactive sign-in ends with.</summary>
    public const string LocalJwtScheme = "LocalJwt";

    /// <summary>The authentication scheme for a personal access token sent in the <see cref="ApiKeyHeaderName"/> header.</summary>
    public const string PersonalAccessTokenScheme = "PersonalAccessToken";

    /// <summary>
    /// The authentication scheme for an access token from Wayd's OAuth authorization server, accepted only where a
    /// policy names it: the hosted MCP endpoint.
    /// </summary>
    public const string OAuthAccessTokenScheme = "OAuthAccessToken";

    /// <summary>
    /// The authentication scheme for the token a hosted MCP tool call made with an OAuth access token carries through
    /// the API in process, naming the user and, as its actor, the client. It accepts nothing that arrives over HTTP.
    /// </summary>
    public const string DelegatedAccessTokenScheme = "DelegatedAccessToken";
}
