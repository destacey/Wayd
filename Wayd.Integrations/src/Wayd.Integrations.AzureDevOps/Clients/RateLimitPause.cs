using System.Globalization;

namespace Wayd.Integrations.AzureDevOps.Clients;

/// <summary>
/// How long to wait before the next request, read from the rate-limit headers Azure DevOps sends on a
/// successful response as an identity nears its limit (200 units of load in any sliding five minutes).
/// Past the limit Azure DevOps first slows each request, by up to 30 seconds, and then refuses them;
/// pausing before that keeps a long read, such as a full history backfill, from reaching either.
/// </summary>
/// <remarks>
/// A refused request (429) carries its own <c>Retry-After</c>, which the HTTP client's resilience
/// pipeline honours. This covers the successful responses that pipeline does not look at.
/// See https://learn.microsoft.com/azure/devops/integrate/concepts/rate-limits.
/// </remarks>
internal static class RateLimitPause
{
    /// <summary>The share of the limit left below which the next request waits.</summary>
    internal const double LowRemainingShare = 0.1;

    /// <summary>The longest a request waits for its remaining allowance to recover.</summary>
    internal static readonly TimeSpan MaxRecoveryPause = TimeSpan.FromSeconds(60);

    /// <summary>
    /// The longest a request waits on a <c>Retry-After</c>: the length of Azure DevOps's window, after
    /// which all tracked usage has expired.
    /// </summary>
    internal static readonly TimeSpan MaxRetryAfterPause = TimeSpan.FromMinutes(5);

    /// <summary>
    /// The wait before the next request: what <c>Retry-After</c> asks for; otherwise, when less than a
    /// tenth of the limit remains, the time for usage to fall back to a tenth, assuming it falls evenly
    /// until <c>X-RateLimit-Reset</c>; otherwise none.
    /// </summary>
    /// <param name="header">Reads a response header's value by name, or null when it is absent.</param>
    /// <param name="now">The current time, to compare with <c>X-RateLimit-Reset</c>.</param>
    public static TimeSpan After(Func<string, string?> header, DateTimeOffset now)
    {
        var retryAfter = ParseRetryAfter(header("Retry-After"), now);
        if (retryAfter is { } wait)
            return wait <= TimeSpan.Zero ? TimeSpan.Zero : Min(wait, MaxRetryAfterPause);

        if (!TryParseDouble(header("X-RateLimit-Limit"), out var limit) || limit <= 0
            || !TryParseDouble(header("X-RateLimit-Remaining"), out var remaining))
            return TimeSpan.Zero;

        var floor = limit * LowRemainingShare;
        if (remaining >= floor)
            return TimeSpan.Zero;

        var secondsToReset = TryParseDouble(header("X-RateLimit-Reset"), out var reset)
            ? reset - now.ToUnixTimeSeconds()
            : MaxRetryAfterPause.TotalSeconds;
        if (secondsToReset <= 0)
            return TimeSpan.Zero;

        var used = limit - remaining;
        var seconds = (floor - remaining) * secondsToReset / used;
        return Min(TimeSpan.FromSeconds(seconds), MaxRecoveryPause);
    }

    private static TimeSpan? ParseRetryAfter(string? value, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        if (TryParseDouble(value, out var seconds))
            return TimeSpan.FromSeconds(seconds);
        if (DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date))
            return date - now;
        return null;
    }

    private static bool TryParseDouble(string? value, out double result) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out result);

    private static TimeSpan Min(TimeSpan a, TimeSpan b) => a < b ? a : b;
}
