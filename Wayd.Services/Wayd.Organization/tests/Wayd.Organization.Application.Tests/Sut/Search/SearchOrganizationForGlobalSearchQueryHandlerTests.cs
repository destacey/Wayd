using Moq;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Search;
using Wayd.Common.Application.Search.Dtos;
using Wayd.Common.Domain.Authorization;
using Wayd.Organization.Application.Search;
using Wayd.Organization.Application.Tests.Infrastructure;

namespace Wayd.Organization.Application.Tests.Sut.Search;

public sealed class SearchOrganizationForGlobalSearchQueryHandlerTests : IDisposable
{
    private readonly FakeOrganizationDbContext _dbContext = new();

    public void Dispose() => _dbContext.Dispose();

    [Theory]
    [InlineData(ApplicationResource.Teams, "teams")]
    [InlineData(ApplicationResource.Employees, "employees")]
    public async Task Handle_CallerWithOneViewPermission_ReturnsOnlyThatCategory(string resource, string slug)
    {
        // Arrange
        var handler = new SearchOrganizationForGlobalSearchQueryHandler(_dbContext, PrincipalHolding(resource));

        // Act
        var response = await handler.Handle(Query(), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal([slug], response.Categories.Select(c => c.Slug));
    }

    [Fact]
    public async Task Handle_CallerWithBothViewPermissions_ReturnsBothCategoriesInOrder()
    {
        // Arrange
        var handler = new SearchOrganizationForGlobalSearchQueryHandler(_dbContext,
            PrincipalHolding(ApplicationResource.Teams, ApplicationResource.Employees));

        // Act
        var response = await handler.Handle(Query(), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(["teams", "employees"], response.Categories.Select(c => c.Slug));
    }

    [Fact]
    public async Task Handle_CallerWithNoViewPermission_ReturnsNoCategories()
    {
        // Arrange
        var handler = new SearchOrganizationForGlobalSearchQueryHandler(_dbContext, PrincipalHolding());

        // Act
        var response = await handler.Handle(Query(), TestContext.Current.CancellationToken);

        // Assert
        Assert.Empty(response.Categories);
    }

    private static SearchOrganizationForGlobalSearchQuery Query() => new(new ServiceSearchRequest("Atlas", 5));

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
