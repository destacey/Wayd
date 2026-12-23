using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Ardalis.GuardClauses;
using Wayd.Common.Models;
using Wayd.Common.Serialization;

namespace Wayd.Common.Domain.BusinessOrganizations;

/// <summary>
/// A business organization's short code: 2 to 10 letters and digits, held in uppercase so two that differ only in case
/// are the same code.
/// </summary>
[JsonConverter(typeof(ScalarValueObjectJsonConverterFactory))]
public sealed partial class BusinessOrganizationCode : ScalarValueObject<string>
{
    /// <summary>The longest a code can be.</summary>
    public const int MaxLength = 10;

    /// <param name="value">The code, in either case and with or without surrounding spaces.</param>
    /// <exception cref="ArgumentException">The value is not a code; see <see cref="IsValid"/>.</exception>
    public BusinessOrganizationCode(string value) : base(Validate(value))
    {
    }

    /// <summary>Whether the constructor accepts the value.</summary>
    public static bool IsValid(string? value) => value is not null && Pattern().IsMatch(Normalize(value));

    private static string Validate(string value)
    {
        Guard.Against.NullOrWhiteSpace(value);

        return IsValid(value)
            ? Normalize(value)
            : throw new ArgumentException("A business organization code must be 2 to 10 letters and digits.", nameof(value));
    }

    private static string Normalize(string value) => value.Trim().ToUpperInvariant();

    [GeneratedRegex(@"^[A-Z0-9]{2,10}\z")]
    private static partial Regex Pattern();
}
