using AwesomeAssertions;
using NodaTime;
using Wayd.Common.Application.BusinessOrganizations.Queries;
using Wayd.Common.Application.Models;
using Wayd.Common.Application.Tests.Infrastructure;
using Wayd.Common.Domain.BusinessOrganizations;
using Wayd.Common.Domain.Events;

namespace Wayd.Common.Application.Tests.Sut.BusinessOrganizations.Queries;

public sealed class GetBusinessOrganizationQueryHandlerTests
{
    private static readonly LocalDate _october = new(2026, 10, 1);

    private readonly BusinessOrganizationTestHarness _harness = new();
    private readonly GetBusinessOrganizationQueryHandler _handler;

    public GetBusinessOrganizationQueryHandlerTests() => _handler = new(_harness.DbContext, _harness.SystemCalendar);

    [Fact]
    public async Task Handle_ShowsItsPlaceTodayAndEveryParent()
    {
        // Arrange
        var label = _harness.AddLabel("Department");
        _harness.Sales.UpdateDetails("SALES", _harness.Sales.Code, "Sells", label.Id, EventActor.System, _harness.DateTimeProvider.Now);
        _harness.Sales.Move(_harness.Tree.Tree, _harness.Apac.Id, _october, EventActor.System, _harness.DateTimeProvider.Now);

        // Act
        var sales = await _handler.Handle(new GetBusinessOrganizationQuery(new IdOrKey(_harness.Sales.Key.ToString())), TestContext.Current.CancellationToken);
        var apac = await _handler.Handle(new GetBusinessOrganizationQuery(new IdOrKey(_harness.Apac.Id.ToString())), TestContext.Current.CancellationToken);

        // Assert
        sales.Should().NotBeNull();
        (sales!.Level, sales.LevelLabel, sales.State).Should().Be((3, "Department", BusinessOrganizationState.Active));
        sales.Ancestors.Select(a => a.Code).Should().Equal("COMPANY", "EMEA");
        sales.ParentPeriods.Select(p => (p.Parent.Code, p.End)).Should().Equal(("EMEA", _october.PlusDays(-1)), ("APAC", null));
        sales.CanBeDeleted.Should().BeTrue();
        apac!.Children.Should().BeEmpty();
        apac.CanBeDeleted.Should().BeFalse("SALES is planned to be beneath it");
    }

    [Fact]
    public async Task Handle_CannotBeDeleted_OnceItHasOwnedARecord()
    {
        // Arrange
        var harness = new OwnershipTestHarness();
        var crew = Guid.NewGuid();
        harness.SetOwner(crew, harness.Organizations.Apac, new LocalDate(2026, 2, 1));
        harness.SetOwner(crew, harness.Organizations.Emea, new LocalDate(2026, 3, 1));
        var handler = new GetBusinessOrganizationQueryHandler(harness.Organizations.DbContext, harness.Organizations.SystemCalendar);

        // Act
        var apac = await handler.Handle(new GetBusinessOrganizationQuery(new IdOrKey(harness.Organizations.Apac.Id.ToString())), TestContext.Current.CancellationToken);

        // Assert
        apac!.CanBeDeleted.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_HasNoLevel_BeforeItStarts()
    {
        // Arrange
        var next = _harness.Add("NEXT", start: _october);

        // Act
        var result = await _handler.Handle(new GetBusinessOrganizationQuery(new IdOrKey(next.Id.ToString())), TestContext.Current.CancellationToken);

        // Assert
        result!.Level.Should().BeNull();
        result.Ancestors.Should().BeEmpty();
        result.State.Should().Be(BusinessOrganizationState.Planned);
    }

    [Fact]
    public async Task Handle_TheRootCannotBeDeleted_AndAnUnknownKeyIsNull()
    {
        // Act
        var root = await _handler.Handle(new GetBusinessOrganizationQuery(new IdOrKey(_harness.Root.Id.ToString())), TestContext.Current.CancellationToken);
        var unknown = await _handler.Handle(new GetBusinessOrganizationQuery(new IdOrKey("999")), TestContext.Current.CancellationToken);

        // Assert
        (root!.Level, root.CanBeDeleted).Should().Be((1, false));
        root.ParentPeriods.Should().BeEmpty();
        unknown.Should().BeNull();
    }
}
