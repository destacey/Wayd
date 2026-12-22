using System.Reflection;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Microsoft.FeatureManagement;
using Wayd.Infrastructure.Hosting;
using Wayd.Common.Domain.FeatureManagement;

namespace Wayd.Web.Api.Mcp;

/// <summary>Registers and maps the hosted MCP server.</summary>
public static class McpServerSetup
{
    /// <summary>The path the MCP server is served at.</summary>
    public const string Path = "/mcp";

    /// <summary>
    /// Registers the MCP server, the tool catalogue it serves, and the prompts generated from the skills
    /// (<see cref="SkillPrompt"/>), which every connection is offered whatever toolsets it chose,
    /// except the skills of a module or flag that is off.
    /// </summary>
    public static IServiceCollection AddWaydMcp(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddSingleton<ApiPipeline>();
        services.AddTransient<IStartupFilter>(sp => sp.GetRequiredService<ApiPipeline>());
        services.AddTransient<IStartupFilter, McpFeatureGate>();
        services.AddSingleton<McpToolCatalog>();
        services.AddHostedService<McpToolCatalogWarmup>();
        services.AddWaydMcpAuthentication();

        services.AddMcpServer(options =>
            {
                options.ServerInfo = new Implementation
                {
                    Name = "wayd",
                    Title = "Wayd",
                    Version = typeof(McpServerSetup).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0",
                };
                options.ServerInstructions = McpServerInstructions.Text;
                options.Capabilities = new ServerCapabilities { Tools = new ToolsCapability(), Prompts = new PromptsCapability() };
                options.PromptCollection = [.. SkillPrompt.All];
            })
            .WithHttpTransport(options =>
            {
                options.Stateless = true;
                options.ConfigureSessionOptions = async (context, serverOptions, _) =>
                {
                    // A module or flag that is off takes its tools, its skill and the skill's prompt with it.
                    var (tools, skills) = await context.RequestServices.GetRequiredService<McpToolCatalog>()
                        .GetOffered(McpToolFilter.For(context), context.RequestServices.GetRequiredService<IFeatureManager>());
                    var collection = new McpServerPrimitiveCollection<McpServerTool>();
                    foreach (var tool in tools)
                        collection.Add(tool);
                    serverOptions.ToolCollection = collection;

                    var offered = skills.Select(s => s.Name).ToHashSet(StringComparer.Ordinal);
                    var prompts = new McpServerPrimitiveCollection<McpServerPrompt>();
                    foreach (var prompt in SkillPrompt.All.Where(p => offered.Contains(p.ProtocolPrompt.Name)))
                        prompts.Add(prompt);
                    serverOptions.PromptCollection = prompts;
                };
            });

        return services;
    }

    /// <summary>
    /// Maps the MCP server at <see cref="Path"/> for authenticated callers; <see cref="McpFeatureGate"/> hides it
    /// while the <see cref="FeatureFlags.McpServer"/> flag is off. A request whose <see cref="McpToolFilter"/>
    /// cannot be read is refused with 400.
    /// </summary>
    public static WebApplication MapWaydMcp(this WebApplication app)
    {
        // Resolved here so a malformed value stops the host at startup rather than on the first MCP request.
        if (!app.Services.GetRequiredService<PublicUrl>().IsConfigured && !app.Environment.IsDevelopment())
        {
            app.Logger.LogError(
                "{Setting} is not set, so the MCP endpoint and its OAuth authorization server answer 503 until it is. "
                + "Set it to the URL clients reach the API at, such as https://api.wayd.example.com.",
                PublicUrl.ConfigurationKey);
        }

        if (app.Services.GetRequiredService<WebClientUrl>().Value is null)
        {
            app.Logger.LogWarning(
                "{Setting} is not set, so MCP clients cannot sign in with OAuth: there is no consent page to send the user to.",
                WebClientUrl.ConfigurationKey);
        }

        app.UseWhen(
            context => context.Request.Path.StartsWithSegments(Path),
            branch => branch.Use(async (context, next) =>
            {
                var filter = McpToolFilter.From(context.Request);
                if (filter.IsFailure)
                {
                    context.Response.StatusCode = StatusCodes.Status400BadRequest;
                    await context.Response.WriteAsync(filter.Error, context.RequestAborted);
                    return;
                }
                McpToolFilter.Store(context, filter.Value);

                await next(context);
            }));

        // A tool call that reaches the API is counted once, by the request it makes there (ApiPipeline), not again as
        // the MCP message carrying it. The protocol's own messages and the tools that serve static content (skills,
        // import file formats) are cheap and not counted.
        app.MapMcp(Path).RequireAuthorization(McpAuthentication.Policy).DisableRateLimiting();
        app.MapWaydAuthorizationServerMetadata();
        app.MapWaydAuthorizationServer();

        return app;
    }
}
