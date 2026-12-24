using AwesomeAssertions;
using NodaTime;
using Wayd.Common.Application.BusinessOrganizations.Ownership;
using Wayd.Common.Application.BusinessOrganizations.Ownership.Commands;
using Wayd.Common.Application.Tests.Infrastructure;

namespace Wayd.Common.Application.Tests.Sut.BusinessOrganizations.Ownership.Commands;

public sealed class CorrectRecordOwnerPeriodCommandHandlerTests
{
    private static readonly LocalDate _april = new(2026, 4, 1);
    private static readonly LocalDate _july = new(2026, 7, 1);

    private readonly OwnershipTestHarness _harness = new();
    private readonly CorrectRecordOwnerPeriodCommandHandler _handler;
    private readonly Guid _crew = Guid.NewGuid();

    public CorrectRecordOwnerPeriodCommandHandlerTests() => _handler = new(_harness.Scope);

    private Task<CSharpFunctionalExtensions.Result> Correct(Guid crewId, Guid periodId, Guid organizationId, LocalDate start) =>
        _handler.Handle(new CorrectRecordOwnerPeriodCommand(OwnershipTestHarness.Crew.Key, crewId, periodId, organizationId, start), TestContext.Current.CancellationToken);

    [Fact]
    public async Task Handle_RewritesThePeriod()
    {
        // Arrange
        var ownership = _harness.SetOwner(_crew, _harness.Organizations.Emea, _july);

        // Act
        var result = await Correct(_crew, ownership.Periods[0].Id, _harness.Organizations.Apac.Id, _april);

        // Assert
        result.IsSuccess.Should().BeTrue();
        ownership.Periods.Select(p => (p.OrganizationId, p.DateRange.Start)).Should().Equal((_harness.Organizations.Apac.Id, _april));
        _harness.Organizations.DbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_CorrectsAnOwnerWhosePeriodStartsBeneathAParent_ButMovesNoStartThere()
    {
        // Arrange — the crew was given a parent for the spring after its owner was set
        var ownership = _harness.SetOwner(_crew, _harness.Organizations.Emea, _april);
        _harness.Crews.PutBeneath(_crew, OwnershipTestHarness.Crew, Guid.NewGuid(), _april, _july);

        // Act
        var newStart = await Correct(_crew, ownership.Periods[0].Id, _harness.Organizations.Emea.Id, _july);
        var newOwner = await Correct(_crew, ownership.Periods[0].Id, _harness.Organizations.Apac.Id, _april);

        // Assert
        newStart.Error.Should().Be(RecordOwnershipErrors.HasParent);
        newOwner.IsSuccess.Should().BeTrue();
        _harness.Organizations.DbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_TakesAChangeBack_WhateverStartIsGiven()
    {
        // Arrange — the start is discarded with the period, so a parent on that day is no reason to refuse
        _harness.SetOwner(_crew, _harness.Organizations.Emea, _april);
        var ownership = _harness.SetOwner(_crew, _harness.Organizations.Apac, _july);
        _harness.Crews.PutBeneath(_crew, OwnershipTestHarness.Crew, Guid.NewGuid(), _july.PlusDays(5));

        // Act
        var result = await Correct(_crew, ownership.Periods[1].Id, _harness.Organizations.Emea.Id, _july.PlusDays(9));

        // Assert
        result.IsSuccess.Should().BeTrue();
        ownership.Periods.Should().ContainSingle().Which.OrganizationId.Should().Be(_harness.Organizations.Emea.Id);
    }

    [Fact]
    public async Task Handle_ReportsAPeriodThatIsNotTheRecords_AsNotFound()
    {
        // Arrange
        var others = _harness.SetOwner(Guid.NewGuid(), _harness.Organizations.Emea, _july);
        _harness.SetOwner(_crew, _harness.Organizations.Emea, _july);

        // Act
        var anothers = await Correct(_crew, others.Periods[0].Id, _harness.Organizations.Apac.Id, _july);
        var noOwnership = await Correct(Guid.NewGuid(), others.Periods[0].Id, _harness.Organizations.Apac.Id, _july);

        // Assert
        RecordOwnershipErrors.IsNotFound(anothers.Error).Should().BeTrue();
        RecordOwnershipErrors.IsNotFound(noOwnership.Error).Should().BeTrue();
        _harness.Organizations.DbContext.SaveChangesCallCount.Should().Be(0);
    }
}
