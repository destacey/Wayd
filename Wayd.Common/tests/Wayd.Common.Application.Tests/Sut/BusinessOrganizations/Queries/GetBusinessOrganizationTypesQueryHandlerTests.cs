using AwesomeAssertions;
using Wayd.Common.Application.BusinessOrganizations.Queries;
using Wayd.Common.Application.Tests.Infrastructure;
using Wayd.Common.Domain.Events;

namespace Wayd.Common.Application.Tests.Sut.BusinessOrganizations.Queries;

public sealed class GetBusinessOrganizationTypesQueryHandlerTests
{
    private readonly BusinessOrganizationTestHarness _harness = new();
    private readonly GetBusinessOrganizationTypesQueryHandler _handler;

    public GetBusinessOrganizationTypesQueryHandlerTests() => _handler = new(_harness.DbContext);

    [Fact]
    public async Task Handle_ListsTypesInOrder_WithHowManyOrganizationsHaveEach()
    {
        // Arrange
        var division = _harness.AddType("Division");
        _harness.AddType("Old", isActive: false);
        _harness.AddType("Department");
        _harness.Emea.UpdateDetails("EMEA", _harness.Emea.Code, null, division.Id, EventActor.System, _harness.DateTimeProvider.Now);

        // Act
        var active = await _handler.Handle(new GetBusinessOrganizationTypesQuery(IncludeInactive: false), TestContext.Current.CancellationToken);
        var all = await _handler.Handle(new GetBusinessOrganizationTypesQuery(IncludeInactive: true), TestContext.Current.CancellationToken);

        // Assert
        active.Select(l => (l.Name, l.OrganizationCount)).Should().Equal(("Division", 1), ("Department", 0));
        all.Select(l => l.Name).Should().Equal("Division", "Old", "Department");
    }
}
