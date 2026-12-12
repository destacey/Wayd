using System.Globalization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.OpenApi;

namespace Wayd.Infrastructure.OpenApi;

/// <summary>
/// The last pass over the finished document, for what only the whole document shows: its title and license,
/// operation ids that repeat, the way references are wrapped, and the tags in use.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>An operation id used twice fails generation. Numbering the repeat would name a client method by
/// the order the endpoints happen to be found in, and renumber it when they move.</item>
/// <item>A property that refers to a component and may be null is written
/// <c>{ "oneOf": [ { "$ref": … }, { "type": "null" } ] }</c>, the reference first, with the description the
/// generator put on either member moved onto the wrapper. A nullable scalar takes null into its own type
/// instead (<c>{ "type": ["null", "number"] }</c>).</item>
/// <item>A described reference keeps its description in a <c>oneOf</c> wrapper. The MCP server reads the
/// document as OpenAPI 3.0, which ignores anything beside a <c>$ref</c>, and these descriptions are what an
/// agent reads about a field.</item>
/// <item>A request body is never nullable: a TypeScript generator would type the argument as
/// possibly null for an endpoint that only accepts an absent body.</item>
/// <item>An object schema allows no properties beyond its own (<c>additionalProperties: false</c>). Without it
/// a TypeScript generator gives every interface an index signature.</item>
/// <item>A component is never nullable, and an enum is a string enum that lists no null, even when the
/// generator first met the type as a nullable property and described it from there. Whether a value may be
/// null is said where it is used.</item>
/// <item>An endpoint outside a controller carries no tag, and a tag no operation uses is dropped.</item>
/// <item>Each line of a description starts at its first word, and line breaks are <c>\n</c> whatever the
/// source files use. The XML documentation support indents the first line of every <c>&lt;para&gt;</c>.</item>
/// <item>A <c>minimum</c> or <c>maximum</c> a validator states as a <c>double</c> is written as that double's
/// shortest form. The generator converts it through <c>decimal</c>, which from .NET 11 keeps the double's exact
/// binary value, so a bound of 0.01 would read 0.0100000000000000002081668171.</item>
/// </list>
/// </remarks>
public sealed class DocumentShapeTransformer(SwaggerSettings settings) : IOpenApiDocumentTransformer
{
    private readonly SwaggerSettings _settings = settings;

    /// <inheritdoc />
    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        document.Info.Title = _settings.Title;
        document.Info.Version = _settings.Version ?? document.Info.Version;
        document.Info.License = new OpenApiLicense
        {
            Name = _settings.LicenseName,
            Url = Uri.TryCreate(_settings.LicenseUrl, UriKind.Absolute, out var licenseUrl) ? licenseUrl : null,
        };

