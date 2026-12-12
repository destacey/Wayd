using AwesomeAssertions;
using NodaTime;
using Wayd.Common.Application.Employees.Dtos;
using Wayd.Common.Application.Employees.Imports;
using Wayd.Common.Application.Imports;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Tests.Infrastructure;
using Wayd.Common.Domain.Employees;
using Wayd.Common.Domain.Enums.AppIntegrations;
using Wayd.Common.Domain.Enums.Imports;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.Organization;
using Wayd.Common.Domain.Identity;
using Wayd.Common.Domain.Imports;
using Wayd.Common.Domain.Models;
using Wayd.Common.Models;

namespace Wayd.Common.Application.Tests.Sut.Employees.Imports;

/// <remarks>
/// Matching an employee or a held number regardless of casing is the database collation's work, which this fake
/// cannot do; <c>EmployeeNumberImportDefinitionTests</c> in Wayd.Organization.IntegrationTests covers it.
/// </remarks>
public sealed class EmployeeNumberImportDefinitionTests
{
    private static readonly Instant _now = Instant.FromUtc(2026, 12, 5, 10, 0, 0);
    private static readonly Guid _processId = Guid.CreateVersion7();

    private readonly FakeWaydDbContext _db = new();
    private readonly EmployeeNumberImportDefinition _definition;

    public EmployeeNumberImportDefinitionTests()
    {
        var clock = new Mock<IDateTimeProvider>();
        clock.SetupGet(c => c.Now).Returns(_now);
        var currentUser = new Mock<ICurrentUser>();
        currentUser.Setup(u => u.GetUserId()).Returns(SystemUser.Id);
        _definition = new EmployeeNumberImportDefinition(_db, clock.Object, currentUser.Object, new ImportPayloadSerializer());
    }

    /// <summary>An employee Wayd owns, built through the factory so its work addresses are seeded.</summary>
    private Employee AddEmployee(string number, string email, params string[] additionalEmails)
    {
        var employee = Employee.Create(
            new PersonName("Avery", null, "Chen"),
            number,
            null,
            new EmailAddress(email),
            null,
            null,
            null,
            managerId: null,
            isActive: true,
            employeeType: null,
            EventActor.System,
            _now,
            [.. additionalEmails.Select(e => (new EmailAddress(e), false))]);
        employee.ClearDomainEvents();

        _db.AddEmployee(employee);
        return employee;
    }

    private Employee AddManagedEmployee(string number, string email)
    {
        var employee = Employee.CreateManaged(
            Connector.Entra,
            "tenant",
            new PersonName("Blake", null, "Moreno"),
            number,
            null,
            new EmailAddress(email),
            null,
            null,
            null,
            managerId: null,
            isActive: true,
            employeeType: null,
            EventActor.System,
            _now);
        employee.ClearDomainEvents();

        _db.AddEmployee(employee);
        return employee;
    }

    private ImportProcessRow Row(int rowNumber, string newNumber, string? currentNumber = null, string? email = null) =>
        ImportProcessRow.Create(
            $"r{rowNumber}",
            rowNumber,
            _definition.SerializeRow(new ImportEmployeeNumberChangeDto(currentNumber, email is null ? null : new EmailAddress(email), newNumber)));

    private Task<CSharpFunctionalExtensions.Result<ImportPassResult>> Run(params ImportProcessRow[] rows) =>
        _definition.ExecutePass(_processId, 0, rows, isFinalChunk: true, TestContext.Current.CancellationToken);

    [Fact]
    public void Definition_AppliesTheWholeFileInOnePass_UnderTheEmployeeImportPermission()
    {
        // Arrange & Act
        var passes = _definition.Passes;

        // Assert — a row is often wrong only because of another row, so the pass must see them all
        _definition.Key.Should().Be("employee-numbers");
        _definition.Atomicity.Should().Be(ImportAtomicity.Atomic);
        passes.Should().ContainSingle().Which.Scope.Should().Be(ImportPassScope.WholeSet);
        _definition.PermissionAction.Should().Be("Import");
        _definition.PermissionResource.Should().Be("Employees");
    }

    [Fact]
    public async Task ChangeEmployeeNumbers_ChangesTheEmployeeFoundByItsCurrentNumber()
    {
        // Arrange
        var employee = AddEmployee("GEN-0001", "avery.chen@acme.example");
        var bystander = AddEmployee("GEN-0002", "blake.moreno@acme.example");

        // Act
        var result = await Run(Row(1, "E-4471", currentNumber: "GEN-0001"));

        // Assert
        var outcome = result.Value.Rows.Single();
        outcome.Failed.Should().BeFalse();
        outcome.Warning.Should().BeNull();
        outcome.CreatedEntityId.Should().Be(employee.Id);

        employee.EmployeeNumber.Should().Be("E-4471");
        var changed = employee.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<EmployeeNumberChangedEvent>().Subject;
        changed.PreviousEmployeeNumber.Should().Be("GEN-0001");
        changed.EmployeeNumber.Should().Be("E-4471");
        changed.Actor.Should().Be(EventActor.Import(SystemUser.Id));

        bystander.EmployeeNumber.Should().Be("GEN-0002");
        bystander.DomainEvents.Should().BeEmpty();
    }

