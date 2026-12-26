using System.Security.Claims;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.FeatureManagement;
using Moq;
using NodaTime;
using Wayd.Common.Domain.Authorization;
using Wayd.Common.Domain.FeatureManagement;
using Wayd.Infrastructure.Identity;
using Wayd.Infrastructure.IntegrationTests.Infrastructure;
using Wayd.Infrastructure.SignalR;
using Wayd.Planning.Application.StoryMaps;

namespace Wayd.Infrastructure.IntegrationTests.Sut.SignalR;

/// <summary>
/// Which users <see cref="ElevationExpiryWatcher"/> rechecks: those connected here whose elevation just ended or began.
/// </summary>
[Collection(nameof(SqlServerTestCollection))]
public sealed class ElevationExpiryWatcherTests(SqlServerDbContextFixture fixture)
{
    private static readonly Instant _now = Instant.FromUtc(2026, 12, 26, 13, 0);

    private readonly SqlServerDbContextFixture _fixture = fixture;

    [Fact]
    public async Task Recheck_RechecksOnlyConnectedUsersWhoseElevationEndedOrWasReplacedInTheWindow()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var ended = await AddElevatedUser(_now - Duration.FromSeconds(5), ct);
        var stillElevated = await AddElevatedUser(_now + Duration.FromSeconds(5), ct);
        var endedLongAgo = await AddElevatedUser(_now - Duration.FromHours(1), ct);
        var endedButNotConnected = await AddElevatedUser(_now - Duration.FromSeconds(5), ct);
        var replaced = await AddElevatedUser(_now + Duration.FromHours(1) - Duration.FromSeconds(5), ct);
        foreach (var userId in new[] { ended, stillElevated, endedLongAgo, replaced })
            await Connect(userId);

        var revoker = new Mock<IRealtimeAccessRevoker>();
        await using var services = new ServiceCollection()
            .AddScoped(_ => _fixture.CreateContext())
            .AddSingleton(revoker.Object)
            .BuildServiceProvider();
        using var sut = new ElevationExpiryWatcher(
            services.GetRequiredService<IServiceScopeFactory>(), TimeProvider.System, NullLogger<ElevationExpiryWatcher>.Instance);

        // Act
        await sut.Recheck(_now - Duration.FromMinutes(1), _now, ct);

        // Assert
        endedButNotConnected.Should().NotBe(ended);
        var rechecked = revoker.Invocations.Should().ContainSingle().Which;
        rechecked.Method.Name.Should().Be(nameof(IRealtimeAccessRevoker.RecheckUsers));
        rechecked.Arguments[0].Should().BeAssignableTo<IEnumerable<string>>().Which.Should().BeEquivalentTo([ended, replaced], "a new elevation hides when the one it replaced ended");
    }

    private async Task<string> AddElevatedUser(Instant endsAt, CancellationToken cancellationToken)
    {
        var user = new ApplicationUser { UserName = $"watched-{Guid.NewGuid():N}", IsActive = true, LoginProvider = "Wayd" };
        await using var context = _fixture.CreateContext();
        context.Users.Add(user);
        context.AccessElevations.Add(new AccessElevation
        {
            UserId = user.Id,
            Areas = [ElevationArea.StoryMaps],
            Reason = "Clean up",
            StartedAt = endsAt - Duration.FromHours(1),
            EndsAt = endsAt,
        });
        await context.SaveChangesAsync(cancellationToken);
        return user.Id;
    }

    // Presence is static, so joining through any hub instance connects the user to this one.
    private static async Task Connect(string userId)
    {
        var context = new Mock<HubCallerContext>();
        context.Setup(c => c.ConnectionId).Returns(Guid.NewGuid().ToString());
        context.Setup(c => c.Items).Returns(new Dictionary<object, object?>());
        context.Setup(c => c.User).Returns(new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, userId), new Claim(ClaimTypes.Name, "Jane")], "TestAuth")));

        var clients = new Mock<IHubCallerClients>();
        clients.Setup(c => c.Caller).Returns(new Mock<ISingleClientProxy>().Object);
        clients.Setup(c => c.OthersInGroup(It.IsAny<string>())).Returns(new Mock<IClientProxy>().Object);

        var features = new Mock<IFeatureManager>();
        features.Setup(f => f.IsEnabledAsync(FeatureFlags.Names.StoryMaps)).ReturnsAsync(true);

        var access = new Mock<IStoryMapAccess>();
        access.Setup(a => a.CanUserAccess(It.IsAny<Guid>(), userId, It.IsAny<bool>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var hub = new StoryMapHub(features.Object, access.Object, NullLogger<StoryMapHub>.Instance)
        {
            Context = context.Object,
            Groups = new Mock<IGroupManager>().Object,
            Clients = clients.Object,
        };
        await hub.JoinMap(Guid.NewGuid());
    }
}
