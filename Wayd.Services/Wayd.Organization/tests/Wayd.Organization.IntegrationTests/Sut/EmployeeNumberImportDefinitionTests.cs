using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Wayd.Common.Application.Employees.Commands;
using Wayd.Common.Application.Employees.Dtos;
using Wayd.Common.Application.Employees.Imports;
using Wayd.Common.Application.Imports;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Domain.Employees;
using Wayd.Common.Domain.Enums.AppIntegrations;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.Organization;
using Wayd.Common.Domain.Identity;
using Wayd.Common.Domain.Imports;
using Wayd.Common.Domain.Models;
using Wayd.Common.Models;
using Wayd.Infrastructure.Persistence.Context;
using Wayd.Organization.IntegrationTests.Infrastructure;

namespace Wayd.Organization.IntegrationTests.Sut;

/// <summary>
/// Integration tests for <see cref="EmployeeNumberImportDefinition"/> against a real SQL Server container.
/// </summary>
/// <remarks>
/// Finding an employee by a number or address written in different casing, and refusing a number another
/// employee holds in different casing, are the collation's work, which the in-memory fake cannot do. Saving runs
/// the unique index and the activity log capture. The last test is the import's purpose: a people source matching
/// by number finds the renumbered employees.
/// </remarks>
[Collection(SqlServerTestCollection.Name)]
public sealed class EmployeeNumberImportDefinitionTests
{
    private readonly SqlServerDbContextFixture _fixture;

    public EmployeeNumberImportDefinitionTests(SqlServerDbContextFixture fixture)
    {
        _fixture = fixture;
    }

    private static EmployeeNumberImportDefinition CreateDefinition(WaydDbContext context)
    {
        var dateTimeProvider = new Mock<IDateTimeProvider>();
        dateTimeProvider.SetupGet(d => d.Now).Returns(SqlServerDbContextFixture.FixedNow);

        var currentUser = new Mock<ICurrentUser>();
        currentUser.Setup(u => u.GetUserId()).Returns(SystemUser.Id);

        return new EmployeeNumberImportDefinition(context, dateTimeProvider.Object, currentUser.Object, new ImportPayloadSerializer());
    }

    /// <summary>An employee the Entra sync manages, whose number is the directory object id it stood in with.</summary>
    private async Task<Employee> SeedEntraEmployee(string objectId, string email, CancellationToken cancellationToken)
    {
        await using var context = _fixture.CreateContext();
        var employee = Employee.CreateManaged(
            Connector.Entra,
            "tenant",
            new PersonName("Avery", null, email.Split('@')[0]),
            objectId,
            null,
            new EmailAddress(email),
            null,
            null,
            null,
            managerId: null,
            isActive: true,
            employeeType: null,
            EventActor.System,
            SqlServerDbContextFixture.FixedNow);

        await context.Employees.AddAsync(employee, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
        return employee;
    }

    /// <summary>Runs the import's one pass and saves, the way the runner does for an atomic import.</summary>
    private async Task<ImportPassResult> RunImport(CancellationToken cancellationToken, params ImportEmployeeNumberChangeDto[] changes)
    {
        await using var context = _fixture.CreateContext();
        var definition = CreateDefinition(context);
        ImportProcessRow[] rows = [.. changes.Select((c, i) => ImportProcessRow.Create($"r{i + 1}", i + 1, definition.SerializeRow(c)))];

        var result = await definition.ExecutePass(Guid.CreateVersion7(), 0, rows, isFinalChunk: true, cancellationToken);

        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        if (result.Value.Rows.All(r => !r.Failed))
            await context.SaveChangesAsync(cancellationToken);

        return result.Value;
    }

    private static ImportEmployeeNumberChangeDto Change(string newNumber, string? currentNumber = null, string? email = null) =>
        new(currentNumber, email is null ? null : new EmailAddress(email), newNumber);

    [Fact]
    public async Task ChangeEmployeeNumbers_FindsEmployeesRegardlessOfCasing_AndLogsWhoChangedEachNumberFromWhatToWhat()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        await _fixture.ResetOrganizationData(cancellationToken);

        var byNumber = await SeedEntraEmployee("a1b2c3d4-0000-4000-8000-000000000001", "avery.chen@acme.example", cancellationToken);
        var byEmail = await SeedEntraEmployee("a1b2c3d4-0000-4000-8000-000000000002", "blake.moreno@acme.example", cancellationToken);

        // Act
        var result = await RunImport(
            cancellationToken,
            Change("W-1001", currentNumber: "A1B2C3D4-0000-4000-8000-000000000001"),
            Change("W-1002", email: "Blake.Moreno@ACME.example"));

        // Assert
        result.Rows.Should().NotBeEmpty().And.AllSatisfy(r => r.Failed.Should().BeFalse(r.Error));

        await using var assertContext = _fixture.CreateContext();
        var employees = await assertContext.Employees.ToDictionaryAsync(e => e.Id, cancellationToken);
        employees[byNumber.Id].EmployeeNumber.Should().Be("W-1001");
        employees[byNumber.Id].OwnershipInfo.ExternalId.Should().Be("W-1001");
        employees[byEmail.Id].EmployeeNumber.Should().Be("W-1002");

        var entry = await assertContext.ActivityLogs.SingleAsync(
            a => a.AggregateId == byNumber.Id && a.EventType == nameof(EmployeeNumberChangedEvent), cancellationToken);
        entry.ActorKind.Should().Be(EventActorKind.Import);
        entry.UserId.Should().Be(SystemUser.Id);
        entry.Payload.Should().Contain("\"previousEmployeeNumber\":\"a1b2c3d4-0000-4000-8000-000000000001\"")
            .And.Contain("\"employeeNumber\":\"W-1001\"");
    }

