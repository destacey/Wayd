using AwesomeAssertions;
using Moq;
using NodaTime;
using NodaTime.Testing;
using Wayd.Common.Application.Identity.Elevation;
using Wayd.Common.Application.Identity.Elevation.Dtos;
using Wayd.Common.Application.Identity.Elevation.Queries;
using Wayd.Common.Application.Models;
using Wayd.Common.Application.Persistence;
using Wayd.Common.Application.Tests.Infrastructure;
using Wayd.Common.Domain.Authorization;
using Wayd.Tests.Shared;
using Wayd.Tests.Shared.Data;

namespace Wayd.Common.Application.Tests.Sut.Identity.Elevation;

public sealed class GetElevationHistoryQueryHandlerTests : IDisposable
{
    private static readonly Instant Now = Instant.FromUtc(2026, 12, 27, 18, 0);
    private static readonly Instant Yesterday = Now - Duration.FromDays(1);
    private static readonly Guid Alex = Guid.NewGuid();
    private static readonly Guid Sam = Guid.NewGuid();

    private readonly FakeWaydDbContext _dbContext = new();
    private readonly ElevationLogEntries _log;
    private readonly GetElevationHistoryQueryHandler _handler;

    public GetElevationHistoryQueryHandlerTests()
    {
        _log = new ElevationLogEntries(_dbContext);
        _dbContext.AddWaydUser(new UserFaker().WithId(Alex.ToString()).WithDisplayName("Alex Adams").Generate());
        _dbContext.AddWaydUser(new UserFaker().WithId(Sam.ToString()).WithDisplayName(" ").WithUserName("sam@acme.example").Generate());
        _handler = new GetElevationHistoryQueryHandler(_dbContext, _dbContext, new TestingDateTimeProvider(new FakeClock(Now)));
    }

    [Fact]
    public async Task Handle_TellsHowEachElevationEnded()
    {
        // Arrange
        var ranOut = _log.Started(Alex, Yesterday, 1, "Ran out", "roadmaps");
        var replaced = _log.Started(Alex, Yesterday + Duration.FromHours(2), 4, "Replaced", "roadmaps");
        var turnedOff = _log.Started(Alex, Yesterday + Duration.FromHours(3), 4, "Turned off", "roadmaps");
        _log.Other(Alex, Yesterday + Duration.FromHours(4));
        _log.Ended(Alex, Yesterday + Duration.FromHours(5), Alex, "roadmaps");
        var revoked = _log.Started(Alex, Yesterday + Duration.FromHours(6), 4, "Revoked", "roadmaps");
        _log.Ended(Alex, Yesterday + Duration.FromHours(7), Sam, "roadmaps");
        var bySystem = _log.Started(Alex, Yesterday + Duration.FromHours(8), 4, "By a sync", "roadmaps");
        _log.Ended(Alex, Yesterday + Duration.FromHours(9), null, "roadmaps");

        // Act
        var history = await History();

        // Assert
        history.TotalCount.Should().Be(5);
        history.Items.Select(e => (e.Id, e.Ending, e.EndsAt, e.EndedBy?.Id)).Should().Equal(
            (bySystem, ElevationEnding.EndedEarly, Yesterday + Duration.FromHours(9), (Guid?)null),
            (revoked, ElevationEnding.EndedEarly, Yesterday + Duration.FromHours(7), Sam),
            (turnedOff, ElevationEnding.EndedEarly, Yesterday + Duration.FromHours(5), Alex),
            (replaced, ElevationEnding.Replaced, Yesterday + Duration.FromHours(3), null),
            (ranOut, ElevationEnding.RanOut, Yesterday + Duration.FromHours(1), null));
    }

    [Fact]
    public async Task Handle_KeepsUsersApart_AndNamesThem()
    {
        // Arrange
        var gone = Guid.NewGuid();
        _log.Started(Alex, Yesterday, 4, "Clean up", "roadmaps");
        _log.Started(Sam, Yesterday + Duration.FromHours(1), 4, "Audit", "timeAway");
        _log.Ended(Sam, Yesterday + Duration.FromHours(2), Alex, "timeAway");
        _log.Started(gone, Yesterday + Duration.FromHours(3), 1, "Left since", "storyMaps");

        // Act
        var history = await History();

        // Assert
        history.Items.Select(e => (e.Person.Name, e.Reason, e.Ending, e.EndedBy?.Name)).Should().Equal(
            (null, "Left since", ElevationEnding.RanOut, null),
            ("", "Audit", ElevationEnding.EndedEarly, "Alex Adams"),
            ("Alex Adams", "Clean up", ElevationEnding.RanOut, null));
    }