    [Theory]
    [InlineData("avery.chen@acme.example")]
    [InlineData("avery.chen@acme-legacy.example")]
    public async Task ChangeEmployeeNumbers_FindsTheEmployeeByAnyOfItsWorkAddresses(string email)
    {
        // Arrange
        var employee = AddEmployee("GEN-0001", "avery.chen@acme.example", "avery.chen@acme-legacy.example");

        // Act
        var result = await Run(Row(1, "E-4471", email: email));

        // Assert
        result.Value.Rows.Single().Failed.Should().BeFalse();
        employee.EmployeeNumber.Should().Be("E-4471");
    }

    [Fact]
    public async Task ChangeEmployeeNumbers_ChangesASyncedEmployee_AndMovesItsExternalReference()
    {
        // Arrange
        var employee = AddManagedEmployee("7f3c9a12-0b4e-4d8a-9e61-2c5d8b0a7f43", "blake.moreno@acme.example");

        // Act
        var result = await Run(Row(1, "W-100", email: "blake.moreno@acme.example"));

        // Assert
        result.Value.Rows.Single().Failed.Should().BeFalse();
        employee.EmployeeNumber.Should().Be("W-100");
        employee.OwnershipInfo.ExternalId.Should().Be("W-100");
        employee.IsManagedBy(Connector.Entra, "tenant").Should().BeTrue();
    }

