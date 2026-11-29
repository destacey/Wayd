using Moq;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Search;
using Wayd.Common.Application.Search.Dtos;
using Wayd.Common.Domain.Authorization;
using Wayd.ProjectPortfolioManagement.Application.Search;
using Wayd.ProjectPortfolioManagement.Application.Tests.Infrastructure;

namespace Wayd.ProjectPortfolioManagement.Application.Tests.Sut.Search;

public sealed class SearchPpmForGlobalSearchQueryHandlerTests : IDisposable
{
    private readonly FakeProjectPortfolioManagementDbContext _dbContext = new();

    public void Dispose() => _dbContext.Dispose();

    [Theory]
    [InlineData(ApplicationResource.Projects, "projects")]
    [InlineData(ApplicationResource.Programs, "programs")]
    [InlineData(ApplicationResource.ProjectPortfolios, "portfolios")]
    [InlineData(ApplicationResource.StrategicInitiatives, "strategic-initiatives")]
    public async Task Handle_CallerWithOneViewPermission_ReturnsOnlyThatCategory(string resource, string slug)
    {
        // Arrange
        var handler = new SearchPpmForGlobalSearchQueryHandler(_dbContext, PrincipalHolding(resource));

        // Act
        var response = await handler.Handle(Query(), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal([slug], response.Categories.Select(c => c.Slug));
    }

    [Fact]
    public async Task Handle_CallerWithEveryViewPermission_ReturnsEveryCategoryInOrder()
    {
        // Arrange
        var handler = new SearchPpmForGlobalSearchQueryHandler(_dbContext, PrincipalHolding(
            ApplicationResource.Projects,
            ApplicationResource.Programs,
            ApplicationResource.ProjectPortfolios,
            ApplicationResource.StrategicInitiatives));

        // Act
        var response = await handler.Handle(Query(), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(["projects", "programs", "portfolios", "strategic-initiatives"], response.Categories.Select(c => c.Slug));
    }

    [Fact]
    public async Task Handle_CallerWithNoViewPermission_ReturnsNoCategories()
    {
        // Arrange
        var handler = new SearchPpmForGlobalSearchQueryHandler(_dbContext, PrincipalHolding());

        // Act
        var response = await handler.Handle(Query(), TestContext.Current.CancellationToken);

        // Assert
        Assert.Empty(response.Categories);
    }

    private static SearchPpmForGlobalSearchQuery Query() => new(new ServiceSearchRequest("Atlas", 5));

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
