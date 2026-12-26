using AwesomeAssertions;
using Wayd.Common.Application.BusinessOrganizations.Commands;
using Wayd.Common.Application.Tests.Infrastructure;

namespace Wayd.Common.Application.Tests.Sut.BusinessOrganizations.Commands;

public sealed class ReorderBusinessOrganizationTypesCommandHandlerTests
{
    private readonly BusinessOrganizationTestHarness _harness = new();
    private readonly ReorderBusinessOrganizationTypesCommandHandler _handler;

    public ReorderBusinessOrganizationTypesCommandHandlerTests() => _handler = new(_harness.Scope);

    [Fact]
    public async Task Handle_OrdersEveryType_AndRefusesAListMissingAnInactiveOne()
    {
        // Arrange
        var division = _harness.AddType("Division");
        var unit = _harness.AddType("Unit", isActive: false);

        // Act
        var missing = await _handler.Handle(new ReorderBusinessOrganizationTypesCommand([division.Id]), TestContext.Current.CancellationToken);
        var result = await _handler.Handle(new ReorderBusinessOrganizationTypesCommand([unit.Id, division.Id]), TestContext.Current.CancellationToken);

        // Assert
        missing.IsFailure.Should().BeTrue();
        result.IsSuccess.Should().BeTrue();
        (unit.Order, division.Order).Should().Be((0, 1));
        _harness.DbContext.SaveChangesCallCount.Should().Be(1);
        _harness.DbContext.CommitCallCount.Should().Be(1);
    }
}
