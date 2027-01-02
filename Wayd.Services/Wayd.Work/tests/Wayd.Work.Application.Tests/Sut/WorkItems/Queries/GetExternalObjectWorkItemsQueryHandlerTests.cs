using AwesomeAssertions;
using Wayd.Common.Domain.Enums;
using Wayd.Common.Models;
using Wayd.Work.Application.Tests.Infrastructure;
using Wayd.Work.Application.WorkItems.Queries;
using Wayd.Work.Domain.Models;
using Wayd.Work.Domain.Tests.Data;
using Xunit;

namespace Wayd.Work.Application.Tests.Sut.WorkItems.Queries;

public sealed class GetExternalObjectWorkItemsQueryHandlerTests : IDisposable
{
    private readonly FakeWorkDbContext _dbContext = new();
    private readonly GetExternalObjectWorkItemsQueryHandler _handler;
    private readonly Workspace _workspace = new WorkspaceFaker().AsExternal().WithKey(new WorkspaceKey("TEST")).Generate();
    private readonly WorkType _storyType = new WorkTypeFaker().AsStory().Generate();

    public GetExternalObjectWorkItemsQueryHandlerTests()
    {
        MapsterTestConfiguration.Ensure();
        _handler = new GetExternalObjectWorkItemsQueryHandler(_dbContext);
    }

    public void Dispose() => _dbContext.Dispose();

    [Fact]
    public async Task Handle_ReturnsTheObjectsItemsInIdOrder()
    {
        // Arrange — stored in the reverse of the order expected
        var objectId = Guid.NewGuid();
        var expected = Enumerable.Range(1, 3).Select(n => CreateWorkItem(n, objectId)).OrderBy(w => w.Id).ToList();
        var ofAnotherObject = CreateWorkItem(4, Guid.NewGuid());
        _dbContext.AddWorkItems([ofAnotherObject, .. Enumerable.Reverse(expected)]);

        // Act
        var result = await _handler.Handle(new GetExternalObjectWorkItemsQuery(objectId), TestContext.Current.CancellationToken);

        // Assert
        result.WorkItems.Select(w => w.Id).Should().Equal(expected.Select(w => w.Id));
    }

    private WorkItem CreateWorkItem(int number, Guid objectId)
    {
        var faker = new WorkItemFaker(_workspace.Id)
            .WithWorkspace(_workspace)
            .WithKey(new WorkItemKey(_workspace.Key, number))
            .WithType(_storyType);
        faker.RuleFor("_referenceLinks", (_, w) => new List<WorkItemReference> { WorkItemReference.Create(w.Id, objectId, SystemContext.PlanningPlanningIntervalObjective) });

        return faker.Generate();
    }
}