    [Fact]
    public async Task ChangeEmployeeNumbers_PassesWithoutAChange_WhenTheEmployeeAlreadyHasTheNumber()
    {
        // Arrange — the same file submitted a second time
        var employee = AddEmployee("E-4471", "avery.chen@acme.example");

        // Act
        var result = await Run(Row(1, "E-4471", currentNumber: "E-4471"));

        // Assert
        var outcome = result.Value.Rows.Single();
        outcome.Failed.Should().BeFalse();
        outcome.Warning.Should().Contain("nothing changed");
        outcome.CreatedEntityId.Should().Be(employee.Id);
        employee.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public async Task ChangeEmployeeNumbers_AppliesACasingChange_ThoughTheNewNumberMatchesTheEmployeeItself()
    {
        // Arrange
        var employee = AddEmployee("e-4471", "avery.chen@acme.example");

        // Act
        var result = await Run(Row(1, "E-4471", currentNumber: "e-4471"));

        // Assert
        result.Value.Rows.Single().Failed.Should().BeFalse();
        employee.EmployeeNumber.Should().Be("E-4471");
        employee.DomainEvents.Should().ContainSingle();
    }

    [Fact]
    public async Task ChangeEmployeeNumbers_RejectsARow_WhenNoEmployeeHasTheCurrentNumber()
    {
        // Arrange
        AddEmployee("GEN-0001", "avery.chen@acme.example");

        // Act
        var result = await Run(Row(1, "E-4471", currentNumber: "GEN-9999"));

        // Assert
        var outcome = result.Value.Rows.Single();
        outcome.Failed.Should().BeTrue();
        outcome.Error.Should().Contain("CurrentEmployeeNumber");
    }

    [Fact]
    public async Task ChangeEmployeeNumbers_RejectsARow_WhenNoEmployeeHasTheEmail()
    {
        // Arrange
        AddEmployee("GEN-0001", "avery.chen@acme.example");

        // Act
        var result = await Run(Row(1, "E-4471", email: "nobody@acme.example"));

        // Assert
        var outcome = result.Value.Rows.Single();
        outcome.Failed.Should().BeTrue();
        outcome.Error.Should().Contain("Email");
    }

    [Fact]
    public async Task ChangeEmployeeNumbers_RejectsARow_WhenItsNumberAndEmailNameDifferentEmployees()
    {
        // Arrange
        var first = AddEmployee("GEN-0001", "avery.chen@acme.example");
        AddEmployee("GEN-0002", "blake.moreno@acme.example");

        // Act
        var result = await Run(Row(1, "E-4471", currentNumber: "GEN-0001", email: "blake.moreno@acme.example"));

        // Assert
        var outcome = result.Value.Rows.Single();
        outcome.Failed.Should().BeTrue();
        outcome.Error.Should().Contain("different employees");
        first.EmployeeNumber.Should().Be("GEN-0001");
    }

    [Fact]
    public async Task ChangeEmployeeNumbers_RejectsEveryRow_ThatChangesTheSameEmployee()
    {
        // Arrange
        AddEmployee("GEN-0001", "avery.chen@acme.example");

        // Act — one row by number, the other by email
        var result = await Run(
            Row(1, "E-4471", currentNumber: "GEN-0001"),
            Row(2, "E-4472", email: "avery.chen@acme.example"));

        // Assert
        result.Value.Rows.Should().HaveCount(2).And.AllSatisfy(r =>
        {
            r.Failed.Should().BeTrue();
            r.Error.Should().Contain("same employee");
        });
    }

    [Fact]
    public async Task ChangeEmployeeNumbers_RejectsEveryRow_ThatGivesTheSameNewNumber()
    {
        // Arrange
        AddEmployee("GEN-0001", "avery.chen@acme.example");
        AddEmployee("GEN-0002", "blake.moreno@acme.example");
        AddEmployee("GEN-0003", "casey.ito@acme.example");

        // Act — differing only in casing, which the unique index treats as the same number
        var result = await Run(
            Row(1, "E-4471", currentNumber: "GEN-0001"),
            Row(2, "e-4471", currentNumber: "GEN-0002"),
            Row(3, "E-4473", currentNumber: "GEN-0003"));

        // Assert
        result.Value.Rows.Where(r => r.ImportId != "r3").Should().HaveCount(2).And.AllSatisfy(r =>
        {
            r.Failed.Should().BeTrue();
            r.Error.Should().Contain("same NewEmployeeNumber");
        });
        result.Value.Rows.Single(r => r.ImportId == "r3").Failed.Should().BeFalse();
    }

    [Fact]
    public async Task ChangeEmployeeNumbers_RejectsARow_WhenAnotherEmployeeHasTheNewNumber()
    {
        // Arrange
        AddEmployee("GEN-0001", "avery.chen@acme.example");
        AddEmployee("E-4471", "blake.moreno@acme.example");

        // Act
        var result = await Run(Row(1, "E-4471", currentNumber: "GEN-0001"));

        // Assert
        var outcome = result.Value.Rows.Single();
        outcome.Failed.Should().BeTrue();
        outcome.Error.Should().Contain("Another employee");
    }

    [Fact]
    public async Task ChangeEmployeeNumbers_RejectsASwap_ThoughTheFileRenumbersTheOtherEmployee()
    {
        // Arrange
        AddEmployee("A-1", "avery.chen@acme.example");
        AddEmployee("B-2", "blake.moreno@acme.example");

        // Act
        var result = await Run(
            Row(1, "B-2", currentNumber: "A-1"),
            Row(2, "A-1", currentNumber: "B-2"));

        // Assert — the unique index would decide it by the order the updates reach the database
        result.Value.Rows.Should().HaveCount(2).And.AllSatisfy(r => r.Failed.Should().BeTrue());
    }

    [Fact]
    public async Task ChangeEmployeeNumbers_RejectsARow_WhenTheNewNumberIsBlocked()
    {
        // Arrange
        AddEmployee("GEN-0001", "avery.chen@acme.example");
        _db.AddExternalEmployeeBlacklistItem(new ExternalEmployeeBlacklistItem { ObjectId = "E-4471" });

        // Act
        var result = await Run(Row(1, "E-4471", currentNumber: "GEN-0001"));

        // Assert — the people sync skips a blocked number, so the employee would drop out of it
        var outcome = result.Value.Rows.Single();
        outcome.Failed.Should().BeTrue();
        outcome.Error.Should().Contain("blocked");
    }

    [Fact]
    public async Task ChangeEmployeeNumbers_ChangesNoEmployee_WhenAnyRowFails()
    {
        // Arrange
        var good = AddEmployee("GEN-0001", "avery.chen@acme.example");

        // Act
        var result = await Run(
            Row(1, "E-4471", currentNumber: "GEN-0001"),
            Row(2, "E-4472", currentNumber: "GEN-9999"));

        // Assert — the good row is not rejected, but nothing is staged for the runner to discard
        result.Value.Rows.Single(r => r.ImportId == "r1").Failed.Should().BeFalse();
        result.Value.Rows.Single(r => r.ImportId == "r2").Failed.Should().BeTrue();
        good.EmployeeNumber.Should().Be("GEN-0001");
        good.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public async Task DescribeCreatedRecords_LinksEachRowToTheEmployeeItChanged()
    {
        // Arrange
        var employee = AddEmployee("GEN-0001", "avery.chen@acme.example");

        // Act
        var links = await _definition.DescribeCreatedRecords([employee.Id], TestContext.Current.CancellationToken);

        // Assert
        var link = links[employee.Id];
        link.Type.Should().Be(ImportRecordType.Employee);
        link.Key.Should().Be(employee.Key.ToString(System.Globalization.CultureInfo.InvariantCulture));
        link.Name.Should().Be("Avery Chen");
    }
}
