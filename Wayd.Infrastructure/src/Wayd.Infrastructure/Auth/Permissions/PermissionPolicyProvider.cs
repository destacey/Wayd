using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Wayd.Infrastructure.Auth.OAuth;

namespace Wayd.Infrastructure.Auth.Permissions;

internal class PermissionPolicyProvider : IAuthorizationPolicyProvider
{
    public DefaultAuthorizationPolicyProvider FallbackPolicyProvider { get; }
    private readonly IHttpContextAccessor _httpContextAccessor;

    public PermissionPolicyProvider(
        IOptions<AuthorizationOptions> options,
        IHttpContextAccessor httpContextAccessor)
    {
        FallbackPolicyProvider = new DefaultAuthorizationPolicyProvider(options);
        _httpContextAccessor = httpContextAccessor;
    }

    public Task<AuthorizationPolicy> GetDefaultPolicyAsync()
    {
        var httpContext = _httpContextAccessor.HttpContext;

        var hasApiKeyHeader = httpContext?.Request.Headers.ContainsKey(AuthConstants.ApiKeyHeaderName) == true;

        AuthorizationPolicy policy;
        if (httpContext?.Features.Get<InProcessDelegation>() is not null)
        {
            // A hosted MCP tool call made with an OAuth access token, which carries a delegated token only this
            // scheme accepts. Chosen by the feature, which no HTTP request can set, so a request from outside
            // never reaches the scheme.
            policy = new AuthorizationPolicyBuilder()
                .AddAuthenticationSchemes(AuthConstants.DelegatedAccessTokenScheme)
                .RequireAuthenticatedUser()
                .AddRequirements(TokenScopeRequirement.Instance, PasswordChangeRequirement.Instance)
                .Build();
        }
        else if (hasApiKeyHeader)
        {
            // A PAT header authenticates with the PAT scheme alone, never also as a JWT.
            policy = new AuthorizationPolicyBuilder()
                .AddAuthenticationSchemes(AuthConstants.PersonalAccessTokenScheme)
                .RequireAuthenticatedUser()
                .AddRequirements(TokenScopeRequirement.Instance, PasswordChangeRequirement.Instance)
                .Build();
        }
        else
        {
            // Every sign-in path (local credentials and OIDC token exchange) mints a Wayd-issued JWT, so this
            // one scheme covers every interactive request.
            policy = new AuthorizationPolicyBuilder()
                .AddAuthenticationSchemes(Local.ConfigureServices.LocalJwtScheme)
                .RequireAuthenticatedUser()
                .AddRequirements(TokenScopeRequirement.Instance, PasswordChangeRequirement.Instance)
                .Build();
        }

        return Task.FromResult(policy);
    }

    public Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {

        if (policyName.StartsWith(ApplicationClaims.Permission, StringComparison.OrdinalIgnoreCase))
        {
            var policy = new AuthorizationPolicyBuilder();
            policy.AddRequirements(new PermissionRequirement(policyName), TokenScopeRequirement.Instance, PasswordChangeRequirement.Instance);
            return Task.FromResult<AuthorizationPolicy?>(policy.Build());
        }

        if (policyName.StartsWith("MustHaveAnyPermission:", StringComparison.OrdinalIgnoreCase))
        {
            var permissions = policyName["MustHaveAnyPermission:".Length..].Split(',');
            var policy = new AuthorizationPolicyBuilder();
            policy.AddRequirements(new AnyPermissionRequirement(permissions), TokenScopeRequirement.Instance, PasswordChangeRequirement.Instance);
            return Task.FromResult<AuthorizationPolicy?>(policy.Build());
        }

        return FallbackPolicyProvider.GetPolicyAsync(policyName);
    }

    public Task<AuthorizationPolicy?> GetFallbackPolicyAsync() => Task.FromResult<AuthorizationPolicy?>(null);
}