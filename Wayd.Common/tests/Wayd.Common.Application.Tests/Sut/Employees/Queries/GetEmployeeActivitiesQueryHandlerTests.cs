using AwesomeAssertions;
using Wayd.Common.Application.Activities;
using Wayd.Common.Application.Activities.Dtos;
using Wayd.Common.Application.Employees.Queries;
using Wayd.Common.Application.Models;
using Wayd.Common.Application.Tests.Infrastructure;
using Wayd.Common.Domain.Tests.Data;

namespace Wayd.Common.Application.Tests.Sut.Employees.Queries;

public sealed class GetEmployeeActivitiesQueryHandlerTests : IDisposable
{
    private readonly FakeWaydDbContext _dbContext = new();
    private readonly Mock<IActivityLogReader> _activityLogReader = new();
    private readonly GetEmployeeActivitiesQueryHandler _handler;

    public GetEmployeeActivitiesQueryHandlerTests()
    {
        _handler = new GetEmployeeActivitiesQueryHandler(_dbContext, _activityLogReader.Object);
    }

    [Fact]
    public async Task Handle_ReturnsNull_WhenEmployeeDoesNotExist()
    {
        // Act
        var result = await _handler.Handle(
            new GetEmployeeActivitiesQuery(new IdOrKey(Guid.NewGuid().ToString()), new PageRequest()),
            TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeNull();
        _activityLogReader.Verify(
            r => r.Read(It.IsAny<Guid>(), It.IsAny<string?>(), It.IsAny<PageRequest?>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_ReadsTheEmployeesActivity_ByIdOrKey(bool byKey)
    {
        // Arrange
        var employee = new EmployeeFaker().Generate();
        _dbContext.AddEmployee(employee);

        var paging = new PageRequest(2, 25);
        var expected = new PagedResponse<ActivityLogDto>([], 0, 2, 25);
        _activityLogReader
            .Setup(r => r.Read(employee.Id, "Employee", paging, It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        var idOrKey = new IdOrKey(byKey ? employee.Key.ToString() : employee.Id.ToString());

        // Act
        var result = await _handler.Handle(new GetEmployeeActivitiesQuery(idOrKey, paging), TestContext.Current.CancellationToken);

        // Assert
        result.Value.Should().BeSameAs(expected);
    }

    public void Dispose() => _dbContext.Dispose();
}
