using AwesomeAssertions;
using NodaTime;
using Wayd.Common.Application.Activities;
using Wayd.Common.Application.Activities.Dtos;
using Wayd.Common.Application.Identity.Users;
using Wayd.Common.Application.Identity.Users.Queries;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Models;
using Wayd.Common.Application.Tests.Infrastructure;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.Identity;
using Wayd.Tests.Shared.Data;

namespace Wayd.Common.Application.Tests.Sut.Identity.Users;

public sealed class GetUserActivitiesQueryHandlerTests : IDisposable
{
    private static readonly string UserId = Guid.NewGuid().ToString();

    private readonly FakeWaydDbContext _dbContext = new();
    private readonly Mock<IUserService> _userService = new();
    private readonly Mock<IActivityLogReader> _activityLogReader = new();
    private readonly Mock<ICurrentUser> _currentUser = new();
    private readonly Mock<ICurrentPrincipal> _currentPrincipal = new();
    private readonly GetUserActivitiesQueryHandler _handler;

    public GetUserActivitiesQueryHandlerTests()
    {
        _userService
            .Setup(s => s.GetAsync(UserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserDetailsDto { Id = UserId, LoginProvider = "Wayd" });

        _currentUser.Setup(u => u.GetUserId()).Returns(Guid.NewGuid().ToString());
        _currentPrincipal
            .Setup(p => p.HoldsPermission("Permissions.AccessElevations.View", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        _handler = new GetUserActivitiesQueryHandler(
            _dbContext, _userService.Object, _activityLogReader.Object, _currentUser.Object, _currentPrincipal.Object);
    }

    [Fact]
    public async Task Handle_ReturnsNull_WhenUserDoesNotExist()
    {
        // Act
        var result = await _handler.Handle(
            new GetUserActivitiesQuery(Guid.NewGuid().ToString(), new PageRequest()),
            TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeNull();
        _activityLogReader.Verify(r => r.Read(It.IsAny<Guid>(), It.IsAny<string?>(), It.IsAny<PageRequest?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_ReturnsNull_WhenIdIsNotAGuid()
    {
        // Act
        var result = await _handler.Handle(new GetUserActivitiesQuery("not-a-guid", new PageRequest()), TestContext.Current.CancellationToken);

        // Assert
        result.Value.Should().BeNull();
    }

    [Fact]
    public async Task Handle_ReadsTheUsersActivity()
    {
        // Arrange
        var expected = new PagedResponse<ActivityLogDto>([Activity(Guid.Parse(UserId), "ApplicationUser", isRelated: false)], 1, 1, 50);
        _activityLogReader
            .Setup(r => r.Read(Guid.Parse(UserId), "ApplicationUser", new PageRequest(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        // Act
        var result = await _handler.Handle(new GetUserActivitiesQuery(UserId, new PageRequest()), TestContext.Current.CancellationToken);

        // Assert
        result.Value.Should().BeEquivalentTo(expected);
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    public async Task Handle_ShowsElevations_OnlyToTheUserAndWhoeverMaySeeThem(bool ownAccount, bool holdsPermission, bool shown)
    {
        // Arrange
        if (ownAccount)
            _currentUser.Setup(u => u.GetUserId()).Returns(UserId);
        _currentPrincipal
            .Setup(p => p.HoldsPermission("Permissions.AccessElevations.View", It.IsAny<CancellationToken>()))
            .ReturnsAsync(holdsPermission);
        var everything = new PagedResponse<ActivityLogDto>([], 2, 1, 50);
        var withoutElevations = new PagedResponse<ActivityLogDto>([], 1, 1, 50);
        _activityLogReader
            .Setup(r => r.Read(Guid.Parse(UserId), "ApplicationUser", new PageRequest(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(everything);
        _activityLogReader
            .Setup(r => r.ReadWithoutEventTypes(
                Guid.Parse(UserId), "ApplicationUser", GetUserActivitiesQueryHandler.ElevationEventTypes, new PageRequest(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(withoutElevations);

        // Act
        var result = await _handler.Handle(new GetUserActivitiesQuery(UserId, new PageRequest()), TestContext.Current.CancellationToken);

        // Assert
        result.Value.Should().Be(shown ? everything : withoutElevations);
    }

    [Fact]
    public void ElevationEventTypes_NamesEveryElevationEvent()
    {
        // Arrange
        var events = typeof(ApplicationUserElevationStartedEvent).Assembly.GetTypes()
            .Where(t => typeof(IEvent).IsAssignableFrom(t) && !t.IsAbstract && t.Name.Contains("Elevation"))
            .Select(t => t.Name);

        // Act / Assert
        GetUserActivitiesQueryHandler.ElevationEventTypes.Should().BeEquivalentTo(events);
    }

    [Fact]
    public async Task Handle_NamesTheTokenARelatedEntryWasRaisedOn()
    {
        // Arrange
        var token = new PersonalAccessTokenFaker().WithUserId(UserId).WithName("Build agent").Generate();
        _dbContext.PersonalAccessTokens.Add(token);

        var fromToken = Activity(token.Id, "PersonalAccessToken", isRelated: true);
        var fromDeletedToken = Activity(Guid.NewGuid(), "PersonalAccessToken", isRelated: true);
        _activityLogReader
            .Setup(r => r.Read(Guid.Parse(UserId), "ApplicationUser", new PageRequest(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PagedResponse<ActivityLogDto>([fromToken, fromDeletedToken], 2, 1, 50));

        // Act
        var result = await _handler.Handle(new GetUserActivitiesQuery(UserId, new PageRequest()), TestContext.Current.CancellationToken);

        // Assert
        var items = result.Value!.Items;
        items.Single(i => i.Id == fromToken.Id).RaisedOn!.Name.Should().Be("Build agent");
        items.Single(i => i.Id == fromDeletedToken.Id).RaisedOn.Should().BeNull();
    }

    // The tests tell entries apart by id, so each call needs its own.
    private static long _nextActivityId;

    private static ActivityLogDto Activity(Guid aggregateId, string aggregateType, bool isRelated) => new()
    {
        Id = Interlocked.Increment(ref _nextActivityId),
        EventType = "PersonalAccessTokenRevokedEvent",
        DomainArea = "Identity",
        AggregateType = aggregateType,
        AggregateId = aggregateId,
        ActorKind = EventActorKind.User,
        Timestamp = Instant.FromUnixTimeSeconds(100),
        Payload = "{}",
        Summary = "Personal Access Token Revoked",
        IsRelated = isRelated,
    };

    public void Dispose() => _dbContext.Dispose();
}
