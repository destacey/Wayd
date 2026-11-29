using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Wayd.Common.Application.Attachments;
using Wayd.Common.Application.Discussions;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Kpis;
using Wayd.Common.Application.Links;
using Wayd.Common.Domain.Employees;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Models.ProjectPortfolioManagement;
using Wayd.Common.Models;
using Wayd.Infrastructure.Persistence.Context;
using Wayd.ProjectPortfolioManagement.Application.Projects.Commands;
using Wayd.ProjectPortfolioManagement.Domain.Enums;
using Wayd.ProjectPortfolioManagement.Domain.Models;
using Wayd.ProjectPortfolioManagement.Domain.Models.Authorization;
using Wayd.ProjectPortfolioManagement.IntegrationTests.Infrastructure;
using static Wayd.ProjectPortfolioManagement.IntegrationTests.Infrastructure.ProposedProjectWithStage;

namespace Wayd.ProjectPortfolioManagement.IntegrationTests.Sut;

/// <summary>
/// Integration tests for <see cref="DeleteProjectCommandHandler"/> against a real SQL Server container.
/// <para>
/// The database cascades a project's tasks but not the dependencies between them, so a project whose tasks
/// have a dependency, active or removed, deletes only if the handler loads them. The in-memory fake has no
/// foreign keys and cannot tell.
/// </para>
/// <para>
/// Leadership is read from the portfolio's and the program's roles, which the fake cannot prove the handler loads.
/// </para>
/// </summary>
[Collection(SqlServerTestCollection.Name)]
public sealed class DeleteProjectCommandHandlerTests(SqlServerDbContextFixture fixture)
{
    private readonly SqlServerDbContextFixture _fixture = fixture;

    [Fact]
    public async Task Handle_ForAProposedProjectWithTaskDependencies_DeletesTheProjectItsTasksAndTheirDependencies()
    {
        // Arrange — a nested task, an active dependency and a removed one.
        var ct = TestContext.Current.CancellationToken;
        var seed = await Seed(_fixture, ct);
        Guid administratorId;

        await using (var context = _fixture.CreateContext())
        {
            administratorId = await AddEmployee(context, ct);
            var project = await context.Projects
                .Include(p => p.Stages)
                .Include(p => p.Tasks)
                .SingleAsync(p => p.Id == seed.ProjectId, ct);
            var design = CreateTask(project, 1, "Design", seed.StageId);
            var build = CreateTask(project, 2, "Build", seed.StageId);
            var buildApi = CreateTask(project, 3, "Build API", build.Id);
            project.AddTaskDependency(PpmActor.System, ProjectAncestryRoles.None, design.Id, buildApi.Id).IsSuccess.Should().BeTrue();
            project.AddTaskDependency(PpmActor.System, ProjectAncestryRoles.None, design.Id, build.Id).IsSuccess.Should().BeTrue();
            project.RemoveTaskDependency(PpmActor.System, ProjectAncestryRoles.None, design.Id, build.Id, SqlServerDbContextFixture.FixedNow).IsSuccess.Should().BeTrue();
            await context.SaveChangesAsync(ct);
        }

        // Act
        CSharpFunctionalExtensions.Result result;
        await using (var context = _fixture.CreateContext())
        {
            result = await Handler(context, PpmAdministrator.Principal(administratorId)).Handle(new DeleteProjectCommand(seed.ProjectId), ct);
        }

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);

