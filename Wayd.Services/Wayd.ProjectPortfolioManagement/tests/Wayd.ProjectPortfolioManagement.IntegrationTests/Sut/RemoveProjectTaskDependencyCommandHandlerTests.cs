using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Wayd.ProjectPortfolioManagement.Application.ProjectTasks.Commands;
using Wayd.ProjectPortfolioManagement.Domain.Models;
using Wayd.ProjectPortfolioManagement.Domain.Models.Authorization;
using Wayd.ProjectPortfolioManagement.IntegrationTests.Infrastructure;

namespace Wayd.ProjectPortfolioManagement.IntegrationTests.Sut;

/// <summary>
/// Integration tests for <see cref="RemoveProjectTaskDependencyCommandHandler"/> against a real SQL Server container.
/// Removing a dependency takes delivery leadership, read from the portfolio's and program's roles, which the in-memory
/// fake cannot prove the handler loads.
/// </summary>
[Collection(SqlServerTestCollection.Name)]
public sealed class RemoveProjectTaskDependencyCommandHandlerTests(SqlServerDbContextFixture fixture)
{
    private readonly SqlServerDbContextFixture _fixture = fixture;

    [Fact]
    public async Task Handle_ByAnOwnerOfOnlyThePortfolio_RemovesTheDependency()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var plan = await ProposedProjectWithLinkedPlan.Seed(_fixture, ct, employeeOwnsThePortfolio: true);
        await using (var context = _fixture.CreateContext())
        {
            var project = await context.Projects
                .Include(p => p.Tasks).ThenInclude(t => t.Successors)
                .SingleAsync(p => p.Id == plan.ProjectId, ct);
            project.AddTaskDependency(PpmActor.System, ProjectAncestryRoles.None, plan.DesignId, plan.TestId).IsSuccess.Should().BeTrue();
            await context.SaveChangesAsync(ct);
        }

        // Act
        CSharpFunctionalExtensions.Result result;
        await using (var context = _fixture.CreateContext())
        {
            var handler = new RemoveProjectTaskDependencyCommandHandler(
                context, PpmLeader.Principal(plan.EmployeeId), PpmAdministrator.User(), ActiveProjectWithDeliverable.Clock(), NullLogger<RemoveProjectTaskDependencyCommandHandler>.Instance);
            result = await handler.Handle(new RemoveProjectTaskDependencyCommand(plan.ProjectId, plan.DesignId, plan.TestId), ct);
        }

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
    }
}
