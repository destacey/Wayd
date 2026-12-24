using AwesomeAssertions;
using NodaTime;
using Wayd.Common.Application.BusinessOrganizations.Commands;
using Wayd.Common.Application.Tests.Infrastructure;

namespace Wayd.Common.Application.Tests.Sut.BusinessOrganizations.Commands;

public sealed class EndBusinessOrganizationCommandHandlerTests
{
    private static readonly LocalDate _october = new(2026, 10, 1);

    private readonly BusinessOrganizationTestHarness _harness = new();
    private readonly EndBusinessOrganizationCommandHandler _handler;

    public EndBusinessOrganizationCommandHandlerTests() => _handler = new(_harness.Scope);

    [Fact]
    public async Task Handle_EndsItAfterTheDay()
    {
        // Arrange
        var sales = _harness.Sales;

        // Act
        var result = await _handler.Handle(new EndBusinessOrganizationCommand(sales.Id, _october), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        sales.EndsOn.Should().Be(_october);
        _harness.DbContext.SaveChangesCallCount.Should().Be(1);
        _harness.DbContext.CommitCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_HandsItsRecordsToTheSuccessor()
    {
        // Arrange
        var harness = new OwnershipTestHarness();
        var (emea, apac) = (harness.Organizations.Emea, harness.Organizations.Apac);
        var ownership = harness.SetOwner(Guid.NewGuid(), apac, new LocalDate(2026, 7, 1));
        var handler = new EndBusinessOrganizationCommandHandler(harness.Organizations.Scope);

        // Act
        var refused = await handler.Handle(new EndBusinessOrganizationCommand(apac.Id, _october), TestContext.Current.CancellationToken);
        var savedWhenRefused = harness.Organizations.DbContext.SaveChangesCallCount;
        var ended = await handler.Handle(new EndBusinessOrganizationCommand(apac.Id, _october, emea.Id), TestContext.Current.CancellationToken);

        // Assert
        refused.Error.Should().Contain("still owns 1 record");
        savedWhenRefused.Should().Be(0);
        ended.IsSuccess.Should().BeTrue();
        ownership.Periods.Select(p => (p.OrganizationId, p.DateRange.End)).Should().Equal((apac.Id, _october), (emea.Id, null));
        harness.Organizations.DbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_SavesNothing_WhenItIsRefused()
    {
        // Act
        var result = await _handler.Handle(new EndBusinessOrganizationCommand(_harness.Emea.Id, _october), TestContext.Current.CancellationToken);

        // Assert
        result.Error.Should().Contain("still beneath EMEA");
        _harness.DbContext.SaveChangesCallCount.Should().Be(0);
        _harness.DbContext.CommitCallCount.Should().Be(0);
    }
}
