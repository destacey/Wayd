using System.Text;

namespace Wayd.Common.Domain.Models;

/// <summary>
/// Builds the link to a record's page in its outside system from one of the system's
/// <see cref="ExternalLinkTemplates"/>. Links are built when a record is read and never stored, so a change to the
/// system's address changes every link at once.
/// </summary>
public static class ExternalLink
{
    /// <summary>The placeholder every template takes: the record's id in the outside system.</summary>
    public const string ExternalIdPlaceholder = "externalId";

    /// <summary>
    /// Fills <paramref name="template"/>'s <c>{name}</c> placeholders, <c>{externalId}</c> from
    /// <paramref name="externalId"/> and any other from <paramref name="values"/>.
    /// </summary>
    /// <remarks>
    /// Each value is escaped for a URL one <c>/</c>-separated segment at a time, so a value that is a path, such as an
    /// iteration path, keeps its slashes. Placeholder names compare case-insensitively.
    /// </remarks>
    /// <returns>
    /// The link, or null when there is no template or no external id, or when a placeholder the template names has no
    /// value: a link with a hole in it would lead nowhere.
    /// </returns>
    public static string? Build(string? template, string? externalId, IReadOnlyDictionary<string, string?>? values = null)
    {
        if (string.IsNullOrWhiteSpace(template) || string.IsNullOrWhiteSpace(externalId))
            return null;

        var link = new StringBuilder(template.Length + 64);
        var position = 0;
        while (position < template.Length)
        {
            var open = template.IndexOf('{', position);
            if (open < 0)
            {
                link.Append(template, position, template.Length - position);
                break;
            }

            var close = template.IndexOf('}', open + 1);
            if (close < 0)
                return null;

            link.Append(template, position, open - position);

            var name = template.Substring(open + 1, close - open - 1);
            var value = Value(name, externalId, values);
            if (string.IsNullOrWhiteSpace(value))
                return null;

            link.Append(Escape(value.Trim()));
            position = close + 1;
        }

        return link.ToString();
    }

    private static string? Value(string name, string externalId, IReadOnlyDictionary<string, string?>? values)
    {
        if (string.Equals(name, ExternalIdPlaceholder, StringComparison.OrdinalIgnoreCase))
            return externalId;

        if (values is null)
            return null;

        foreach (var (key, value) in values)
        {
            if (string.Equals(key, name, StringComparison.OrdinalIgnoreCase))
                return value;
        }

        return null;
    }

    private static string Escape(string value) =>
        string.Join('/', value.Split('/').Select(Uri.EscapeDataString));
}
