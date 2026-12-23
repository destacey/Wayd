using AwesomeAssertions;
using NodaTime;
using Wayd.Common.Application.BusinessOrganizations.Commands;
using Wayd.Common.Application.Tests.Infrastructure;

namespace Wayd.Common.Application.Tests.Sut.BusinessOrganizations.Commands;

public sealed class CorrectBusinessOrganizationParentPeriodCommandHandlerTests
{
    private static readonly LocalDate _october = new(2026, 10, 1);

    private readonly BusinessOrganizationTestHarness _harness = new();
    private readonly CorrectBusinessOrganizationParentPeriodCommandHandler _handler;

    public CorrectBusinessOrganizationParentPeriodCommandHandlerTests() => _handler = new(_harness.Scope);

    [Fact]
    public async Task Handle_RewritesThePeriod()
    {
        // Arrange
        var periodId = _harness.Sales.ParentPeriods[0].Id;

        // Act
        var result = await _handler.Handle(new CorrectBusinessOrganizationParentPeriodCommand(_harness.Sales.Id, periodId, _harness.Apac.Id, _october), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var period = _harness.Sales.ParentPeriods.Should().ContainSingle().Which;
        (period.ParentId, period.DateRange.Start).Should().Be((_harness.Apac.Id, _october));
        _harness.DbContext.SaveChangesCallCount.Should().Be(1);
        _harness.DbContext.CommitCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_SavesNothing_WhenItIsRefused()
    {
        // Act
        var result = await _handler.Handle(new CorrectBusinessOrganizationParentPeriodCommand(_harness.Sales.Id, Guid.NewGuid(), _harness.Apac.Id, _october), TestContext.Current.CancellationToken);

        // Assert
        result.Error.Should().Contain("parent period was not found");
        _harness.DbContext.SaveChangesCallCount.Should().Be(0);
        _harness.DbContext.CommitCallCount.Should().Be(0);
    }
}
