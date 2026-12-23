using AwesomeAssertions;
using NodaTime;
using Wayd.Common.Application.BusinessOrganizations.Queries;
using Wayd.Common.Application.Tests.Infrastructure;
using Wayd.Common.Domain.BusinessOrganizations;
using Wayd.Common.Domain.Events;

namespace Wayd.Common.Application.Tests.Sut.BusinessOrganizations.Queries;

public sealed class GetBusinessOrganizationTreeQueryHandlerTests
{
    private static readonly LocalDate _october = new(2026, 10, 1);

    private readonly BusinessOrganizationTestHarness _harness = new();
    private readonly GetBusinessOrganizationTreeQueryHandler _handler;

    public GetBusinessOrganizationTreeQueryHandlerTests() => _handler = new(_harness.DbContext, _harness.SystemCalendar);

    [Fact]
    public async Task Handle_ShowsTheTreeOnTheDayAsked_EachParentBeforeItsChildren()
    {
        // Arrange — SALES moves to APAC in October
        _harness.Sales.Move(_harness.Tree.Tree, _harness.Apac.Id, _october, EventActor.System, _harness.DateTimeProvider.Now);

        // Act
        var today = await _handler.Handle(new GetBusinessOrganizationTreeQuery(null), TestContext.Current.CancellationToken);
        var october = await _handler.Handle(new GetBusinessOrganizationTreeQuery(_october), TestContext.Current.CancellationToken);

        // Assert
        today.AsAt.Should().Be(BusinessOrganizationTestHarness.Today);
        today.MaxLevels.Should().Be(BusinessOrganizationTree.MaxLevels);
        today.Organizations.Select(o => (o.Code, o.Level, o.ParentId)).Should().Equal(
            ("COMPANY", 1, null), ("APAC", 2, _harness.Root.Id), ("EMEA", 2, _harness.Root.Id), ("SALES", 3, _harness.Emea.Id));
        october.AsAt.Should().Be(_october);
        october.Organizations.Select(o => o.Code).Should().Equal("COMPANY", "APAC", "SALES", "EMEA");
    }

    [Fact]
    public async Task Handle_ShowsOnlyTheRoot_BeforeAnythingElseStarts()
    {
        // Act
        var result = await _handler.Handle(new GetBusinessOrganizationTreeQuery(new LocalDate(2025, 12, 31)), TestContext.Current.CancellationToken);

        // Assert
        result.Organizations.Should().ContainSingle().Which.Id.Should().Be(_harness.Root.Id);
    }
}
