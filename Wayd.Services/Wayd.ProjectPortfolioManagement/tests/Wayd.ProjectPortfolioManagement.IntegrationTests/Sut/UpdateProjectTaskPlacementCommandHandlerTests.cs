using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Wayd.ProjectPortfolioManagement.Application.ProjectTasks.Commands;
using Wayd.ProjectPortfolioManagement.IntegrationTests.Infrastructure;

namespace Wayd.ProjectPortfolioManagement.IntegrationTests.Sut;

/// <summary>
/// Integration tests for <see cref="UpdateProjectTaskPlacementCommandHandler"/> against a real SQL Server container.
/// Moving a task takes delivery leadership, read from the portfolio's and program's roles, which the in-memory fake
/// cannot prove the handler loads.
/// </summary>
[Collection(SqlServerTestCollection.Name)]
public sealed class UpdateProjectTaskPlacementCommandHandlerTests(SqlServerDbContextFixture fixture)
{
    private readonly SqlServerDbContextFixture _fixture = fixture;

    [Fact]
    public async Task Handle_ByAnOwnerOfOnlyThePortfolio_MovesTheTask()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var plan = await ProposedProjectWithLinkedPlan.Seed(_fixture, ct, employeeOwnsThePortfolio: true);

        // Act
        CSharpFunctionalExtensions.Result result;
        await using (var context = _fixture.CreateContext())
        {
            var handler = new UpdateProjectTaskPlacementCommandHandler(
                context, PpmLeader.Principal(plan.EmployeeId), PpmAdministrator.User(), NullLogger<UpdateProjectTaskPlacementCommandHandler>.Instance);
            result = await handler.Handle(new UpdateProjectTaskPlacementCommand(plan.ProjectId, plan.TestId, plan.BuildId, null), ct);
        }

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        await using var verify = _fixture.CreateContext();
        var task = await verify.ProjectTasks.AsNoTracking().SingleAsync(t => t.Id == plan.TestId, ct);
        task.ParentId.Should().Be(plan.BuildId);
    }

    [Fact]
    public async Task Handle_RefusesAMoveThatClosesADependencyLoop()
    {
        // Arrange — under Test, Design would inherit Build → Test and so come after Build, which it precedes.
        var ct = TestContext.Current.CancellationToken;
        var plan = await ProposedProjectWithLinkedPlan.Seed(_fixture, ct, employeeOwnsThePortfolio: true);
        await plan.ChainDependencies(_fixture, ct);

        // Act
        CSharpFunctionalExtensions.Result result;
        await using (var context = _fixture.CreateContext())
        {
            var handler = new UpdateProjectTaskPlacementCommandHandler(
                context, PpmLeader.Principal(plan.EmployeeId), PpmAdministrator.User(), NullLogger<UpdateProjectTaskPlacementCommandHandler>.Instance);
            result = await handler.Handle(new UpdateProjectTaskPlacementCommand(plan.ProjectId, plan.DesignId, plan.TestId, null), ct);
        }

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("loop");
        await using var verify = _fixture.CreateContext();
        (await verify.ProjectTasks.SingleAsync(t => t.Id == plan.DesignId, ct)).ParentId.Should().BeNull();
    }
}
