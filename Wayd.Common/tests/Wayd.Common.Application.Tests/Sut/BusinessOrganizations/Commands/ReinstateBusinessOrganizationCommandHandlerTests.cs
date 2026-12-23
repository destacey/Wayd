using AwesomeAssertions;
using NodaTime;
using Wayd.Common.Application.BusinessOrganizations.Commands;
using Wayd.Common.Application.Tests.Infrastructure;

namespace Wayd.Common.Application.Tests.Sut.BusinessOrganizations.Commands;

public sealed class ReinstateBusinessOrganizationCommandHandlerTests
{
    private readonly BusinessOrganizationTestHarness _harness = new();
    private readonly ReinstateBusinessOrganizationCommandHandler _handler;

    public ReinstateBusinessOrganizationCommandHandlerTests() => _handler = new(_harness.Scope);

    [Fact]
    public async Task Handle_TakesBackItsEnd()
    {
        // Arrange
        var ended = _harness.Add("OLD", end: new LocalDate(2026, 10, 1));

        // Act
        var result = await _handler.Handle(new ReinstateBusinessOrganizationCommand(ended.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        ended.EndsOn.Should().BeNull();
        _harness.DbContext.SaveChangesCallCount.Should().Be(1);
        _harness.DbContext.CommitCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_SavesNothing_WhenItIsRefused()
    {
        // Act
        var result = await _handler.Handle(new ReinstateBusinessOrganizationCommand(_harness.Sales.Id), TestContext.Current.CancellationToken);

        // Assert
        result.Error.Should().Contain("no end to take back");
        _harness.DbContext.SaveChangesCallCount.Should().Be(0);
        _harness.DbContext.CommitCallCount.Should().Be(0);
    }
}
