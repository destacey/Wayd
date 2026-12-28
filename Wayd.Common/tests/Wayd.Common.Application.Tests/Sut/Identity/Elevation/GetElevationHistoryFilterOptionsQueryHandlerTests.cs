using AwesomeAssertions;
using NodaTime;
using NodaTime.Testing;
using Wayd.Common.Application.Identity.Elevation.Queries;
using Wayd.Common.Application.Models;
using Wayd.Common.Application.Tests.Infrastructure;
using Wayd.Tests.Shared;
using Wayd.Tests.Shared.Data;

namespace Wayd.Common.Application.Tests.Sut.Identity.Elevation;

public sealed class GetElevationHistoryFilterOptionsQueryHandlerTests : IDisposable
{
    private static readonly Instant Now = Instant.FromUtc(2026, 12, 27, 18, 0);
    private static readonly Instant LastWeek = Now - Duration.FromDays(7);

    private readonly FakeWaydDbContext _dbContext = new();
    private readonly ElevationLogEntries _log;

    public GetElevationHistoryFilterOptionsQueryHandlerTests()
    {
        _log = new ElevationLogEntries(_dbContext);
    }

    [Fact]
    public async Task Handle_NamesEveryoneInTheHistoryOnce_ThoseWithoutANameLast()
    {
        // Arrange
        var (gone, unnamed) = (Guid.NewGuid(), User(" "));
        var (zoe, adam) = (User("Zoe"), User(" Adam "));
        foreach (var person in new[] { gone, unnamed, zoe, adam })
            _log.Started(person, LastWeek, 1, "Once", "roadmaps");
        _log.Started(zoe, LastWeek + Duration.FromHours(2), 1, "Twice", "roadmaps");

        // Act
        var options = await Options();

        // Assert
        options.Options.Select(o => (o.Value, o.Label)).Should().Equal(
            (adam.ToString(), "Adam"), (zoe.ToString(), "Zoe"), (gone.ToString(), "Deleted user"), (unnamed.ToString(), "Unnamed user"));
        options.HasMore.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_LeavesOutAnyoneNotInTheHistory()
    {
        // Arrange
        var (ended, stillOn, never) = (User("Ended"), User("Still On"), User("Never Elevated"));
        _log.Started(ended, LastWeek, 1, "Once", "roadmaps");
        _log.Started(stillOn, Now - Duration.FromMinutes(5), 1, "On now", "roadmaps");
        _log.Other(never, LastWeek);

        // Act
        var options = await Options();

        // Assert
        options.Options.Select(o => o.Value).Should().Equal(ended.ToString());
    }

    [Fact]
    public async Task Handle_KeepsTheNamesSearchedFor()
    {
        // Arrange
        var alex = User("Alex Adams");
        foreach (var person in new[] { alex, User("Sam Smith") })
            _log.Started(person, LastWeek, 1, "Once", "roadmaps");

        // Act
        var options = await Options("Adams");

        // Assert
        options.Options.Select(o => o.Value).Should().Equal(alex.ToString());
    }

    [Theory]
    [InlineData("person", true)]
    [InlineData("startedAt", false)]
    [InlineData(null, false)]
    public void Validator_AcceptsOnlyAFieldWhoseValuesAreListed(string? field, bool valid)
    {
        // Act
        var result = new GetElevationHistoryFilterOptionsQueryValidator().Validate(new GetElevationHistoryFilterOptionsQuery(field));

        // Assert
        result.IsValid.Should().Be(valid);
    }

    private Guid User(string name)
    {
        var id = Guid.NewGuid();
        _dbContext.AddWaydUser(new UserFaker().WithId(id.ToString()).WithDisplayName(name).Generate());
        return id;
    }

    private Task<ListFilterOptionsDto> Options(string? search = null) =>
        new GetElevationHistoryFilterOptionsQueryHandler(_dbContext, _dbContext, new TestingDateTimeProvider(new FakeClock(Now)))
            .Handle(new GetElevationHistoryFilterOptionsQuery("person", search), TestContext.Current.CancellationToken);

    public void Dispose() => _dbContext.Dispose();
}
