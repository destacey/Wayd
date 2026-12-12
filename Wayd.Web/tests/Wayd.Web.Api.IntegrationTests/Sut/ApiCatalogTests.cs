using System.Net;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Wayd.Infrastructure.OpenApi;
using Wayd.Web.Api.IntegrationTests.Infrastructure;
using Wayd.Web.Api.Mcp;

namespace Wayd.Web.Api.IntegrationTests.Sut;

/// <summary>
/// Holds the API catalog (RFC 9727) and <c>/openapi.json</c> to leading a tool that knows neither path in
/// advance to the OpenAPI document and the API reference.
/// </summary>
[Collection(InMemoryApiTestCollection.Name)]
public sealed class ApiCatalogTests(WaydApiFactory factory)
{
    private readonly WaydApiFactory _factory = factory;

    [Fact]
    public async Task Catalog_LinksTheDocumentAndTheReference()
    {
        // Arrange
        using var client = _factory.CreateClient();

        // Act
        using var response = await client.GetAsync("/.well-known/api-catalog", TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/linkset+json");
        var link = JsonNode.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))!["linkset"]![0]!;
        ((string)link["service-desc"]![0]!["href"]!).Should().EndWith("/openapi/v1.json");
        ((string)link["service-doc"]![0]!["href"]!).Should().EndWith("/scalar");

        using var document = await client.GetAsync(new Uri((string)link["service-desc"]![0]!["href"]!).PathAndQuery, TestContext.Current.CancellationToken);
        document.StatusCode.Should().Be(HttpStatusCode.OK, "the catalog must point at the document the API serves");
    }

    [Fact]
    public async Task Catalog_NamesItselfInALinkHeaderForAHeadRequest()
    {
        // Arrange
        using var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Head, "/.well-known/api-catalog");

        // Act
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.GetValues("Link").Should().ContainSingle().Which.Should().EndWith("/.well-known/api-catalog>; rel=\"api-catalog\"");
    }

    [Fact]
    public async Task ConventionalDocumentPath_RedirectsToTheDocument()
    {
        // Arrange
        using var client = _factory.CreateClient(new() { AllowAutoRedirect = false });

        // Act
        using var response = await client.GetAsync("/openapi.json", TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        response.Headers.Location!.OriginalString.Should().Be(WaydOpenApiDocument.DocumentPath);
    }

    [Fact]
    public async Task Disabled_ServesNoDescriptionAndStillBuildsMcpTools()
    {
        // Arrange — the reference deployment turns the HTTP routes off; the hosted MCP server still
        // describes its tools from the document, so disabling the routes must not unregister it.
        var host = _factory.HostWith(("SwaggerSettings:Enable", "false"));
        using var client = host.CreateClient();

        // Act
        using var scalar = await client.GetAsync(WaydOpenApiDocument.ReferencePath, TestContext.Current.CancellationToken);
        using var document = await client.GetAsync(WaydOpenApiDocument.DocumentPath, TestContext.Current.CancellationToken);
        using var catalog = await client.GetAsync("/.well-known/api-catalog", TestContext.Current.CancellationToken);
        using var conventional = await client.GetAsync("/openapi.json", TestContext.Current.CancellationToken);
        var tools = await host.Services.GetRequiredService<McpToolCatalog>().GetTools();

        // Assert
        scalar.StatusCode.Should().Be(HttpStatusCode.NotFound);
        document.StatusCode.Should().Be(HttpStatusCode.NotFound);
        catalog.StatusCode.Should().Be(HttpStatusCode.NotFound);
        conventional.StatusCode.Should().Be(HttpStatusCode.NotFound);
        tools.Select(t => t.ProtocolTool.Name).Should().Contain("DeliveryMetrics_GetDeliveryMetrics");
    }
}
