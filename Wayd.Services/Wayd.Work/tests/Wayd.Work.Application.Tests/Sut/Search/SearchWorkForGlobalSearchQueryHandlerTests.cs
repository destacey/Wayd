using Moq;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Search;
using Wayd.Common.Application.Search.Dtos;
using Wayd.Common.Domain.Authorization;
using Wayd.Common.Models;
using Wayd.Work.Application.Search;
using Wayd.Work.Application.Tests.Infrastructure;
using Wayd.Work.Domain.Models;
using Wayd.Work.Domain.Tests.Data;
using Xunit;

namespace Wayd.Work.Application.Tests.Sut.Search;

public sealed class SearchWorkForGlobalSearchQueryHandlerTests : IDisposable
{
    private readonly FakeWorkDbContext _dbContext = new();

    public void Dispose() => _dbContext.Dispose();

    [Theory]
    [InlineData(ApplicationResource.WorkItems, "work-items")]
    [InlineData(ApplicationResource.Workspaces, "workspaces")]
    public async Task Handle_CallerWithOneViewPermission_ReturnsOnlyThatCategory(string resource, string slug)
    {
        // Arrange
        SeedMatchingRecords();
        var handler = new SearchWorkForGlobalSearchQueryHandler(_dbContext, PrincipalHolding(resource));

        // Act
        var response = await handler.Handle(Query(), TestContext.Current.CancellationToken);

        // Assert
        var category = Assert.Single(response.Categories);
        Assert.Equal(slug, category.Slug);
        Assert.Equal(1, category.TotalCount);
    }

    [Fact]
    public async Task Handle_CallerWithBothViewPermissions_ReturnsBothCategoriesInOrder()
    {
        // Arrange
        SeedMatchingRecords();
        var handler = new SearchWorkForGlobalSearchQueryHandler(_dbContext,
            PrincipalHolding(ApplicationResource.WorkItems, ApplicationResource.Workspaces));

        // Act
        var response = await handler.Handle(Query(), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(["work-items", "workspaces"], response.Categories.Select(c => c.Slug));
        Assert.All(response.Categories, c => Assert.Equal(1, c.TotalCount));
    }

    [Fact]
    public async Task Handle_CallerWithNoViewPermission_ReturnsNoCategories()
    {
        // Arrange
        SeedMatchingRecords();
        var handler = new SearchWorkForGlobalSearchQueryHandler(_dbContext, PrincipalHolding());

        // Act
        var response = await handler.Handle(Query(), TestContext.Current.CancellationToken);

        // Assert
        Assert.Empty(response.Categories);
    }

    private static SearchWorkForGlobalSearchQuery Query() => new(new ServiceSearchRequest("Atlas", 5));

    private void SeedMatchingRecords()
    {
        var workspace = new WorkspaceFaker()
            .AsExternal()
            .WithKey(new WorkspaceKey("ATLAS"))
            .WithName("Atlas")
            .Generate();
        var workItemFaker = new WorkItemFaker(workspace.Id)
            .WithExternalId(1)
            .WithTitle("Sign-in for Atlas");
        workItemFaker.RuleFor(x => x.Key, new WorkItemKey(workspace.Key, 1));
        workItemFaker.RuleFor(x => x.Workspace, workspace);
        var workItem = workItemFaker.Generate();

        _dbContext.AddWorkspace(workspace);
        _dbContext.AddWorkItem(workItem);
    }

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
