using AwesomeAssertions;
using NodaTime;
using Wayd.Common.Application.BusinessOrganizations.Queries;
using Wayd.Common.Application.Tests.Infrastructure;
using Wayd.Common.Domain.BusinessOrganizations;

namespace Wayd.Common.Application.Tests.Sut.BusinessOrganizations.Queries;

public sealed class GetBusinessOrganizationsQueryHandlerTests
{
    private readonly BusinessOrganizationTestHarness _harness = new();
    private readonly GetBusinessOrganizationsQueryHandler _handler;

    public GetBusinessOrganizationsQueryHandlerTests() => _handler = new(_harness.DbContext, _harness.SystemCalendar);

    [Fact]
    public async Task Handle_ListsPlannedAndActive_AndEndedOnlyWhenAsked()
    {
        // Arrange — the system day is a day behind the UTC one, so one that ends today is still active
        _harness.Add("ENDED", end: BusinessOrganizationTestHarness.Today.PlusDays(-1));
        _harness.Add("LAST", end: BusinessOrganizationTestHarness.Today);
        _harness.Add("NEXT", start: BusinessOrganizationTestHarness.Today.PlusDays(1));

        // Act
        var current = await _handler.Handle(new GetBusinessOrganizationsQuery(IncludeEnded: false), TestContext.Current.CancellationToken);
        var all = await _handler.Handle(new GetBusinessOrganizationsQuery(IncludeEnded: true), TestContext.Current.CancellationToken);

        // Assert
        current.Select(o => (o.Code, o.State)).Should().Equal(
            ("APAC", BusinessOrganizationState.Active),
            ("COMPANY", BusinessOrganizationState.Active),
            ("EMEA", BusinessOrganizationState.Active),
            ("LAST", BusinessOrganizationState.Active),
            ("NEXT", BusinessOrganizationState.Planned),
            ("SALES", BusinessOrganizationState.Active));
        current.Single(o => o.Code == "SALES").Parent!.Code.Should().Be("EMEA");
        current.Single(o => o.Code == "NEXT").Parent.Should().BeNull();
        all.Single(o => o.Code == "ENDED").State.Should().Be(BusinessOrganizationState.Ended);
        all.Should().HaveCount(7);
    }
}