        // The generator tags an endpoint outside a controller with the application's name, which would give it
        // a client class of its own.
        var applicationName = context.ApplicationServices.GetService<IHostEnvironment>()?.ApplicationName;
        var operationIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var operation in document.Paths.Values.SelectMany(p => p.Operations?.Values.AsEnumerable() ?? []))
        {
            foreach (var tag in operation.Tags?.Where(t => t.Name == applicationName).ToList() ?? [])
                operation.Tags!.Remove(tag);

            if (operation.OperationId is { } id && !operationIds.Add(id))
            {
                throw new InvalidOperationException(
                    $"Two operations have the id '{id}', which names a TypeScript client method. Rename one of the actions.");
            }

            operation.Summary = Normalize(operation.Summary);
            operation.Description = Normalize(operation.Description);

            foreach (var parameter in operation.Parameters?.OfType<OpenApiParameter>() ?? [])
            {
                parameter.Description = Normalize(parameter.Description);
                parameter.Schema = Reshape(parameter.Schema, document);
            }

            foreach (var mediaType in operation.RequestBody?.Content?.Values.OfType<OpenApiMediaType>() ?? [])
            {
                mediaType.Schema = Reshape(mediaType.Schema, document);
                if (mediaType.Schema is OpenApiSchema { Description: null } wrapper && OpenApiSchemas.NullableTarget(wrapper) is OpenApiSchemaReference body)
                    mediaType.Schema = body;
            }
            foreach (var mediaType in operation.Responses?.Values.SelectMany(r => r.Content?.Values.OfType<OpenApiMediaType>() ?? []) ?? [])
                mediaType.Schema = Reshape(mediaType.Schema, document);
        }

        foreach (var component in document.Components?.Schemas?.Values.OfType<OpenApiSchema>() ?? [])
            ReshapeComponent(component, document);

        var usedTags = document.Paths.Values
            .SelectMany(p => p.Operations?.Values.AsEnumerable() ?? [])
            .SelectMany(o => o.Tags?.Select(t => t.Name) ?? [])
            .ToHashSet(StringComparer.Ordinal);
        foreach (var tag in document.Tags?.Where(t => t.Name is null || !usedTags.Contains(t.Name)).ToList() ?? [])
            document.Tags!.Remove(tag);

        return Task.CompletedTask;
    }

    private static void ReshapeComponent(OpenApiSchema schema, OpenApiDocument document)
    {
        schema.Description = Normalize(schema.Description);
        ShortenBounds(schema);
        if (schema.Type is { } type)
            schema.Type = type & ~JsonSchemaType.Null;
        if (schema.Enum is { Count: > 0 } values)
        {
            schema.Type = JsonSchemaType.String;
            foreach (var value in values.Where(v => v is null).ToList())
                values.Remove(value);
        }

        if (schema.Properties is not null)
        {
            CloseObject(schema);
            foreach (var key in schema.Properties.Keys.ToList())
                schema.Properties[key] = Reshape(schema.Properties[key], document);
        }

        foreach (var part in schema.AllOf?.OfType<OpenApiSchema>() ?? [])
            ReshapeComponent(part, document);
    }

    /// <summary>A value's schema reshaped as above, walking into arrays, maps and inline objects.</summary>
    private static IOpenApiSchema Reshape(IOpenApiSchema? schema, OpenApiDocument document)
    {
        switch (schema)
        {
            case null:
                return new OpenApiSchema();

            case OpenApiSchemaReference reference when reference.Reference.Description is { Length: > 0 } description:
                return new OpenApiSchema
                {
                    Description = Normalize(description),
                    OneOf = [new OpenApiSchemaReference(reference.Reference.Id!, document)],
                };

            case OpenApiSchema { OneOf: [var first, var second] } wrapper when OpenApiSchemas.NullableTarget(wrapper) is { } target:
                var wrappedDescription = wrapper.Description
                    ?? (target as OpenApiSchemaReference)?.Reference.Description
                    ?? (first as OpenApiSchema)?.Description
                    ?? (second as OpenApiSchema)?.Description;
                // A scalar takes null into its own type: `{ "type": ["null", "number"] }`, not a oneOf around it.
                // ASP.NET Core wraps a nullable scalar response body this way, already nullable inside.
                if (target is OpenApiSchema { Type: { } scalarType, Enum: null or [] } scalar
                    && (scalarType & (JsonSchemaType.Object | JsonSchemaType.Array)) == 0)
                {
                    scalar.Type = scalarType | JsonSchemaType.Null;
                    scalar.Description = wrappedDescription;
                    return Reshape(scalar, document);
                }

                if (target is OpenApiSchemaReference targetReference)
                    target = new OpenApiSchemaReference(targetReference.Reference.Id!, document);
                return OpenApiSchemas.OrNull(Reshape(target, document), Normalize(wrappedDescription));

            case OpenApiSchema inline:
                inline.Description = Normalize(inline.Description);
                ShortenBounds(inline);
                if (inline.Items is not null)
                    inline.Items = Reshape(inline.Items, document);
                if (inline.AdditionalProperties is not null)
                    inline.AdditionalProperties = Reshape(inline.AdditionalProperties, document);
                if (inline.Properties is not null)
                {
                    foreach (var key in inline.Properties.Keys.ToList())
                        inline.Properties[key] = Reshape(inline.Properties[key], document);
                }

                return inline;

            default:
                return schema;
        }
    }

    private static void ShortenBounds(OpenApiSchema schema)
    {
        schema.Minimum = ShortestBound(schema.Minimum);
        schema.Maximum = ShortestBound(schema.Maximum);
    }

    /// <summary>
    /// A bound that is exactly some double's decimal expansion, as that double's shortest form; any other bound,
    /// such as one a <c>decimal</c> states, unchanged.
    /// </summary>
    private static string? ShortestBound(string? bound)
    {
        if (bound is null
            || !double.TryParse(bound, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            || !double.IsFinite(value))
            return bound;

        return ((decimal)value).ToString(CultureInfo.InvariantCulture) == bound
            ? value.ToString("R", CultureInfo.InvariantCulture)
            : bound;
    }

    /// <summary>Allows no properties beyond those listed, unless the schema is a map.</summary>
    private static void CloseObject(OpenApiSchema schema)
    {
        if (schema.AdditionalProperties is null)
            schema.AdditionalPropertiesAllowed = false;
    }

    private static string? Normalize(string? text) =>
        text is null
            ? null
            : string.Join('\n', text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n').Select(line => line.TrimStart())).Trim();
}
