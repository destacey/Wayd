using Microsoft.EntityFrameworkCore;
using NodaTime;
using Wayd.Common.Domain.Authorization;
using Wayd.Infrastructure.Identity;
using Wayd.Infrastructure.IntegrationTests.Infrastructure;

namespace Wayd.Infrastructure.IntegrationTests.Sut.Identity;

/// <summary>
/// How an elevation is stored: every area fits its column, and two browsers changing one at once cannot both win.
/// </summary>
[Collection(nameof(SqlServerTestCollection))]
public sealed class AccessElevationStorageTests(SqlServerDbContextFixture fixture)
{
    private readonly SqlServerDbContextFixture _fixture = fixture;

    [Fact]
    public async Task EveryArea_RoundTrips_AndAConcurrentChangeIsRefused()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var user = new ApplicationUser { UserName = $"elevated-{Guid.NewGuid():N}", IsActive = true, LoginProvider = "Wayd" };
        var now = Instant.FromUtc(2026, 12, 26, 9, 0);
        await using (var seed = _fixture.CreateContext())
        {
            seed.Users.Add(user);
            seed.AccessElevations.Add(new AccessElevation
            {
                UserId = user.Id,
                Areas = [.. Enum.GetValues<ElevationArea>()],
                Reason = "Clean up",
                StartedAt = now,
                EndsAt = now + Duration.FromHours(1),
            });
            await seed.SaveChangesAsync(ct);
        }

        await using var first = _fixture.CreateContext();
        await using var second = _fixture.CreateContext();
        var one = await first.AccessElevations.SingleAsync(e => e.UserId == user.Id, ct);
        var two = await second.AccessElevations.SingleAsync(e => e.UserId == user.Id, ct);
        var loaded = one.Areas.ToList();

        // Act
        one.EndsAt = now;
        await first.SaveChangesAsync(ct);
        two.Areas = [ElevationArea.Roadmaps];
        var act = () => second.SaveChangesAsync(ct);

        // Assert
        loaded.Should().Equal(Enum.GetValues<ElevationArea>());
        await act.Should().ThrowAsync<DbUpdateConcurrencyException>();
    }
}
