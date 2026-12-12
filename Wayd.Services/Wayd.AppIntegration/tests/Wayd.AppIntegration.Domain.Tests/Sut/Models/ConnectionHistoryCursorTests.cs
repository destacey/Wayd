using AwesomeAssertions;
using NodaTime;
using Wayd.AppIntegration.Domain.Models;

namespace Wayd.AppIntegration.Domain.Tests.Sut.Models;

public class ConnectionHistoryCursorTests
{
    private static readonly Instant _now = Instant.FromUtc(2026, 12, 11, 9, 0);

    [Fact]
    public void Create_CoversNoWorkspace()
    {
        // Arrange
        var connectionId = Guid.NewGuid();

        // Act
        var cursor = ConnectionHistoryCursor.Create(connectionId, "s1", _now);

        // Assert
        cursor.ConnectionId.Should().Be(connectionId);
        cursor.Watermark.Should().Be("s1");
        cursor.CoveredWorkspaceIds.Should().BeEmpty();
    }

    [Fact]
    public void Cover_AddsEachWorkspaceOnce()
    {
        // Arrange
        var cursor = ConnectionHistoryCursor.Create(Guid.NewGuid(), "s1", _now);
        var (a, b) = (Guid.NewGuid(), Guid.NewGuid());

        // Act
        cursor.Cover([a, b]);
        cursor.Cover([a]);

        // Assert
        cursor.CoveredWorkspaceIds.Should().Equal(a, b);
        cursor.Covers(a).Should().BeTrue();
    }

    [Fact]
    public void Uncover_RemovesOnlyTheWorkspacesNamed()
    {
        // Arrange
        var cursor = ConnectionHistoryCursor.Create(Guid.NewGuid(), "s1", _now);
        var (a, b) = (Guid.NewGuid(), Guid.NewGuid());
        cursor.Cover([a, b]);

        // Act
        cursor.Uncover([a, Guid.NewGuid()]);

        // Assert
        cursor.CoveredWorkspaceIds.Should().Equal(b);
        cursor.Covers(a).Should().BeFalse();
    }

    [Fact]
    public void Advance_MovesTheWatermarkAndKeepsTheCoverage()
    {
        // Arrange
        var cursor = ConnectionHistoryCursor.Create(Guid.NewGuid(), "s1", _now);
        var a = Guid.NewGuid();
        cursor.Cover([a]);

        // Act
        cursor.Advance("s2", _now.Plus(Duration.FromMinutes(1)));

        // Assert
        cursor.Watermark.Should().Be("s2");
        cursor.UpdatedOn.Should().Be(_now.Plus(Duration.FromMinutes(1)));
        cursor.CoveredWorkspaceIds.Should().Equal(a);
    }
}
