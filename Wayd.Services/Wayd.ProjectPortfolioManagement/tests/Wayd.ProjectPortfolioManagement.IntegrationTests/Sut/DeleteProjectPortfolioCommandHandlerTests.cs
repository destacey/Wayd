using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Wayd.Common.Application.Kpis;
using Wayd.Common.Application.Links;
using Wayd.Common.Domain.Employees;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Models.ProjectPortfolioManagement;
using Wayd.Common.Models;
using Wayd.ProjectPortfolioManagement.Application.Portfolios.Command;
using Wayd.ProjectPortfolioManagement.Domain.Enums;
using Wayd.ProjectPortfolioManagement.Domain.Models;
using Wayd.ProjectPortfolioManagement.Domain.Models.Authorization;
using Wayd.ProjectPortfolioManagement.IntegrationTests.Infrastructure;

namespace Wayd.ProjectPortfolioManagement.IntegrationTests.Sut;

/// <summary>
/// Integration tests for <see cref="DeleteProjectPortfolioCommandHandler"/> against a real SQL Server container.
/// Deleting a portfolio takes delivery leadership, read from its roles, which the in-memory fake cannot prove the
/// handler loads.
/// </summary>
[Collection(SqlServerTestCollection.Name)]
public sealed class DeleteProjectPortfolioCommandHandlerTests(SqlServerDbContextFixture fixture)
{
    private readonly SqlServerDbContextFixture _fixture = fixture;

    [Fact]
    public async Task Handle_ByThePortfolioOwner_DeletesTheProposedPortfolio()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await _fixture.ResetPpmData(ct);
        Guid ownerId;
        Guid portfolioId;
        await using (var context = _fixture.CreateContext())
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
            await context.Employees.AddAsync(employee, ct);
            var portfolio = ProjectPortfolio.Create("Delivery", "Delivery portfolio", null, EventActor.System, SqlServerDbContextFixture.FixedNow);
            await context.Portfolios.AddAsync(portfolio, ct);
            await context.SaveChangesAsync(ct);
            portfolio.UpdateRoles(PpmActor.System, new() { [ProjectPortfolioRole.Owner] = [employee.Id] }, SqlServerDbContextFixture.FixedNow)
                .IsSuccess.Should().BeTrue();
            await context.SaveChangesAsync(ct);
            ownerId = employee.Id;
            portfolioId = portfolio.Id;
        }

        // Act
        CSharpFunctionalExtensions.Result result;
        await using (var context = _fixture.CreateContext())
        {
            var handler = new DeleteProjectPortfolioCommandHandler(
                context,
                PpmLeader.Principal(ownerId),
                PpmAdministrator.User(),
                NullLogger<DeleteProjectPortfolioCommandHandler>.Instance,
                ActiveProjectWithDeliverable.Clock(),
                Mock.Of<ILinkWriter>(),
                Mock.Of<IKpiWriter>());
            result = await handler.Handle(new DeleteProjectPortfolioCommand(portfolioId), ct);
        }

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        await using var verify = _fixture.CreateContext();
        (await verify.Portfolios.AnyAsync(p => p.Id == portfolioId, ct)).Should().BeFalse();
    }
}
