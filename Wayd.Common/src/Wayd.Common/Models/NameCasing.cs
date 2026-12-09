using System.Globalization;
using System.Text;

namespace Wayd.Common.Models;

/// <summary>
/// English-name title-casing for strings imported from upstream HRIS systems that store names in
/// all-caps for compliance reporting (Workday's Reporting_Name, payroll systems, government
/// document exports). The detection heuristic guards against modifying already-cased input — only
/// strings that are "mostly uppercase" are touched, so a user's deliberately-cased d'Artagnan or
/// van der Berg stays as-is.
///
/// Scope is deliberately narrow: Western European naming conventions. Hungarian / Vietnamese name
/// order, full Icelandic patronymics, etc. are out of scope — they aren't common HRIS upstreams
/// for Wayd and getting them subtly wrong is worse than not trying.
/// </summary>
public static class NameCasing
{
    // A string counts as "mostly uppercase" when at least this fraction of its letters are upper:
    // "Stacey" (1/6) passes through, "STACEY" and "MCDONALD" are title-cased.
    private const double UppercaseThreshold = 0.8;

    // Word-start prefixes whose next letter is capitalized: MCDONALD → McDonald, MACINTYRE → MacIntyre.
    // Every word starting with one is affected, so MACK becomes MacK. Do not add Van/Von/De/Du/La/Le:
    // those are lowercase particles ("van der Berg") that the plain word-boundary rule already handles.
    private static readonly string[] InnerCapPrefixes = ["Mc", "Mac"];

    /// <summary>
    /// Returns a title-cased copy of <paramref name="input"/> if it is mostly uppercase. Returns
    /// the input unchanged when it is null/whitespace, already mixed-case, or contains no letters
    /// at all. Pure pass-through is the default — only deliberately-all-caps strings get touched.
    /// </summary>
    public static string? TitleCaseIfMostlyUpper(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return input;
        if (!IsMostlyUpper(input)) return input;
        return TitleCase(input);
    }

    private static bool IsMostlyUpper(string s)
    {
        int upper = 0, letters = 0;
        foreach (var ch in s)
        {
            if (!char.IsLetter(ch)) continue;
            letters++;
            if (char.IsUpper(ch)) upper++;
        }
        if (letters == 0) return false;
        return ((double)upper / letters) >= UppercaseThreshold;
    }

    /// <summary>
    /// Capitalizes the first letter of each word and lowercases the rest, then applies the Mc/Mac rule
    /// ("MCDONALD" → "Mcdonald" → "McDonald"). Whitespace, hyphens and apostrophes start a word, so
    /// "MARY-ANNE" and "O'BRIEN" become "Mary-Anne" and "O'Brien".
    /// </summary>
    private static string TitleCase(string s)
    {
        var sb = new StringBuilder(s.Length);
        var atWordStart = true;
        foreach (var ch in s)
        {
            if (char.IsWhiteSpace(ch) || ch is '-' or '\'' or '’')
            {
                sb.Append(ch);
                atWordStart = true;
                continue;
            }

            if (char.IsLetter(ch))
            {
                if (atWordStart)
                {
                    sb.Append(char.ToUpper(ch, CultureInfo.InvariantCulture));
                    atWordStart = false;
                }
                else
                {
                    sb.Append(char.ToLower(ch, CultureInfo.InvariantCulture));
                }
            }
            else
            {
                sb.Append(ch);
                atWordStart = false;
            }
        }

        return ApplyInnerCapPrefixes(sb.ToString());
    }

    /// <summary>
    /// Uppercases the letter that follows a word-start <see cref="InnerCapPrefixes"/> match in an already
    /// title-cased string. Word boundaries are the same as in <see cref="TitleCase"/>.
    /// </summary>
    private static string ApplyInnerCapPrefixes(string s)
    {
        var chars = s.ToCharArray();
        var i = 0;
        while (i < chars.Length)
        {
            if (i == 0 || IsWordBoundary(chars[i - 1]))
            {
                foreach (var prefix in InnerCapPrefixes)
                {
                    var afterPrefix = i + prefix.Length;
                    if (afterPrefix >= chars.Length) continue;
                    if (!MatchesPrefixCaseInsensitive(chars, i, prefix)) continue;
                    if (!char.IsLetter(chars[afterPrefix])) continue;

                    chars[afterPrefix] = char.ToUpper(chars[afterPrefix], CultureInfo.InvariantCulture);
                    break;
                }
            }
            i++;
        }
        return new string(chars);
    }

    private static bool IsWordBoundary(char ch) =>
        char.IsWhiteSpace(ch) || ch is '-' or '\'' or '’';

    private static bool MatchesPrefixCaseInsensitive(char[] chars, int start, string prefix)
    {
        if (start + prefix.Length > chars.Length) return false;
        for (var i = 0; i < prefix.Length; i++)
        {
            if (char.ToLowerInvariant(chars[start + i]) != char.ToLowerInvariant(prefix[i]))
                return false;
        }
        return true;
    }
}
