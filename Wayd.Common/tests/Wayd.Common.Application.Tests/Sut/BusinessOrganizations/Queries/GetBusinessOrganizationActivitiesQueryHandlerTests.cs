using AwesomeAssertions;
using Wayd.Common.Application.Activities;
using Wayd.Common.Application.Activities.Dtos;
using Wayd.Common.Application.BusinessOrganizations.Queries;
using Wayd.Common.Application.Models;
using Wayd.Common.Application.Tests.Infrastructure;

namespace Wayd.Common.Application.Tests.Sut.BusinessOrganizations.Queries;

public sealed class GetBusinessOrganizationActivitiesQueryHandlerTests
{
    private readonly BusinessOrganizationTestHarness _harness = new();
    private readonly Mock<IActivityLogReader> _reader = new();
    private readonly GetBusinessOrganizationActivitiesQueryHandler _handler;

    public GetBusinessOrganizationActivitiesQueryHandlerTests() => _handler = new(_harness.DbContext, _reader.Object);

    private static ActivityLogDto Entry(Guid aggregateId, bool isRelated) => new()
    {
        EventType = "BusinessOrganizationMovedEvent",
        DomainArea = "BusinessOrganizations",
        AggregateType = "BusinessOrganization",
        AggregateId = aggregateId,
        IsRelated = isRelated,
        EventVersion = "1.0",
        Payload = "{}",
    };

    [Fact]
    public async Task Handle_NamesTheOrganizationARelatedEntryWasRaisedOn()
    {
        // Arrange — one of the related organizations has been deleted since
        var paging = new PageRequest(1, 25);
        _reader
            .Setup(r => r.Read(_harness.Emea.Id, "BusinessOrganization", paging, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PagedResponse<ActivityLogDto>(
                [Entry(_harness.Emea.Id, false), Entry(_harness.Sales.Id, true), Entry(Guid.NewGuid(), true)], 3, 1, 25));

        // Act
        var result = await _handler.Handle(
            new GetBusinessOrganizationActivitiesQuery(new IdOrKey(_harness.Emea.Key.ToString()), paging), TestContext.Current.CancellationToken);

        // Assert
        result.Value!.Items.Select(a => a.RaisedOn?.Name).Should().Equal(null, "SALES", null);
    }

    [Fact]
    public async Task Handle_ReturnsNull_WhenTheOrganizationDoesNotExist()
    {
        // Act
        var result = await _handler.Handle(
            new GetBusinessOrganizationActivitiesQuery(new IdOrKey("999"), new PageRequest()), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeNull();
        _reader.VerifyNoOtherCalls();
    }
}
