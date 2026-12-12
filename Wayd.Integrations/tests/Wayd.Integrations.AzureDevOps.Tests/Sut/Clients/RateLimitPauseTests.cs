using System.Globalization;
using Wayd.Integrations.AzureDevOps.Clients;

namespace Wayd.Integrations.AzureDevOps.Tests.Sut.Clients;

public class RateLimitPauseTests
{
    private static readonly DateTimeOffset _now = new(2026, 12, 11, 15, 0, 0, TimeSpan.Zero);

    [Fact]
    public void After_WithNoRateLimitHeaders_IsZero()
    {
        // Arrange
        var headers = Headers();

        // Act
        var pause = RateLimitPause.After(headers, _now);

        // Assert
        pause.Should().Be(TimeSpan.Zero);
    }

    [Fact]
    public void After_WithRetryAfterInSeconds_IsThatLong()
    {
        // Arrange
        var headers = Headers(("Retry-After", "12"));

        // Act
        var pause = RateLimitPause.After(headers, _now);

        // Assert
        pause.Should().Be(TimeSpan.FromSeconds(12));
    }

    [Fact]
    public void After_WithRetryAfterAsADate_IsTheTimeUntilThen()
    {
        // Arrange
        var headers = Headers(("Retry-After", _now.AddSeconds(30).ToString("R", CultureInfo.InvariantCulture)));

        // Act
        var pause = RateLimitPause.After(headers, _now);

        // Assert
        pause.Should().Be(TimeSpan.FromSeconds(30));
    }

    [Fact]
    public void After_WithRetryAfterBeyondTheWindow_IsCappedAtTheWindow()
    {
        // Arrange
        var headers = Headers(("Retry-After", "3600"));

        // Act
        var pause = RateLimitPause.After(headers, _now);

        // Assert
        pause.Should().Be(RateLimitPause.MaxRetryAfterPause);
    }

    [Fact]
    public void After_WithRetryAfter_TakesItOverTheRemainingAllowance()
    {
        // Arrange
        var headers = Headers(("Retry-After", "5"), ("X-RateLimit-Limit", "200"), ("X-RateLimit-Remaining", "0"), ("X-RateLimit-Reset", Reset(300)));

        // Act
        var pause = RateLimitPause.After(headers, _now);

        // Assert
        pause.Should().Be(TimeSpan.FromSeconds(5));
    }

    [Theory]
    [InlineData("20")]
    [InlineData("66")]
    public void After_WithATenthOfTheLimitOrMoreRemaining_IsZero(string remaining)
    {
        // Arrange
        var headers = Headers(("X-RateLimit-Limit", "200"), ("X-RateLimit-Remaining", remaining), ("X-RateLimit-Reset", Reset(300)));

        // Act
        var pause = RateLimitPause.After(headers, _now);

        // Assert
        pause.Should().Be(TimeSpan.Zero);
    }

    [Fact]
    public void After_WithLittleRemaining_IsTheTimeForUsageToFallBackToATenth()
    {
        // Arrange - 193 used, clearing evenly over 300s: 13 more must clear to leave 20
        var headers = Headers(("X-RateLimit-Limit", "200"), ("X-RateLimit-Remaining", "7"), ("X-RateLimit-Reset", Reset(300)));

        // Act
        var pause = RateLimitPause.After(headers, _now);

        // Assert
        pause.TotalSeconds.Should().BeApproximately(13 * 300 / 193.0, 0.001);
    }

    [Fact]
    public void After_WithNothingRemainingAndALongReset_IsCapped()
    {
        // Arrange
        var headers = Headers(("X-RateLimit-Limit", "200"), ("X-RateLimit-Remaining", "0"), ("X-RateLimit-Reset", Reset(3000)));

        // Act
        var pause = RateLimitPause.After(headers, _now);

        // Assert
        pause.Should().Be(RateLimitPause.MaxRecoveryPause);
    }

    [Fact]
    public void After_WithLittleRemainingAndNoReset_AssumesAFullWindow()
    {
        // Arrange
        var headers = Headers(("X-RateLimit-Limit", "200"), ("X-RateLimit-Remaining", "10"));

        // Act
        var pause = RateLimitPause.After(headers, _now);

        // Assert
        pause.TotalSeconds.Should().BeApproximately(10 * 300 / 190.0, 0.001);
    }

    [Fact]
    public void After_WithAResetAlreadyPast_IsZero()
    {
        // Arrange
        var headers = Headers(("X-RateLimit-Limit", "200"), ("X-RateLimit-Remaining", "0"), ("X-RateLimit-Reset", Reset(-10)));

        // Act
        var pause = RateLimitPause.After(headers, _now);

        // Assert
        pause.Should().Be(TimeSpan.Zero);
    }

    [Fact]
    public void After_WithAnUnreadableLimit_IsZero()
    {
        // Arrange
        var headers = Headers(("X-RateLimit-Limit", "lots"), ("X-RateLimit-Remaining", "0"));

        // Act
        var pause = RateLimitPause.After(headers, _now);

        // Assert
        pause.Should().Be(TimeSpan.Zero);
    }

    [Fact]
    public void After_WithRetryAfterOfZero_FallsBackToTheRemainingAllowance()
    {
        // Arrange - 190 used, clearing evenly over 300s: 10 more must clear to leave 20
        var headers = Headers(("Retry-After", "0"), ("X-RateLimit-Limit", "200"), ("X-RateLimit-Remaining", "10"), ("X-RateLimit-Reset", Reset(300)));

        // Act
        var pause = RateLimitPause.After(headers, _now);

        // Assert
        pause.TotalSeconds.Should().BeApproximately(10 * 300 / 190.0, 0.001);
    }

    [Fact]
    public void After_WithRetryAfterTooLargeForATimeSpan_IsCappedAtTheWindow()
    {
        // Arrange
        var headers = Headers(("Retry-After", "99999999999999999"));

        // Act
        var pause = RateLimitPause.After(headers, _now);

        // Assert
        pause.Should().Be(RateLimitPause.MaxRetryAfterPause);
    }

    [Theory]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    public void After_WithANonFiniteLimit_IsZero(string limit)
    {
        // Arrange
        var headers = Headers(("X-RateLimit-Limit", limit), ("X-RateLimit-Remaining", "0"), ("X-RateLimit-Reset", Reset(300)));

        // Act
        var pause = RateLimitPause.After(headers, _now);

        // Assert
        pause.Should().Be(TimeSpan.Zero);
    }

    private static string Reset(int secondsFromNow) =>
        (_now.ToUnixTimeSeconds() + secondsFromNow).ToString(CultureInfo.InvariantCulture);

    private static Func<string, string?> Headers(params (string Name, string Value)[] headers) =>
        name => headers.FirstOrDefault(h => string.Equals(h.Name, name, StringComparison.OrdinalIgnoreCase)).Value;
}
