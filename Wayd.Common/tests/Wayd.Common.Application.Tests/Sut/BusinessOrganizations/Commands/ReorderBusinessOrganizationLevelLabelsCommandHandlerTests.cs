using AwesomeAssertions;
using Wayd.Common.Application.BusinessOrganizations.Commands;
using Wayd.Common.Application.Tests.Infrastructure;

namespace Wayd.Common.Application.Tests.Sut.BusinessOrganizations.Commands;

public sealed class ReorderBusinessOrganizationLevelLabelsCommandHandlerTests
{
    private readonly BusinessOrganizationTestHarness _harness = new();
    private readonly ReorderBusinessOrganizationLevelLabelsCommandHandler _handler;

    public ReorderBusinessOrganizationLevelLabelsCommandHandlerTests() => _handler = new(_harness.Scope);

    [Fact]
    public async Task Handle_OrdersEveryLabel_AndRefusesAListMissingAnInactiveOne()
    {
        // Arrange
        var division = _harness.AddLabel("Division");
        var unit = _harness.AddLabel("Unit", isActive: false);

        // Act
        var missing = await _handler.Handle(new ReorderBusinessOrganizationLevelLabelsCommand([division.Id]), TestContext.Current.CancellationToken);
        var result = await _handler.Handle(new ReorderBusinessOrganizationLevelLabelsCommand([unit.Id, division.Id]), TestContext.Current.CancellationToken);

        // Assert
        missing.IsFailure.Should().BeTrue();
        result.IsSuccess.Should().BeTrue();
        (unit.Order, division.Order).Should().Be((0, 1));
        _harness.DbContext.SaveChangesCallCount.Should().Be(1);
        _harness.DbContext.CommitCallCount.Should().Be(1);
    }
}
