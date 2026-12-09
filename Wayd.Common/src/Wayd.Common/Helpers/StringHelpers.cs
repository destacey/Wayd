using System.Text;

namespace Wayd.Common.Helpers;

public static class StringHelpers
{
    /// <summary>
    /// Joins the words with single spaces, skipping null and whitespace-only ones. Returns an empty string
    /// when nothing is left.
    /// </summary>
    public static string Concat(params string?[] words)
    {
        if (words is null || words.Length == 0)
            return string.Empty;

        var builder = new StringBuilder();

        foreach (var word in words)
        {
            if (!string.IsNullOrWhiteSpace(word))
                builder.Append($"{word} ");
        }

        return builder.ToString().Trim();
    }
}