    [Fact]
    public async Task ChangeEmployeeNumbers_RejectsANumberAnotherEmployeeHolds_InAnyCasing()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        await _fixture.ResetOrganizationData(cancellationToken);

        await using (var seedContext = _fixture.CreateContext())
        {
            await OrganizationSeeder.SeedEmployee(seedContext, "GEN-0001", "avery.chen@acme.example", cancellationToken);
            await OrganizationSeeder.SeedEmployee(seedContext, "w-1001", "blake.moreno@acme.example", cancellationToken);
        }

        // Act
        var result = await RunImport(cancellationToken, Change("W-1001", currentNumber: "GEN-0001"));

        // Assert
        result.Rows.Single().Failed.Should().BeTrue();

        await using var assertContext = _fixture.CreateContext();
        (await assertContext.Employees.CountAsync(e => e.EmployeeNumber == "GEN-0001", cancellationToken)).Should().Be(1);
    }

    [Fact]
    public async Task AfterTheImport_ASyncMatchingByNumberFindsEveryEmployee_WithoutFallingBackToEmailOrDuplicating()
    {
        // Arrange — two people the Entra sync brought in, numbered by their directory object ids
        var cancellationToken = TestContext.Current.CancellationToken;
        await _fixture.ResetOrganizationData(cancellationToken);

        var avery = await SeedEntraEmployee("a1b2c3d4-0000-4000-8000-000000000001", "avery.chen@acme.example", cancellationToken);
        var blake = await SeedEntraEmployee("a1b2c3d4-0000-4000-8000-000000000002", "blake.moreno@acme.example", cancellationToken);

        var imported = await RunImport(
            cancellationToken,
            Change("W-1001", email: "avery.chen@acme.example"),
            Change("W-1002", email: "blake.moreno@acme.example"));
        imported.Rows.Should().NotBeEmpty().And.AllSatisfy(r => r.Failed.Should().BeFalse(r.Error));

        // The HR system knows Blake by an address Wayd has never seen, so only the number can find Blake.
        IExternalEmployee[] payload =
        [
            External("W-1001", "avery.chen@acme.example"),
            External("W-1002", "b.moreno@acme-hr.example"),
        ];

        // Act
        var synced = await RunSync(payload, cancellationToken);

        // Assert
        synced.IsSuccess.Should().BeTrue(synced.IsFailure ? synced.Error : null);
        synced.Value.Skipped.Should().BeEmpty();
        synced.Value.Conflicts.Should().BeEmpty();

        await using var assertContext = _fixture.CreateContext();
        var employees = await assertContext.Employees.ToListAsync(cancellationToken);
        employees.Select(e => e.Id).Should().BeEquivalentTo([avery.Id, blake.Id]);
        employees.Should().NotBeEmpty().And.AllSatisfy(e =>
        {
            e.IsActive.Should().BeTrue();
            e.IsManagedBy(Connector.Workday, "acme").Should().BeTrue();
        });
        employees.Single(e => e.Id == blake.Id).Email.Value.Should().Be("b.moreno@acme-hr.example");
    }

    private async Task<CSharpFunctionalExtensions.Result<BulkUpsertEmployeesResult>> RunSync(IExternalEmployee[] payload, CancellationToken cancellationToken)
    {
        var dateTimeProvider = new Mock<IDateTimeProvider>();
        dateTimeProvider.SetupGet(d => d.Now).Returns(SqlServerDbContextFixture.FixedNow);

        await using var context = _fixture.CreateContext();
        var handler = new BulkUpsertEmployeesCommandHandler(context, dateTimeProvider.Object, NullLogger<BulkUpsertEmployeesCommandHandler>.Instance);

        return await handler.Handle(
            new BulkUpsertEmployeesCommand(payload, Connector.Workday, "acme", EmployeeMatchProperty.EmployeeNumber),
            cancellationToken);
    }

    private static ExternalEmployeeRecord External(string employeeNumber, string email) =>
        new()
        {
            EmployeeNumber = employeeNumber,
            Name = new PersonName("Test", null, employeeNumber),
            HireDate = null,
            Email = new EmailAddress(email),
            JobTitle = "Engineer",
            Department = "Engineering",
            OfficeLocation = "Remote",
            ManagerEmployeeNumber = null,
            IsActive = true,
            EmployeeType = "Employee",
            Emails = [new ExternalEmployeeEmail(new EmailAddress(email), IsPrimary: true)],
        };

    private sealed record ExternalEmployeeRecord : IExternalEmployee
    {
        public required string EmployeeNumber { get; init; }
        public required PersonName Name { get; init; }
        public required Instant? HireDate { get; init; }
        public required EmailAddress Email { get; init; }
        public required string? JobTitle { get; init; }
        public required string? Department { get; init; }
        public required string? OfficeLocation { get; init; }
        public required string? ManagerEmployeeNumber { get; init; }
        public required bool IsActive { get; init; }
        public required string? EmployeeType { get; init; }
        public IReadOnlyList<ExternalEmployeeEmail> Emails { get; init; } = [];
    }
}
