using AwesomeAssertions;
using NodaTime;
using NodaTime.Testing;
using Wayd.AppIntegration.Domain.Models;
using Wayd.Common.Domain.Enums.AppIntegrations;
using Wayd.Tests.Shared;

namespace Wayd.AppIntegration.Domain.Tests.Sut.Models;

public class SyncRunTests
{
    private readonly TestingDateTimeProvider _clock = new(new FakeClock(Instant.FromUtc(2026, 12, 13, 9, 0)));

    [Fact]
    public void MarkInterrupted_RecordsTheDetectionTimeAndCountsTheFailure()
    {
        // Arrange
        var run = SyncRun.Start(Guid.NewGuid(), Connector.Entra, SyncType.Full, SyncTriggerSource.Scheduled, _clock.Now);
        run.RecordError();
        _clock.Advance(Duration.FromHours(1));

        // Act
        var result = run.MarkInterrupted(_clock.Now);

        // Assert
        result.IsSuccess.Should().BeTrue();
        run.Status.Should().Be(SyncRunStatus.Failed);
        run.FinishedAt.Should().Be(_clock.Now);
        run.ErrorMessage.Should().Contain("interrupted");
        run.ErrorsCount.Should().Be(2);
    }

    [Fact]
    public void MarkInterrupted_RejectsACancelledRunWithoutChangingIt()
    {
        // Arrange
        var run = SyncRun.Start(Guid.NewGuid(), Connector.Entra, SyncType.Full, SyncTriggerSource.Scheduled, _clock.Now);
        var cancelledAt = _clock.Now;
        run.MarkCancelled(cancelledAt);
        _clock.Advance(Duration.FromHours(1));

        // Act
        var result = run.MarkInterrupted(_clock.Now);

        // Assert
        result.IsFailure.Should().BeTrue();
        run.Status.Should().Be(SyncRunStatus.Cancelled);
        run.FinishedAt.Should().Be(cancelledAt);
        run.ErrorMessage.Should().BeNull();
        run.ErrorsCount.Should().Be(0);
    }
}
