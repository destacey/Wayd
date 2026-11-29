using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Wayd.Infrastructure.Persistence.Context;
using Wayd.ProjectPortfolioManagement.Application.Projects.Commands;
using Wayd.ProjectPortfolioManagement.IntegrationTests.Infrastructure;
using TaskStatus = Wayd.ProjectPortfolioManagement.Domain.Enums.TaskStatus;

namespace Wayd.ProjectPortfolioManagement.IntegrationTests.Sut;

/// <summary>
/// Integration tests for <see cref="UpdateProjectStageCommandHandler"/> against a real SQL Server container. Updating
/// a stage takes delivery leadership, read from the portfolio's and program's roles, which the in-memory fake cannot
/// prove the handler loads.
/// </summary>
[Collection(SqlServerTestCollection.Name)]
public sealed class UpdateProjectStageCommandHandlerTests(SqlServerDbContextFixture fixture)
{
    private readonly SqlServerDbContextFixture _fixture = fixture;

    [Fact]
    public async Task Handle_ByThePortfolioOwner_UpdatesTheStage()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var plan = await ProposedProjectWithLinkedPlan.Seed(_fixture, ct, employeeOwnsThePortfolio: true);
        var stageId = await StageId(plan.ProjectId, ct);

        // Act
        CSharpFunctionalExtensions.Result result;
        await using (var context = _fixture.CreateContext())
        {
            result = await Handler(context, plan.EmployeeId)
                .Handle(new UpdateProjectStageCommand(plan.ProjectId, stageId, "Delivery, revised", (int)TaskStatus.InProgress, null, null, 25m, null), ct);
        }

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        await using var verify = _fixture.CreateContext();
        var stage = await verify.ProjectStages.AsNoTracking().SingleAsync(s => s.Id == stageId, ct);
        stage.Description.Should().Be("Delivery, revised");
        stage.Status.Should().Be(TaskStatus.InProgress);
    }

    [Fact]
    public async Task Handle_ByAnEmployeeWhoLeadsNothing_ChangesNothing()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var plan = await ProposedProjectWithLinkedPlan.Seed(_fixture, ct);
        var stageId = await StageId(plan.ProjectId, ct);

        // Act
        CSharpFunctionalExtensions.Result result;
        await using (var context = _fixture.CreateContext())
        {
            result = await Handler(context, plan.EmployeeId)
                .Handle(new UpdateProjectStageCommand(plan.ProjectId, stageId, "Delivery, revised", (int)TaskStatus.InProgress, null, null, 25m, null), ct);
        }

        // Assert
        result.IsFailure.Should().BeTrue();
        await using var verify = _fixture.CreateContext();
        var stage = await verify.ProjectStages.AsNoTracking().SingleAsync(s => s.Id == stageId, ct);
        stage.Status.Should().Be(TaskStatus.NotStarted);
    }

    private async Task<Guid> StageId(Guid projectId, CancellationToken ct)
    {
        await using var context = _fixture.CreateContext();
        return await context.ProjectStages.Where(s => s.ProjectId == projectId).Select(s => s.Id).SingleAsync(ct);
    }

    private static UpdateProjectStageCommandHandler Handler(WaydDbContext context, Guid employeeId) =>
        new(context, PpmLeader.Principal(employeeId), PpmAdministrator.User(), NullLogger<UpdateProjectStageCommandHandler>.Instance);
}
