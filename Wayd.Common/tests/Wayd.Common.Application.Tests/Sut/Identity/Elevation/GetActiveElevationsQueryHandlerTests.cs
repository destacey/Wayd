using AwesomeAssertions;
using NodaTime;
using NodaTime.Testing;
using Wayd.Common.Application.Identity.Elevation.Queries;
using Wayd.Common.Application.Tests.Infrastructure;
using Wayd.Common.Domain.Authorization;
using Wayd.Tests.Shared;

namespace Wayd.Common.Application.Tests.Sut.Identity.Elevation;

public sealed class GetActiveElevationsQueryHandlerTests : IDisposable
{
    private static readonly Instant Now = Instant.FromUtc(2026, 12, 27, 18, 0);

    private readonly FakeWaydDbContext _dbContext = new();
    private readonly ElevationLogEntries _log;
    private readonly GetActiveElevationsQueryHandler _handler;

    public GetActiveElevationsQueryHandlerTests()
    {
        _log = new ElevationLogEntries(_dbContext);
        _handler = new GetActiveElevationsQueryHandler(_dbContext, _dbContext, new TestingDateTimeProvider(new FakeClock(Now)));
    }

    [Fact]
    public async Task Handle_ListsWhatIsOnNow_TheFirstToEndFirst()
    {
        // Arrange
        var longest = _log.Started(Guid.NewGuid(), Now - Duration.FromHours(7), 8, "Nearly over", "roadmaps");
        var newest = Guid.NewGuid();
        var added = Now - Duration.FromMinutes(5);
        var latest = _log.Started(newest, Now - Duration.FromHours(1), 4, "Just begun", "roadmaps");
        _log.AreasAdded(newest, added, ["timeAway"], "roadmaps", "timeAway");

        // Act
        var active = await _handler.Handle(new GetActiveElevationsQuery(), TestContext.Current.CancellationToken);

        // Assert
        active.Select(e => (e.Id, e.EndsAt, e.Ending)).Should().Equal(
            (longest, Now + Duration.FromHours(1), null),
            (latest, Now + Duration.FromHours(3), null));
        active[1].Areas.Select(a => (a.Code, a.AddedAt)).Should().Equal((ElevationArea.Roadmaps, null), (ElevationArea.TimeAway, added));
    }

    [Fact]
    public async Task Handle_LeavesOutWhatHasEnded()
    {
        // Arrange
        var turnedOff = Guid.NewGuid();
        _log.Started(turnedOff, Now - Duration.FromHours(1), 4, "Turned off", "roadmaps");
        _log.Ended(turnedOff, Now - Duration.FromMinutes(1), turnedOff, "roadmaps");
        _log.Started(Guid.NewGuid(), Now - Duration.FromHours(1), 1, "Ends this instant", "roadmaps");
        var again = Guid.NewGuid();
        _log.Started(again, Now - Duration.FromHours(2), 4, "Replaced", "roadmaps");
        var current = _log.Started(again, Now - Duration.FromHours(1), 4, "Its replacement", "roadmaps");

        // Act
        var active = await _handler.Handle(new GetActiveElevationsQuery(), TestContext.Current.CancellationToken);

        // Assert
        active.Select(e => e.Id).Should().Equal(current);
    }

    public void Dispose() => _dbContext.Dispose();
}
