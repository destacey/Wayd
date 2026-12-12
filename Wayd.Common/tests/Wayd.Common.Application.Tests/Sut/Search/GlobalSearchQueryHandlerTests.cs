using AwesomeAssertions;
using Moq.AutoMock;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Search;
using Wayd.Common.Application.Search.Dtos;

namespace Wayd.Common.Application.Tests.Sut.Search;

public sealed class GlobalSearchQueryHandlerTests
{
    private readonly AutoMocker _mocker = new();

    [Fact]
    public async Task Handle_ReturnsEveryModulesCategoriesInModuleOrder_WithoutEmptyOnes()
    {
        // Arrange
        Returns<SearchWorkForGlobalSearchQuery>(Category("work-items", 1), Category("workspaces", 0));
        Returns<SearchOrganizationForGlobalSearchQuery>(Category("teams", 2));
        Returns<SearchPlanningForGlobalSearchQuery>();
        Returns<SearchPpmForGlobalSearchQuery>(Category("projects", 1));
        var handler = _mocker.CreateInstance<GlobalSearchQueryHandler>();

        // Act
        var result = await handler.Handle(new GlobalSearchQuery("Atlas"), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Categories.Select(c => c.Slug).Should().Equal("work-items", "teams", "projects");
    }

    [Fact]
    public async Task Handle_AModuleThatFails_IsLeftOutAndTheOthersAreStillReturned()
    {
        // Arrange
        Returns<SearchWorkForGlobalSearchQuery>(Category("work-items", 1));
        _mocker.GetMock<IDispatcher>()
            .Setup(d => d.Send(It.IsAny<SearchOrganizationForGlobalSearchQuery>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Organization search failed."));
        Returns<SearchPlanningForGlobalSearchQuery>(Category("roadmaps", 1));
        Returns<SearchPpmForGlobalSearchQuery>();
        var handler = _mocker.CreateInstance<GlobalSearchQueryHandler>();

        // Act
        var result = await handler.Handle(new GlobalSearchQuery("Atlas"), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Categories.Select(c => c.Slug).Should().Equal("work-items", "roadmaps");
    }

    [Fact]
    public async Task Handle_PassesTheTermAndLimitToEveryModule()
    {
        // Arrange
        var requests = new List<ServiceSearchRequest>();
        _mocker.GetMock<IDispatcher>()
            .Setup(d => d.Send(It.IsAny<IQuery<ServiceSearchResponse>>(), It.IsAny<CancellationToken>()))
            .Callback((IQuery<ServiceSearchResponse> query, CancellationToken _) => requests.Add(query switch
            {
                SearchWorkForGlobalSearchQuery q => q.Request,
                SearchOrganizationForGlobalSearchQuery q => q.Request,
                SearchPlanningForGlobalSearchQuery q => q.Request,
                SearchPpmForGlobalSearchQuery q => q.Request,
                _ => throw new InvalidOperationException($"Unexpected query {query.GetType().Name}."),
            }))
            .ReturnsAsync(new ServiceSearchResponse { Categories = [] });
        var handler = _mocker.CreateInstance<GlobalSearchQueryHandler>();

        // Act
        await handler.Handle(new GlobalSearchQuery("Atlas", 7), TestContext.Current.CancellationToken);

        // Assert
        requests.Should().HaveCount(4).And.AllBeEquivalentTo(new ServiceSearchRequest("Atlas", 7));
    }

    private void Returns<TQuery>(params GlobalSearchCategoryDto[] categories)
        where TQuery : IQuery<ServiceSearchResponse> =>
        _mocker.GetMock<IDispatcher>()
            .Setup(d => d.Send(It.IsAny<TQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ServiceSearchResponse { Categories = categories });

    private static GlobalSearchCategoryDto Category(string slug, int itemCount) => new()
    {
        Name = slug,
        Slug = slug,
        Items = Enumerable.Range(1, itemCount)
            .Select(i => new GlobalSearchResultItemDto { Title = $"{slug} {i}", Key = $"{i}", EntityType = slug })
            .ToList(),
        TotalCount = itemCount
    };
}
