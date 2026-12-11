using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Wayd.Infrastructure.ConnectorModules;
using Wayd.Integrations.AzureDevOps;

namespace Wayd.Infrastructure.Tests.Sut.ConnectorModules;

/// <summary>
/// Holds the Azure DevOps client's transport: it asks for compressed responses, and its own handler
/// leaves the host's resilience pipeline, which honours Azure DevOps's Retry-After, in place.
/// </summary>
public sealed class AzureDevOpsConnectorModuleTests
{
    [Fact]
    public void Register_GivesTheClientAPrimaryHandlerThatDecompressesResponses()
    {
        // Arrange
        var services = new ServiceCollection().AddLogging();
        new AzureDevOpsConnectorModule().Register(services);
        using var provider = services.BuildServiceProvider();

        // Act
        var chain = provider.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(AzureDevOpsHttpClient.Name);

        // Assert
        var primary = chain;
        while (primary is DelegatingHandler delegating)
            primary = delegating.InnerHandler!;
        primary.Should().BeOfType<HttpClientHandler>()
            .Which.AutomaticDecompression.Should().Be(DecompressionMethods.All);
    }

    [Fact]
    public async Task Register_KeepsTheHostsRetryOfAThrottledRequest()
    {
        // Arrange
        var services = new ServiceCollection().AddLogging();
        services.ConfigureHttpClientDefaults(http => http.AddStandardResilienceHandler());
        new AzureDevOpsConnectorModule().Register(services);
        var primary = new ThrottlingOnceHandler();
        services.AddHttpClient(AzureDevOpsHttpClient.Name).ConfigurePrimaryHttpMessageHandler(() => primary);
        using var provider = services.BuildServiceProvider();
        var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(AzureDevOpsHttpClient.Name);

        // Act
        using var response = await client.GetAsync("https://dev.azure.com/acme/_apis/wit/reporting/workitemrevisions", TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        primary.Attempts.Should().Be(2);
    }

    /// <summary>Answers the first request as Azure DevOps does when throttling, and every later one with success.</summary>
    private sealed class ThrottlingOnceHandler : HttpMessageHandler
    {
        public int Attempts { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Attempts++;
            var response = Attempts == 1
                ? new HttpResponseMessage(HttpStatusCode.TooManyRequests) { Headers = { RetryAfter = new(TimeSpan.Zero) } }
                : new HttpResponseMessage(HttpStatusCode.OK);
            return Task.FromResult(response);
        }
    }
}
