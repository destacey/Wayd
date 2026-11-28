using Wayd.Common.Domain.Models;

namespace Wayd.Common.Application.Dtos;

/// <summary>
/// A link to a record's page in the outside system it came from, labelled with that system's name. Built when the
/// record is read from the system's link template and the record's external id; never stored.
/// </summary>
/// <param name="Url">The address of the record's page in the outside system.</param>
/// <param name="SystemName">The outside system's name, such as the Azure DevOps organization.</param>
public sealed record SourceLinkDto(string Url, string SystemName)
{
    /// <summary>
    /// The link for a record whose system shows it at <paramref name="template"/>, or null when there is no template,
    /// no system or no external id, or a placeholder the template names has no value.
    /// </summary>
    /// <remarks>Called from query projections, where EF evaluates it on the values the query reads.</remarks>
    public static SourceLinkDto? Create(string? template, string? systemName, string? externalId, IReadOnlyDictionary<string, string?>? values = null)
    {
        if (string.IsNullOrWhiteSpace(systemName))
            return null;

        var url = ExternalLink.Build(template, externalId, values);
        return url is null ? null : new SourceLinkDto(url, systemName);
    }

    /// <inheritdoc cref="Create(string?, string?, string?, IReadOnlyDictionary{string, string?}?)"/>
    public static SourceLinkDto? Create(string? template, string? systemName, int? externalId) =>
        Create(template, systemName, externalId?.ToString(System.Globalization.CultureInfo.InvariantCulture));
}
