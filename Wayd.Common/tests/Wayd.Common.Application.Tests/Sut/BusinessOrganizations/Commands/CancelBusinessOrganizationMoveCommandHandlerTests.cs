using AwesomeAssertions;
using NodaTime;
using Wayd.Common.Application.BusinessOrganizations.Commands;
using Wayd.Common.Application.Tests.Infrastructure;

namespace Wayd.Common.Application.Tests.Sut.BusinessOrganizations.Commands;

public sealed class CancelBusinessOrganizationMoveCommandHandlerTests
{
    private static readonly LocalDate _october = new(2026, 10, 1);

    private readonly BusinessOrganizationTestHarness _harness = new();
    private readonly CancelBusinessOrganizationMoveCommandHandler _handler;

    public CancelBusinessOrganizationMoveCommandHandlerTests() => _handler = new(_harness.Scope);

    [Fact]
    public async Task Handle_RemovesTheMove()
    {
        // Arrange
        _harness.Sales.Move(_harness.Tree.Tree, _harness.Apac.Id, _october, Wayd.Common.Domain.Events.EventActor.System, _harness.DateTimeProvider.Now);
        var periodId = _harness.Sales.ParentPeriods[1].Id;

        // Act
        var result = await _handler.Handle(new CancelBusinessOrganizationMoveCommand(_harness.Sales.Id, periodId), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _harness.Sales.ParentPeriods.Should().ContainSingle().Which.ParentId.Should().Be(_harness.Emea.Id);
        _harness.DbContext.SaveChangesCallCount.Should().Be(1);
        _harness.DbContext.CommitCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_SavesNothing_WhenItIsRefused()
    {
        // Act
        var result = await _handler.Handle(new CancelBusinessOrganizationMoveCommand(_harness.Sales.Id, _harness.Sales.ParentPeriods[0].Id), TestContext.Current.CancellationToken);

        // Assert
        result.Error.Should().Contain("not a move");
        _harness.DbContext.SaveChangesCallCount.Should().Be(0);
        _harness.DbContext.CommitCallCount.Should().Be(0);
    }
}
