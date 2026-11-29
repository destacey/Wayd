using Moq;
using NodaTime;
using NodaTime.Testing;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Search;
using Wayd.Common.Application.Search.Dtos;
using Wayd.Common.Domain.Authorization;
using Wayd.Planning.Application.Search;
using Wayd.Planning.Application.Tests.Infrastructure;
using Wayd.Tests.Shared;

namespace Wayd.Planning.Application.Tests.Sut.Search;

public sealed class SearchPlanningForGlobalSearchQueryHandlerTests : IDisposable
{
    private static readonly Instant Now = Instant.FromUtc(2026, 7, 1, 5, 0);

    private readonly FakePlanningDbContext _dbContext = new();
    private readonly TestingSystemCalendar _systemCalendar = new(new TestingDateTimeProvider(new FakeClock(Now)));

    public void Dispose() => _dbContext.Dispose();

    [Theory]
    [InlineData(ApplicationResource.PlanningIntervals, new[] { "planning-intervals", "pi-iterations", "pi-teams" })]
    [InlineData(ApplicationResource.Iterations, new[] { "sprints" })]
    [InlineData(ApplicationResource.Roadmaps, new[] { "roadmaps" })]
    [InlineData(ApplicationResource.PlanningIntervalObjectives, new[] { "pi-objectives" })]
    public async Task Handle_CallerWithOneViewPermission_ReturnsOnlyItsCategories(string resource, string[] slugs)
    {
        // Arrange
        var handler = new SearchPlanningForGlobalSearchQueryHandler(_dbContext, _systemCalendar, PrincipalHolding(resource));

        // Act
        var response = await handler.Handle(Query(), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(slugs, response.Categories.Select(c => c.Slug));
    }

    [Fact]
    public async Task Handle_CallerWithEveryViewPermission_ReturnsEveryCategoryInOrder()
    {
        // Arrange
        var handler = new SearchPlanningForGlobalSearchQueryHandler(_dbContext, _systemCalendar, PrincipalHolding(
            ApplicationResource.PlanningIntervals,
            ApplicationResource.Iterations,
            ApplicationResource.Roadmaps,
            ApplicationResource.PlanningIntervalObjectives));

        // Act
        var response = await handler.Handle(Query(), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(
            ["planning-intervals", "pi-iterations", "sprints", "pi-teams", "roadmaps", "pi-objectives"],
            response.Categories.Select(c => c.Slug));
    }

    [Fact]
    public async Task Handle_CallerWithNoViewPermission_ReturnsNoCategories()
    {
        // Arrange
        var handler = new SearchPlanningForGlobalSearchQueryHandler(_dbContext, _systemCalendar, PrincipalHolding());

        // Act
        var response = await handler.Handle(Query(), TestContext.Current.CancellationToken);

        // Assert
        Assert.Empty(response.Categories);
    }

    private static SearchPlanningForGlobalSearchQuery Query() => new(new ServiceSearchRequest("Atlas", 5));

    private static ICurrentPrincipal PrincipalHolding(params string[] resources)
    {
        var held = resources
            .Select(r => ApplicationPermission.NameFor(ApplicationAction.View, r))
            .ToHashSet();
        var principal = new Mock<ICurrentPrincipal>();
        principal.Setup(p => p.HoldsPermission(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string permission, CancellationToken _) => held.Contains(permission));
        return principal.Object;
    }
}
