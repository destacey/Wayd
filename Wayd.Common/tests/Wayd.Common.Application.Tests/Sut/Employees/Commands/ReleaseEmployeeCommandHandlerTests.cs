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

public sealed class ReleaseEmployeeCommandHandlerTests
{
    // 05:00 UTC on 2 June is still 1 June in Honolulu, the test calendar's zone.
    private static readonly Instant Now = Instant.FromUtc(2026, 6, 2, 5, 0);
    private static readonly LocalDate SystemToday = new(2026, 6, 1);

    private readonly FakeWaydDbContext _dbContext = new();
    private readonly TestingDateTimeProvider _dateTimeProvider = new(new FakeClock(Now));

    private ReleaseEmployeeCommandHandler CreateHandler()
    {
        var currentUser = new Mock<ICurrentUser>();
        currentUser.Setup(u => u.GetUserId()).Returns("user-1");
        return new(_dbContext, new TestingSystemCalendar(_dateTimeProvider), currentUser.Object, _dateTimeProvider,
            NullLogger<ReleaseEmployeeCommandHandler>.Instance);
    }

    private Employee Managed()
    {
        var employee = Employee.CreateManaged(
            Connector.Workday, "acme", new PersonName("Managed", null, "M-1"), "M-1", null,
            new EmailAddress("m-1@acme.example"), null, null, null, null, true, null, EventActor.System, Now);
        employee.ClearDomainEvents();
        _dbContext.AddEmployee(employee);
        return employee;
    }

    [Fact]
    public async Task Handle_ReleasesTheEmployee_WithAnAccessEndDateOfTodayInTheSystemZone()
    {
        // Arrange
        var employee = Managed();

        // Act
        var result = await CreateHandler().Handle(new ReleaseEmployeeCommand(employee.Id, SystemToday), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        employee.OwnershipInfo.Ownership.Should().Be(Ownership.Owned);
        employee.AccessEndDate.Should().Be(SystemToday);
        employee.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<EmployeeReleasedEvent>()
            .Which.Actor.UserId.Should().Be("user-1");
        _dbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_WhenTheAccessEndDateHasPassed_ReturnsFailure_AndDoesNotSave()
    {
        // Arrange
        var employee = Managed();

        // Act
        var result = await CreateHandler().Handle(new ReleaseEmployeeCommand(employee.Id, SystemToday.PlusDays(-1)), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        employee.IsManaged.Should().BeTrue();
        _dbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_WhenTheEmployeeIsNotFound_ReturnsFailure()
    {
        // Act
        var result = await CreateHandler().Handle(new ReleaseEmployeeCommand(Guid.NewGuid(), SystemToday), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        _dbContext.SaveChangesCallCount.Should().Be(0);
    }
}