    [Fact]
    public async Task Handle_ListsAddedAreasAfterTheFirstOnes_WithWhenTheyWereAdded()
    {
        // Arrange
        var added = Yesterday + Duration.FromMinutes(10);
        _log.Started(Alex, Yesterday, 1, "First", "storyMaps", "timeAway");
        _log.AreasAdded(Alex, added, ["roadmaps"], "roadmaps", "storyMaps", "timeAway");
        _log.Started(Alex, Yesterday + Duration.FromHours(2), 1, "Second", "planningPoker");

        // Act
        var history = await History();

        // Assert
        history.Items[1].Areas.Should().Equal(
            new RecordedElevationAreaDto(ElevationArea.StoryMaps, "Story Maps", null),
            new RecordedElevationAreaDto(ElevationArea.TimeAway, "Time Away", null),
            new RecordedElevationAreaDto(ElevationArea.Roadmaps, "Roadmaps", added));
        history.Items[0].Areas.Should().Equal(new RecordedElevationAreaDto(ElevationArea.PlanningPoker, "Planning Poker", null));
    }

    [Fact]
    public async Task Handle_LeavesOutWhatIsStillOn()
    {
        // Arrange
        _log.Started(Alex, Now - Duration.FromHours(2), 4, "Still on", "roadmaps");
        var endedToday = _log.Started(Sam, Now - Duration.FromHours(3), 4, "Ended", "roadmaps");
        _log.Ended(Sam, Now - Duration.FromHours(1), Sam, "roadmaps");
        var endsNow = _log.Started(Sam, Now - Duration.FromMinutes(60), 1, "Ends this instant", "roadmaps");

        // Act
        var history = await History();

        // Assert
        history.TotalCount.Should().Be(2);
        history.Items.Select(e => e.Id).Should().Equal(endsNow, endedToday);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public async Task Handle_LeavesOutOneSavedSinceTheReadBegan_WheneverItWasStamped(int millisecondsFromNow)
    {
        // Arrange — the first read finds which recent ones have ended, the second the history
        var reads = 0;
        var log = new Mock<IActivityLogDbContext>();
        log.SetupGet(d => d.ActivityLogs).Returns(() =>
        {
            if (++reads == 2)
                _log.Started(Alex, Now + Duration.FromMilliseconds(millisecondsFromNow), 1, "Just now", "roadmaps");
            return _dbContext.ActivityLogs;
        });
        var handler = new GetElevationHistoryQueryHandler(log.Object, _dbContext, new TestingDateTimeProvider(new FakeClock(Now)));

        // Act
        var history = await handler.Handle(new(new PageRequest()), TestContext.Current.CancellationToken);

        // Assert
        reads.Should().BeGreaterThanOrEqualTo(2);
        history.TotalCount.Should().Be(0);
        history.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_ReadsWhatIsStored_ForEveryArea_AndADurationNoLongerOffered()
    {
        // Arrange — written out, not serialized: entries like this one are in databases already.
        var id = _log.StartedWithPayload(Alex, Yesterday, """
            {"userId":"u","areas":["roadmaps","storyMaps","planningPoker","demandManagement","timeAway"],"reason":"Old","endsAt":"2026-12-27T06:00:00Z"}
            """);
        _log.Ended(Alex, Yesterday + Duration.FromHours(11), Alex, "roadmaps");

        // Act
        var elevation = (await History()).Items.Should().ContainSingle().Subject;

        // Assert
        elevation.Id.Should().Be(id);
        elevation.Areas.Select(a => a.Code).Should().Equal(Enum.GetValues<ElevationArea>());
        (elevation.Ending, elevation.EndsAt).Should().Be((ElevationEnding.EndedEarly, Yesterday + Duration.FromHours(11)));
    }

    [Fact]
    public void Longest_CoversEveryDurationOffered()
    {
        // Assert
        Enum.GetValues<ElevationDuration>().Should().OnlyContain(d => Duration.FromHours((int)d) <= ElevationLog.Longest);
    }

    [Fact]
    public async Task Handle_KeepsOneOrder_ForThoseStartedAtOnce()
    {
        // Arrange — the higher id first, so an order left to the store would show
        var entries = new[] { _log.Started(Alex, Yesterday, 1, "First", "roadmaps"), _log.Started(Sam, Yesterday, 1, "Second", "roadmaps") };
        var stored = _dbContext.ActivityLogs.OrderByDescending(e => e.Id).ToList();
        _dbContext.ActivityLogs.RemoveRange(stored);
        _dbContext.ActivityLogs.AddRange(stored);

        // Act
        var history = await History();

        // Assert
        history.Items.Select(e => e.Id).Should().Equal(entries);
    }

    [Fact]
    public async Task Handle_FiltersByPerson_AndByWhenItStarted()
    {
        // Arrange
        var first = _log.Started(Alex, Yesterday, 1, "At the start", "roadmaps");
        var second = _log.Started(Sam, Yesterday + Duration.FromHours(2), 1, "Between", "roadmaps");
        var third = _log.Started(Alex, Yesterday + Duration.FromHours(4), 1, "At the end", "roadmaps");

        // Act
        var ofAlex = await History(new(new PageRequest(), Filter: $"person={Alex}"));
        var inRange = await History(new(new PageRequest(), Filter: $"(startedAt>={Yesterday},startedAt<{Yesterday + Duration.FromHours(4)})"));

        // Assert
        ofAlex.Items.Select(e => e.Id).Should().Equal(third, first);
        inRange.Items.Select(e => e.Id).Should().Equal(second, first);
    }

    [Theory]
    [InlineData("startedAt asc", "Zoe first", "Alex", "Zoe second")]
    [InlineData("person asc,startedAt desc", "Alex", "Zoe second", "Zoe first")]
    [InlineData("person desc,startedAt asc", "Zoe first", "Zoe second", "Alex")]
    public async Task Handle_SortsByWhenItStarted_AndByName(string sort, params string[] reasons)
    {
        // Arrange — named so that neither ids nor when they started give the order of their names
        var zoe = new Guid(1, 0, 0, new byte[8]);
        _dbContext.AddWaydUser(new UserFaker().WithId(zoe.ToString()).WithDisplayName("Zoe").Generate());
        _log.Started(zoe, Yesterday, 1, "Zoe first", "roadmaps");
        _log.Started(Alex, Yesterday + Duration.FromHours(2), 1, "Alex", "roadmaps");
        _log.Started(zoe, Yesterday + Duration.FromHours(4), 1, "Zoe second", "roadmaps");

        // Act
        var history = await History(new(new PageRequest(), Sort: sort));

        // Assert
        history.Items.Select(e => e.Reason).Should().Equal(reasons);
    }

    [Fact]
    public async Task Handle_SortsThoseWithoutAName_AfterEveryName()
    {
        // Arrange
        var zoe = Guid.NewGuid();
        _dbContext.AddWaydUser(new UserFaker().WithId(zoe.ToString()).WithDisplayName(" Zoe").Generate());
        _log.Started(Sam, Yesterday, 1, "Unnamed", "roadmaps");
        _log.Started(Guid.NewGuid(), Yesterday, 1, "Deleted", "roadmaps");
        _log.Started(zoe, Yesterday, 1, "Zoe", "roadmaps");
        _log.Started(Alex, Yesterday, 1, "Alex", "roadmaps");

        // Act
        var history = await History(new(new PageRequest(), Sort: "person asc"));

        // Assert
        history.Items.Select(e => e.Reason).Should().Equal("Alex", "Zoe", "Deleted", "Unnamed");
    }

    [Fact]
    public async Task Handle_FiltersByAnArea_FromTheStartOrAddedLater_ButNotByTheReason()
    {
        // Arrange
        var second = _log.Started(Alex, Yesterday, 1, "Listed second", "roadmaps", "timeAway");
        _log.Started(Alex, Yesterday + Duration.FromHours(2), 1, "Before the one it was added to", "roadmaps");
        var addedTo = _log.Started(Alex, Yesterday + Duration.FromHours(4), 1, "Added later", "roadmaps");
        _log.AreasAdded(Alex, Yesterday + Duration.FromMinutes(270), ["timeAway"], "roadmaps", "timeAway");
        _log.Started(Alex, Yesterday + Duration.FromHours(6), 1, "timeAway", "roadmaps");
        _log.Started(Sam, Yesterday + Duration.FromHours(4), 1, "Someone else's", "roadmaps");

        // Act
        var history = await History(new(new PageRequest(), Area: ElevationArea.TimeAway));

        // Assert
        history.TotalCount.Should().Be(2);
        history.Items.Select(e => e.Id).Should().Equal(addedTo, second);
    }

    [Fact]
    public async Task Handle_Pages_WithoutLosingHowAnElevationOnAnotherPageEndedThisOne()
    {
        // Arrange
        _log.Started(Alex, Yesterday, 4, "Older", "roadmaps");
        _log.Started(Alex, Yesterday + Duration.FromHours(1), 1, "Newer", "roadmaps");

        // Act
        var history = await History(new(new PageRequest(2, 1)));

        // Assert
        history.TotalCount.Should().Be(2);
        history.Items.Should().ContainSingle().Which.Ending.Should().Be(ElevationEnding.Replaced);
    }

    [Theory]
    [InlineData(ElevationArea.TimeAway, true)]
    [InlineData((ElevationArea)99, false)]
    public void Validator_AcceptsOnlyAKnownArea(ElevationArea area, bool valid)
    {
        // Act
        var result = new GetElevationHistoryQueryValidator().Validate(new GetElevationHistoryQuery(new PageRequest(), Area: area));

        // Assert
        result.IsValid.Should().Be(valid);
    }

    [Theory]
    [InlineData("startedAt>=2026-12-01T00:00:00Z", "person asc", true)]
    [InlineData("person=Alex", null, false)]
    [InlineData("reason=*roadmap", null, false)]
    [InlineData(null, "endsAt desc", false)]
    public void Validator_RefusesAFieldOrValueTheHistoryCannotTake(string? filter, string? sort, bool valid)
    {
        // Act
        var result = new GetElevationHistoryQueryValidator().Validate(new GetElevationHistoryQuery(new PageRequest(), Filter: filter, Sort: sort));

        // Assert
        result.IsValid.Should().Be(valid);
    }

    private async Task<PagedResponse<RecordedElevationDto>> History(GetElevationHistoryQuery? query = null) =>
        await _handler.Handle(query ?? new(new PageRequest()), TestContext.Current.CancellationToken);

    public void Dispose() => _dbContext.Dispose();
}
