using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using Wayd.Infrastructure.OpenApi;

namespace Wayd.Infrastructure.Tests.Sut.OpenApi;

public sealed class DocumentShapeTransformerTests
{
    [Fact]
    public async Task TransformAsync_FoldsNullIntoANullableScalarResponse()
    {
        // Arrange — how ASP.NET Core 11 describes a `double?` response body
        var document = DocumentResponding(new OpenApiSchema
        {
            OneOf =
            [
                new OpenApiSchema { Type = JsonSchemaType.Number | JsonSchemaType.Null, Format = "double" },
                new OpenApiSchema { Type = JsonSchemaType.Null },
            ],
        });

        // Act
        await Transform(document);

        // Assert
        var schema = ResponseSchema(document).Should().BeOfType<OpenApiSchema>().Subject;
        schema.OneOf.Should().BeNullOrEmpty();
        schema.Type.Should().Be(JsonSchemaType.Number | JsonSchemaType.Null);
        schema.Format.Should().Be("double");
    }

    [Fact]
    public async Task TransformAsync_KeepsANullableReferenceResponseAsOneOf()
    {
        // Arrange
        var document = DocumentResponding(schema: null);
        document.AddComponent("TeamDto", new OpenApiSchema { Type = JsonSchemaType.Object });
        SetResponseSchema(document, new OpenApiSchema
        {
            OneOf = [new OpenApiSchemaReference("TeamDto", document), new OpenApiSchema { Type = JsonSchemaType.Null }],
        });

        // Act
        await Transform(document);

        // Assert
        var schema = ResponseSchema(document).Should().BeOfType<OpenApiSchema>().Subject;
        schema.OneOf.Should().HaveCount(2);
        schema.OneOf![0].Should().BeOfType<OpenApiSchemaReference>().Which.Reference.Id.Should().Be("TeamDto");
        schema.OneOf[1].Type.Should().Be(JsonSchemaType.Null);
    }

    [Fact]
    public async Task TransformAsync_KeepsANullableArrayResponseAsOneOf()
    {
        // Arrange
        var document = DocumentResponding(new OpenApiSchema
        {
            OneOf =
            [
                new OpenApiSchema { Type = JsonSchemaType.Array, Items = new OpenApiSchema { Type = JsonSchemaType.String } },
                new OpenApiSchema { Type = JsonSchemaType.Null },
            ],
        });

        // Act
        await Transform(document);

        // Assert
        var schema = ResponseSchema(document).Should().BeOfType<OpenApiSchema>().Subject;
        schema.OneOf.Should().HaveCount(2);
        schema.OneOf![0].Type.Should().Be(JsonSchemaType.Array);
        schema.OneOf[1].Type.Should().Be(JsonSchemaType.Null);
    }

    [Theory]
    [InlineData("0.0100000000000000002081668171", "0.01")]
    [InlineData("100", "100")]
    [InlineData("0.1234567890123456789", "0.1234567890123456789")]
    [InlineData("9007199254740993", "9007199254740993")]
    public async Task TransformAsync_WritesADoubleBoundInItsShortestForm(string written, string expected)
    {
        // Arrange — the first is 0.01d converted to decimal on .NET 11; the others are not a double's expansion
        var document = DocumentResponding(schema: null);
        document.AddComponent("Thresholds", new OpenApiSchema
        {
            Type = JsonSchemaType.Object,
            Properties = new Dictionary<string, IOpenApiSchema>
            {
                ["ratio"] = new OpenApiSchema { Type = JsonSchemaType.Number, Minimum = written, Maximum = written },
            },
        });

        // Act
        await Transform(document);

        // Assert
        var ratio = document.Components!.Schemas!["Thresholds"].Properties!["ratio"];
        ratio.Minimum.Should().Be(expected);
        ratio.Maximum.Should().Be(expected);
    }

    private static OpenApiDocument DocumentResponding(IOpenApiSchema? schema)
    {
        var document = new OpenApiDocument
        {
            Info = new OpenApiInfo(),
            Paths = new OpenApiPaths
            {
                ["/api/values"] = new OpenApiPathItem
                {
                    Operations = new Dictionary<HttpMethod, OpenApiOperation>
                    {
                        [HttpMethod.Get] = new()
                        {
                            OperationId = "Values_Get",
                            Responses = new OpenApiResponses
                            {
                                ["200"] = new OpenApiResponse
                                {
                                    Description = "OK",
                                    Content = new Dictionary<string, IOpenApiMediaType> { ["application/json"] = new OpenApiMediaType() },
                                },
                            },
                        },
                    },
                },
            },
        };
        SetResponseSchema(document, schema);
        return document;
    }

    private static OpenApiMediaType MediaType(OpenApiDocument document) =>
        (OpenApiMediaType)document.Paths["/api/values"].Operations![HttpMethod.Get].Responses!["200"].Content!["application/json"];

    private static void SetResponseSchema(OpenApiDocument document, IOpenApiSchema? schema) => MediaType(document).Schema = schema;

    private static IOpenApiSchema? ResponseSchema(OpenApiDocument document) => MediaType(document).Schema;

    private static Task Transform(OpenApiDocument document) =>
        new DocumentShapeTransformer(new SwaggerSettings()).TransformAsync(
            document,
            new OpenApiDocumentTransformerContext
            {
                DocumentName = "v1",
                DescriptionGroups = [],
                ApplicationServices = new Mock<IServiceProvider>().Object,
            },
            TestContext.Current.CancellationToken);
}
