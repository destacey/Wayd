using AwesomeAssertions;
using NodaTime;
using Wayd.Common.Application.Identity.Elevation.Dtos;
using Wayd.Common.Application.Identity.Elevation.Queries;
using Wayd.Common.Application.Tests.Infrastructure;
using Wayd.Common.Domain.Authorization;
using Wayd.Tests.Shared.Data;

namespace Wayd.Common.Application.Tests.Sut.Identity.Elevation;

public sealed class GetElevationHistoryFiltersQueryHandlerTests : IDisposable
{
    private readonly FakeWaydDbContext _dbContext = new();

    [Fact]
    public async Task Handle_NamesEveryoneWhoEverElevatedOnce_AndEveryArea()
    {
        // Arrange
        var at = Instant.FromUtc(2026, 12, 1, 9, 0);
        var (zoe, adam, gone, never) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        foreach (var (id, name) in new[] { (zoe, "Zoe"), (adam, "adam"), (never, "Never Elevated") })
            _dbContext.AddWaydUser(new UserFaker().WithId(id.ToString()).WithDisplayName(name).Generate());
        var log = new ElevationLogEntries(_dbContext);
        log.Started(zoe, at, 1, "Once", "roadmaps");
        log.Started(zoe, at + Duration.FromHours(2), 1, "Twice", "roadmaps");
        log.Started(gone, at, 1, "Left since", "roadmaps");
        log.Started(adam, at, 1, "Once", "roadmaps");
        log.Other(never, at);

        // Act
        var filters = await new GetElevationHistoryFiltersQueryHandler(_dbContext, _dbContext)
            .Handle(new GetElevationHistoryFiltersQuery(), TestContext.Current.CancellationToken);

        // Assert
        filters.People.Should().Equal(
            new ElevationPersonDto(adam, "adam"), new ElevationPersonDto(zoe, "Zoe"), new ElevationPersonDto(gone, null));
        filters.Areas.Select(a => a.Code).Should().Equal(Enum.GetValues<ElevationArea>());
        filters.Areas.Should().Contain(new ElevationFilterAreaDto(ElevationArea.TimeAway, "Time Away"));
    }

    [Fact]
    public async Task Handle_OrdersPeopleOfOneNameById_AndThoseWithoutANameLast()
    {
        // Arrange — the higher id first, so an order left to the store would show
        var at = Instant.FromUtc(2026, 12, 1, 9, 0);
        var (low, high, unnamed) = (new Guid(1, 0, 0, new byte[8]), new Guid(2, 0, 0, new byte[8]), Guid.NewGuid());
        var log = new ElevationLogEntries(_dbContext);
        foreach (var (id, name) in new[] { (unnamed, " "), (high, "Alex"), (low, "Alex") })
        {
            _dbContext.AddWaydUser(new UserFaker().WithId(id.ToString()).WithDisplayName(name).Generate());
            log.Started(id, at, 1, "Once", "roadmaps");
        }

        // Act
        var filters = await new GetElevationHistoryFiltersQueryHandler(_dbContext, _dbContext)
            .Handle(new GetElevationHistoryFiltersQuery(), TestContext.Current.CancellationToken);

        // Assert
        filters.People.Should().Equal(
            new ElevationPersonDto(low, "Alex"), new ElevationPersonDto(high, "Alex"), new ElevationPersonDto(unnamed, ""));
    }

    public void Dispose() => _dbContext.Dispose();
}
