using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Wayd.ProjectPortfolioManagement.Application.ProjectTasks.Commands;
using Wayd.ProjectPortfolioManagement.IntegrationTests.Infrastructure;

namespace Wayd.ProjectPortfolioManagement.IntegrationTests.Sut;

/// <summary>
/// Integration tests for <see cref="AddProjectTaskDependencyCommandHandler"/> against a real SQL Server container.
/// Adding a dependency takes delivery leadership, read from the portfolio's and program's roles, which the in-memory
/// fake cannot prove the handler loads.
/// </summary>
[Collection(SqlServerTestCollection.Name)]
public sealed class AddProjectTaskDependencyCommandHandlerTests(SqlServerDbContextFixture fixture)
{
    private readonly SqlServerDbContextFixture _fixture = fixture;

    [Fact]
    public async Task Handle_ByAnOwnerOfOnlyThePortfolio_AddsTheDependency()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var plan = await ProposedProjectWithLinkedPlan.Seed(_fixture, ct, employeeOwnsThePortfolio: true);

        // Act
        CSharpFunctionalExtensions.Result result;
        await using (var context = _fixture.CreateContext())
        {
            var handler = new AddProjectTaskDependencyCommandHandler(
                context, PpmLeader.Principal(plan.EmployeeId), PpmAdministrator.User(), NullLogger<AddProjectTaskDependencyCommandHandler>.Instance);
            result = await handler.Handle(new AddProjectTaskDependencyCommand(plan.ProjectId, plan.DesignId, plan.TestId), ct);
        }

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        await using var verify = _fixture.CreateContext();
        (await verify.ProjectTaskDependencies.AnyAsync(ct)).Should().BeTrue();
    }

    [Fact]
    public async Task Handle_RefusesADependencyThatClosesALoopThroughAnotherTask()
    {
        // Arrange — the loop runs through Build, which the command does not name, so only a whole-plan load sees it.
        var ct = TestContext.Current.CancellationToken;
        var plan = await ProposedProjectWithLinkedPlan.Seed(_fixture, ct, employeeOwnsThePortfolio: true);
        await plan.ChainDependencies(_fixture, ct);

        // Act
        CSharpFunctionalExtensions.Result result;
        await using (var context = _fixture.CreateContext())
        {
            var handler = new AddProjectTaskDependencyCommandHandler(
                context, PpmLeader.Principal(plan.EmployeeId), PpmAdministrator.User(), NullLogger<AddProjectTaskDependencyCommandHandler>.Instance);
            result = await handler.Handle(new AddProjectTaskDependencyCommand(plan.ProjectId, plan.TestId, plan.DesignId), ct);
        }

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("loop");
        await using var verify = _fixture.CreateContext();
        (await verify.ProjectTaskDependencies.CountAsync(ct)).Should().Be(2);
    }
}
