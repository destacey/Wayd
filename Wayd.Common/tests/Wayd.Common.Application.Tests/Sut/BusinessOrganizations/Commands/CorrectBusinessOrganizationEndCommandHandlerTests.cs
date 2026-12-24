using AwesomeAssertions;
using NodaTime;
using Wayd.Common.Application.BusinessOrganizations.Commands;
using Wayd.Common.Application.Tests.Infrastructure;

namespace Wayd.Common.Application.Tests.Sut.BusinessOrganizations.Commands;

public sealed class CorrectBusinessOrganizationEndCommandHandlerTests
{
    private static readonly LocalDate _october = new(2026, 10, 1);

    private readonly BusinessOrganizationTestHarness _harness = new();
    private readonly CorrectBusinessOrganizationEndCommandHandler _handler;

    public CorrectBusinessOrganizationEndCommandHandlerTests() => _handler = new(_harness.Scope);

    [Fact]
    public async Task Handle_RewritesTheLastDay()
    {
        // Arrange
        var sales = _harness.Add("OLD", end: _october.PlusDays(-7));

        // Act
        var result = await _handler.Handle(new CorrectBusinessOrganizationEndCommand(sales.Id, _october), TestContext.Current.CancellationToken);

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
        var closing = harness.Organizations.Add("CLOSING");
        var ownership = harness.SetOwner(Guid.NewGuid(), closing, new LocalDate(2026, 7, 1));
        var (emea, apac) = (harness.Organizations.Emea, harness.Organizations.Apac);
        var ct = TestContext.Current.CancellationToken;
        await new EndBusinessOrganizationCommandHandler(harness.Organizations.Scope).Handle(new EndBusinessOrganizationCommand(closing.Id, _october, emea.Id), ct);

        // Act
        var result = await new CorrectBusinessOrganizationEndCommandHandler(harness.Organizations.Scope)
            .Handle(new CorrectBusinessOrganizationEndCommand(closing.Id, _october.PlusDays(-7), apac.Id), ct);

        // Assert
        result.IsSuccess.Should().BeTrue();
        ownership.Periods.Select(p => (p.OrganizationId, p.DateRange.End)).Should().Equal(
            (closing.Id, _october.PlusDays(-7)), (apac.Id, _october), (emea.Id, null));
    }

    [Fact]
    public async Task Handle_SavesNothing_WhenItIsRefused()
    {
        // Act
        var result = await _handler.Handle(new CorrectBusinessOrganizationEndCommand(_harness.Emea.Id, _october), TestContext.Current.CancellationToken);

        // Assert
        result.Error.Should().Contain("no end to correct");
        _harness.DbContext.SaveChangesCallCount.Should().Be(0);
        _harness.DbContext.CommitCallCount.Should().Be(0);
    }
}
