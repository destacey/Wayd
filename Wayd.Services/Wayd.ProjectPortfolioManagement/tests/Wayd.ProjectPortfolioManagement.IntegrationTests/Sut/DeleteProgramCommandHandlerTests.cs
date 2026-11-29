using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Wayd.Common.Application.Kpis;
using Wayd.Common.Application.Links;
using Wayd.Common.Domain.Employees;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Models.ProjectPortfolioManagement;
using Wayd.Common.Models;
using Wayd.ProjectPortfolioManagement.Application.Programs.Commands;
using Wayd.ProjectPortfolioManagement.Domain.Enums;
using Wayd.ProjectPortfolioManagement.Domain.Models;
using Wayd.ProjectPortfolioManagement.Domain.Models.Authorization;
using Wayd.ProjectPortfolioManagement.IntegrationTests.Infrastructure;

namespace Wayd.ProjectPortfolioManagement.IntegrationTests.Sut;

/// <summary>
/// Integration tests for <see cref="DeleteProgramCommandHandler"/> against a real SQL Server container. Deleting a
/// program takes delivery leadership, read from the program's and the portfolio's roles, which the in-memory fake
/// cannot prove the handler loads.
/// </summary>
[Collection(SqlServerTestCollection.Name)]
public sealed class DeleteProgramCommandHandlerTests(SqlServerDbContextFixture fixture)
{
    private readonly SqlServerDbContextFixture _fixture = fixture;

    [Fact]
    public async Task Handle_ByTheProgramOwner_DeletesTheProposedProgram()
    {
        // Arrange
        var (programId, ownerId) = await SeedProposedProgram(programOwner: true, portfolioOwner: false);

        // Act
        var result = await Delete(programId, ownerId);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        await using var verify = _fixture.CreateContext();
        (await verify.Programs.AnyAsync(p => p.Id == programId, TestContext.Current.CancellationToken)).Should().BeFalse();
    }

    [Fact]
    public async Task Handle_ByTheOwnerOfOnlyThePortfolio_DeletesTheProposedProgram()
    {
        // Arrange
        var (programId, ownerId) = await SeedProposedProgram(programOwner: false, portfolioOwner: true);

        // Act
        var result = await Delete(programId, ownerId);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        await using var verify = _fixture.CreateContext();
        (await verify.Programs.AnyAsync(p => p.Id == programId, TestContext.Current.CancellationToken)).Should().BeFalse();
    }

    private async Task<CSharpFunctionalExtensions.Result> Delete(Guid programId, Guid ownerId)
    {
        await using var context = _fixture.CreateContext();
        var handler = new DeleteProgramCommandHandler(
            context,
            PpmLeader.Principal(ownerId),
            PpmAdministrator.User(),
            NullLogger<DeleteProgramCommandHandler>.Instance,
            ActiveProjectWithDeliverable.Clock(),
            Mock.Of<ILinkWriter>(),
            Mock.Of<IKpiWriter>());
        return await handler.Handle(new DeleteProgramCommand(programId), TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// An Active portfolio holding one Proposed program. The employee owns the program, the portfolio, or both, as
    /// asked.
    /// </summary>
    private async Task<(Guid ProgramId, Guid OwnerId)> SeedProposedProgram(bool programOwner, bool portfolioOwner)
    {
        var ct = TestContext.Current.CancellationToken;
        var now = SqlServerDbContextFixture.FixedNow;
        var today = now.InUtc().Date;
        await _fixture.ResetPpmData(ct);
        await using var context = _fixture.CreateContext();

        var employee = Employee.Create(
            new PersonName("Ada", null, "Lovelace"),
            "E1000",
            hireDate: now,
            new EmailAddress("ada.lovelace@acme.example"),
            jobTitle: "Delivery Lead",
            department: "Engineering",
            officeLocation: null,
            managerId: null,
            isActive: true,
            employeeType: null,
            EventActor.System,
            now);
        await context.Employees.AddAsync(employee, ct);
        var portfolio = ProjectPortfolio.Create("Delivery", "Delivery portfolio", null, EventActor.System, now);
        await context.Portfolios.AddAsync(portfolio, ct);
        await context.SaveChangesAsync(ct);

        portfolio.Activate(PpmActor.System, today.PlusDays(-30), now).IsSuccess.Should().BeTrue();
        var program = portfolio.CreateProgram(
            "Apollo",
            "Apollo program",
            new LocalDateRange(today.PlusDays(-30), today.PlusMonths(6)),
            programOwner ? new() { [ProgramRole.Owner] = [employee.Id] } : null,
            null,
            EventActor.System,
            now).Value;
        if (portfolioOwner)
        {
            portfolio.UpdateRoles(PpmActor.System, new() { [ProjectPortfolioRole.Owner] = [employee.Id] }, now).IsSuccess.Should().BeTrue();
        }
        await context.SaveChangesAsync(ct);

        return (program.Id, employee.Id);
    }
}
