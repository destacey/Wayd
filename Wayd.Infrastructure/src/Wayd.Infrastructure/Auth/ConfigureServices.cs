using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Wayd.Common.Application.Identity.Bootstrap;
using Wayd.Infrastructure.Auth.Bootstrap;
using Wayd.Infrastructure.Auth.Local;
using Wayd.Infrastructure.Auth.OAuth;
using Wayd.Infrastructure.Auth.Oidc;
using Wayd.Infrastructure.Auth.Permissions;
using Wayd.Infrastructure.Auth.PersonalAccessToken;

namespace Wayd.Infrastructure.Auth;

internal static class ConfigureServices
{
    internal static IServiceCollection AddAuth(this IServiceCollection services, IConfiguration config, IHostEnvironment environment)
    {
        services.AddOptions<BootstrapSettings>()
            .BindConfiguration(BootstrapSettings.SectionName)
            .Validate(s => s.IsValid(), $"{BootstrapSettings.SectionName}:{nameof(BootstrapSettings.Token)} must be at least {BootstrapSettings.MinimumTokenLength} characters when set, and {BootstrapSettings.SectionName}:{nameof(BootstrapSettings.TokenLifetimeHours)} from 1 to 720.")
            .ValidateOnStart();
        services.AddScoped<BootstrapTokenService>();
        services.AddScoped<IBootstrapTokenService>(sp => sp.GetRequiredService<BootstrapTokenService>());

        return services
            .AddCurrentUser()
            .AddPermissions()

            // Must add identity before adding auth!
            .AddIdentity()
            .AddLocalJwtAuth(config, environment)
            .AddOidcProviderRegistry()
            .AddPersonalAccessTokenAuth()
            .AddOAuthClients()
            .AddAuthorizationPolicies();
    }

    private static IServiceCollection AddAuthorizationPolicies(this IServiceCollection services)
    {
        services.AddAuthorization(options =>
        {
            // Default policy is dynamically determined by PermissionPolicyProvider
            // based on the presence of the x-api-key header to avoid unnecessary PAT authentication attempts
        });

        return services;
    }

    private static IServiceCollection AddCurrentUser(this IServiceCollection services) =>
        services
            .AddHttpContextAccessor()
            // Scoped: shared by CurrentUser and the handler's DbContext within one message/request scope.
            // The message header carries the id across the send→handle scope boundary (see AmbientUserId).
            .AddScoped<AmbientUserId>()
            .AddScoped<ICurrentUser, CurrentUser>()
            .AddScoped(sp => (ICurrentUserInitializer)sp.GetRequiredService<ICurrentUser>());

    private static IServiceCollection AddPermissions(this IServiceCollection services) =>
        services
            // Scoped so the per-scope permission cache matches the lifetime of CurrentUser/DbContext.
            .AddScoped<ICurrentPrincipal, CurrentPrincipal>()
            .AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>()
            .AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>()
            .AddScoped<IAuthorizationHandler, AnyPermissionAuthorizationHandler>()
            .AddSingleton<IAuthorizationHandler, TokenScopeAuthorizationHandler>()
            .AddSingleton<IAuthorizationHandler, PasswordChangeAuthorizationHandler>();
}