        await using var verify = _fixture.CreateContext();
        (await verify.Projects.AnyAsync(p => p.Id == seed.ProjectId, ct)).Should().BeFalse();
        (await verify.ProjectTasks.AnyAsync(t => t.ProjectId == seed.ProjectId, ct)).Should().BeFalse();
        (await verify.ProjectTaskDependencies.AnyAsync(ct)).Should().BeFalse("the seeded project held every dependency");
    }

    [Fact]
    public async Task Handle_ByThePortfolioOwner_DeletesTheProject()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var seed = await Seed(_fixture, ct);
        Guid ownerId;
        await using (var context = _fixture.CreateContext())
        {
            ownerId = await AddEmployee(context, ct);
            var portfolio = await context.Portfolios.Include(p => p.Roles).SingleAsync(ct);
            portfolio.UpdateRoles(PpmActor.System, new() { [ProjectPortfolioRole.Owner] = [ownerId] }, SqlServerDbContextFixture.FixedNow)
                .IsSuccess.Should().BeTrue();
            await context.SaveChangesAsync(ct);
        }

        // Act
        CSharpFunctionalExtensions.Result result;
        await using (var context = _fixture.CreateContext())
        {
            result = await Handler(context, PpmLeader.Principal(ownerId)).Handle(new DeleteProjectCommand(seed.ProjectId), ct);
        }

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        await using var verify = _fixture.CreateContext();
        (await verify.Projects.AnyAsync(p => p.Id == seed.ProjectId, ct)).Should().BeFalse();
    }

    [Fact]
    public async Task Handle_ByTheOwnerOfTheProjectsProgram_DeletesTheProject()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await Seed(_fixture, ct);
        Guid ownerId;
        Guid projectId;
        await using (var context = _fixture.CreateContext())
        {
            ownerId = await AddEmployee(context, ct);
            var portfolio = await context.Portfolios.Include(p => p.Programs).SingleAsync(ct);
            var category = await context.ExpenditureCategories.SingleAsync(ct);
            var program = portfolio.CreateProgram(
                "Apollo", "Apollo program", new LocalDateRange(new NodaTime.LocalDate(2026, 1, 1), new NodaTime.LocalDate(2026, 12, 31)), new() { [ProgramRole.Owner] = [ownerId] }, null, EventActor.System, SqlServerDbContextFixture.FixedNow).Value;
            program.Activate(PpmActor.System, ProgramAncestryRoles.None, SqlServerDbContextFixture.FixedNow).IsSuccess.Should().BeTrue();
            await context.SaveChangesAsync(ct);
            projectId = portfolio.CreateProject(
                "Apollo One", "Apollo One description", new ProjectKey("APOLLO"), category.Id, null, program.Id,
                null, null, null, null, SqlServerDbContextFixture.FixedNow, PpmActor.System).Value.Id;
            await context.SaveChangesAsync(ct);
        }

        // Act
        CSharpFunctionalExtensions.Result result;
        await using (var context = _fixture.CreateContext())
        {
            result = await Handler(context, PpmLeader.Principal(ownerId)).Handle(new DeleteProjectCommand(projectId), ct);
        }

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        await using var verify = _fixture.CreateContext();
        (await verify.Projects.AnyAsync(p => p.Id == projectId, ct)).Should().BeFalse();
    }

    private static async Task<Guid> AddEmployee(WaydDbContext context, CancellationToken cancellationToken)
    {
        var employee = Employee.Create(
            new PersonName("Ada", null, "Lovelace"),
            "E1000",
            hireDate: SqlServerDbContextFixture.FixedNow,
            new EmailAddress("ada.lovelace@acme.example"),
            jobTitle: "Delivery Lead",
            department: "Engineering",
            officeLocation: null,
            managerId: null,
            isActive: true,
            employeeType: null,
            EventActor.System,
            SqlServerDbContextFixture.FixedNow);
        await context.Employees.AddAsync(employee, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
        return employee.Id;
    }

    private static DeleteProjectCommandHandler Handler(WaydDbContext context, ICurrentPrincipal principal)
    {
        return new DeleteProjectCommandHandler(
            context,
            principal,
            PpmAdministrator.User(),
            NullLogger<DeleteProjectCommandHandler>.Instance,
            ActiveProjectWithDeliverable.Clock(),
            Mock.Of<IDiscussionWriter>(),
            Mock.Of<ILinkWriter>(),
            Mock.Of<IMarkdownAttachments>(),
            Mock.Of<IKpiWriter>());
    }
}
