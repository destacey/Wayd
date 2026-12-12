using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using NodaTime;
using NodaTime.Testing;
using Wayd.Common.Application.Employees.Commands;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Tests.Infrastructure;
using Wayd.Common.Domain.Employees;
using Wayd.Common.Domain.Enums;
using Wayd.Common.Domain.Enums.AppIntegrations;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.Organization;
using Wayd.Common.Models;
using Wayd.Tests.Shared;

namespace Wayd.Common.Application.Tests.Sut.Employees.Commands;

public sealed class ActivateEmployeeCommandHandlerTests
{
    // 05:00 UTC on 2 June is still 1 June in Honolulu, the test calendar's zone.
    private static readonly Instant Now = Instant.FromUtc(2026, 6, 2, 5, 0);
    private static readonly LocalDate SystemToday = new(2026, 6, 1);

    private readonly FakeWaydDbContext _dbContext = new();
    private readonly TestingDateTimeProvider _dateTimeProvider = new(new FakeClock(Now));

    private ActivateEmployeeCommandHandler CreateHandler()
    {
        var currentUser = new Mock<ICurrentUser>();
        currentUser.Setup(u => u.GetUserId()).Returns("user-1");
        return new(_dbContext, new TestingSystemCalendar(_dateTimeProvider), currentUser.Object, _dateTimeProvider,
            NullLogger<ActivateEmployeeCommandHandler>.Instance);
    }

    private Employee InactiveOwned(LocalDate? accessEndDate)
    {
        var employee = Employee.Create(
            new PersonName("Owned", null, "A-1"), "A-1", null, new EmailAddress("a-1@acme.example"),
            null, null, null, null, false, null, EventActor.System, Now, accessEndDate: accessEndDate);
        employee.ClearDomainEvents();
        _dbContext.AddEmployee(employee);
        return employee;
    }

    [Fact]
    public async Task Handle_ActivatesAnOwnedEmployee_WhoseLastDayIsTodayInTheSystemZone()
    {
        // Arrange
        var employee = InactiveOwned(SystemToday);

        // Act
        var result = await CreateHandler().Handle(new ActivateEmployeeCommand(employee.Id, null), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        employee.IsActive.Should().BeTrue("the UTC day has moved on, but the system zone's has not");
        employee.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<EmployeeActivatedEvent>();
        _dbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_WhenTheAccessEndDateHasPassed_ReturnsFailure_AndDoesNotSave()
    {
        // Arrange
        var employee = InactiveOwned(SystemToday.PlusDays(-1));

        // Act
        var result = await CreateHandler().Handle(new ActivateEmployeeCommand(employee.Id, null), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        employee.IsActive.Should().BeFalse();
        _dbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_WhenALaterAccessEndDateIsGiven_MovesItAndActivates()
    {
        // Arrange — the usual case: the access end job deactivated the employee when its date passed
        var employee = InactiveOwned(SystemToday.PlusDays(-1));

        // Act
        var result = await CreateHandler().Handle(new ActivateEmployeeCommand(employee.Id, SystemToday), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        employee.IsActive.Should().BeTrue();
        employee.AccessEndDate.Should().Be(SystemToday);
        _dbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_WhenAPeopleSyncManagesTheEmployee_ReturnsFailure()
    {
        // Arrange
        var employee = Employee.CreateManaged(
            Connector.Workday, "acme", new PersonName("Managed", null, "M-1"), "M-1", null,
            new EmailAddress("m-1@acme.example"), null, null, null, null, false, null, EventActor.System, Now);
        _dbContext.AddEmployee(employee);

        // Act
        var result = await CreateHandler().Handle(new ActivateEmployeeCommand(employee.Id, null), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        employee.IsActive.Should().BeFalse();
        _dbContext.SaveChangesCallCount.Should().Be(0);
    }
}
