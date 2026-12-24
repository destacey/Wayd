using AwesomeAssertions;
using NodaTime;
using Wayd.Common.Application.BusinessOrganizations.Ownership.Dtos;
using Wayd.Common.Application.BusinessOrganizations.Ownership.Queries;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Tests.Infrastructure;

namespace Wayd.Common.Application.Tests.Sut.BusinessOrganizations.Ownership.Queries;

public sealed class GetRecordOwnerDetailsQueryHandlerTests
{
    private static readonly LocalDate _january = new(2026, 1, 1);
    private static readonly LocalDate _july = new(2026, 7, 1);

    private readonly OwnershipTestHarness _harness = new();
    private readonly GetRecordOwnerDetailsQueryHandler _sut;

    public GetRecordOwnerDetailsQueryHandlerTests()
    {
        var dispatcher = new Mock<IDispatcher>();
        dispatcher
            .Setup(d => d.Send(It.IsAny<GetRecordOwnersQuery>(), It.IsAny<CancellationToken>()))
            .Returns((GetRecordOwnersQuery query, CancellationToken ct) => _harness.OwnersHandler.Handle(query, ct));
        _sut = new(_harness.Organizations.DbContext, _harness.Subjects, dispatcher.Object, _harness.Organizations.SystemCalendar);
    }

    private async Task<RecordOwnerDetailsDto?> Read(Guid crewId, LocalDate? asAt = null) =>
        (await _sut.Handle(new GetRecordOwnerDetailsQuery(OwnershipTestHarness.Crew.Key, crewId, asAt), TestContext.Current.CancellationToken)).Value;

    [Fact]
    public async Task Handle_GivesTheOwnerToday_AndEveryPeriodSetOnTheRecord()
    {
        // Arrange
        var crew = Guid.NewGuid();
        _harness.SetOwner(crew, _harness.Organizations.Emea, _january);
        _harness.SetOwner(crew, _harness.Organizations.Apac, _july);

        // Act
        var today = await Read(crew);
        var later = await Read(crew, _july);

        // Assert
        today!.AsAt.Should().Be(BusinessOrganizationTestHarness.Today);
        today.Owner.Code.Should().Be("EMEA");
        today.SetOn!.SubjectId.Should().Be(crew);
        today.IsInherited.Should().BeFalse();
        today.Periods.Select(p => (p.Organization.Code, p.Start, p.End)).Should().Equal(
            ("EMEA", _january, _july.PlusDays(-1)), ("APAC", _july, null));
        later!.Owner.Code.Should().Be("APAC");
    }

    [Fact]
    public async Task Handle_NamesTheRecordAnOwnerIsInheritedFrom()
    {
        // Arrange — the crew keeps an owner of its own that does not count beneath a parent
        Guid parent = Guid.NewGuid(), child = Guid.NewGuid();
        _harness.Crews.PutBeneath(child, OwnershipTestHarness.Crew, parent, _january);
        _harness.SetOwner(parent, _harness.Organizations.Emea, _january);
        _harness.SetOwner(child, _harness.Organizations.Apac, _january);

        // Act
        var details = await Read(child);

        // Assert
        details!.Owner.Code.Should().Be("EMEA");
        details.SetOn.Should().Be(new RecordOwnerSourceDto(OwnershipTestHarness.Crew.Key, parent, "Record"));
        details.IsInherited.Should().BeTrue();
        details.Periods.Should().ContainSingle().Which.Organization.Code.Should().Be("APAC");
    }

    [Fact]
    public async Task Handle_GivesTheRoot_WhenNoneIsSet()
    {
        // Act
        var details = await Read(Guid.NewGuid());

        // Assert
        details!.Owner.Id.Should().Be(_harness.Organizations.Root.Id);
        details.SetOn.Should().BeNull();
        details.Periods.Should().BeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_TellsWhetherTheCallerMaySetTheOwner(bool canAssign)
    {
        // Arrange
        _harness.Crews.Access = new("Record", canAssign);

        // Act
        var details = await Read(Guid.NewGuid());

        // Assert
        details!.CanAssign.Should().Be(canAssign);
    }

    [Fact]
    public async Task Handle_IsNull_ForARecordTheCallerCannotRead()
    {
        // Arrange
        _harness.Crews.Access = null;

        // Act
        var details = await Read(Guid.NewGuid());

        // Assert
        details.Should().BeNull();
    }

    [Fact]
    public async Task Handle_Fails_ForAKindOfRecordThatCannotBeOwned()
    {
        // Act
        var result = await _sut.Handle(new GetRecordOwnerDetailsQuery("test.ownership.unknown", Guid.NewGuid()), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
    }
}
