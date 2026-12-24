using AwesomeAssertions;
using NodaTime;
using Wayd.Common.Application.BusinessOrganizations.Ownership;
using Wayd.Common.Application.BusinessOrganizations.Ownership.Queries;
using Wayd.Common.Application.Tests.Infrastructure;
using Wayd.Common.Domain.BusinessOrganizations;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Tests.Data;

namespace Wayd.Common.Application.Tests.Sut.BusinessOrganizations.Ownership.Queries;

/// <summary>
/// The reorganisations ownership has to answer for: records and organizations changing places over a year, read back as
/// who owned what on each day.
/// </summary>
public sealed class GetRecordOwnersQueryHandlerTests
{
    private static readonly LocalDate _january = new(2026, 1, 1);
    private static readonly LocalDate _april = new(2026, 4, 1);
    private static readonly LocalDate _july = new(2026, 7, 1);
    private static readonly LocalDate _october = new(2026, 10, 1);
    private static readonly LocalDate _yearEnd = new(2026, 12, 31);

    private readonly OwnershipTestHarness _harness = new();
    private readonly Guid _crew = Guid.NewGuid();
    private readonly Guid _parent = Guid.NewGuid();

    private BusinessOrganization Emea => _harness.Organizations.Emea;
    private BusinessOrganization Apac => _harness.Organizations.Apac;

    private Task<(string Code, LocalDate Start, LocalDate End, Guid? SetOn)[]> OwnersOfTheYear(Guid crewId) =>
        _harness.Owners(OwnershipTestHarness.Crew, crewId, _january, _yearEnd);

    [Fact]
    public async Task ARecordNobodyAssigned_BelongsToTheRoot()
    {
        // Act
        var owners = await OwnersOfTheYear(_crew);

        // Assert
        owners.Should().Equal(("COMPANY", _january, _yearEnd, null));
    }

    [Fact]
    public async Task AnOwnerSetFromADay_LeavesTheDaysBeforeWithTheRoot()
    {
        // Arrange
        _harness.SetOwner(_crew, Emea, _april);
        _harness.SetOwner(_crew, Apac, _october);

        // Act
        var owners = await OwnersOfTheYear(_crew);

        // Assert
        owners.Should().Equal(
            ("COMPANY", _january, _april.PlusDays(-1), null),
            ("EMEA", _april, _october.PlusDays(-1), _crew),
            ("APAC", _october, _yearEnd, _crew));
    }

    [Fact]
    public async Task ARecordBeneathAnother_HasItsParentsOwner_ThroughEveryLevel()
    {
        // Arrange — the parent changes owner while the job and its crew stay where they are
        var job = Guid.NewGuid();
        _harness.Jobs.PutBeneath(job, OwnershipTestHarness.Crew, _crew);
        _harness.Crews.PutBeneath(_crew, OwnershipTestHarness.Crew, _parent, _january);
        _harness.SetOwner(_parent, Emea, _january);
        _harness.SetOwner(_parent, Apac, _july);

        // Act
        var owners = await _harness.Owners(OwnershipTestHarness.Job, job, _january, _yearEnd);

        // Assert
        owners.Should().Equal(
            ("EMEA", _january, _july.PlusDays(-1), _parent),
            ("APAC", _july, _yearEnd, _parent));
    }

    [Fact]
    public async Task ATeamThatJoinsAParentAndLeavesAgain_InheritsMeanwhile_AndThenHasItsOwnOwnerBack()
    {
        // Arrange
        _harness.SetOwner(_crew, Emea, _january);
        _harness.SetOwner(_parent, Apac, _january);
        _harness.Crews.PutBeneath(_crew, OwnershipTestHarness.Crew, _parent, _april, _october.PlusDays(-1));

        // Act
        var owners = await OwnersOfTheYear(_crew);

        // Assert
        owners.Should().Equal(
            ("EMEA", _january, _april.PlusDays(-1), _crew),
            ("APAC", _april, _october.PlusDays(-1), _parent),
            ("EMEA", _october, _yearEnd, _crew));
    }

    [Fact]
    public async Task ATeamThatLeavesItsParentWithNoOwnerOfItsOwn_FallsBackToTheRoot()
    {
        // Arrange
        _harness.SetOwner(_parent, Apac, _january);
        _harness.Crews.PutBeneath(_crew, OwnershipTestHarness.Crew, _parent, _january, _july.PlusDays(-1));

        // Act
        var owners = await OwnersOfTheYear(_crew);

        // Assert
        owners.Should().Equal(
            ("APAC", _january, _july.PlusDays(-1), _parent),
            ("COMPANY", _july, _yearEnd, null));
    }

    [Fact]
    public async Task ATeamThatChangesParents_ChangesOwnerWithNothingSetOnIt()
    {
        // Arrange — the new parent also changes owner after the team arrives
        var other = Guid.NewGuid();
        _harness.SetOwner(_parent, Emea, _january);
        _harness.SetOwner(other, Apac, _january);
        _harness.SetOwner(other, _harness.Organizations.Sales, _october);
        _harness.Crews.PutBeneath(_crew, OwnershipTestHarness.Crew, other, _july);
        _harness.Crews.PutBeneath(_crew, OwnershipTestHarness.Crew, _parent, _january, _july.PlusDays(-1));

        // Act
        var owners = await OwnersOfTheYear(_crew);

        // Assert
        owners.Should().Equal(
            ("EMEA", _january, _july.PlusDays(-1), _parent),
            ("APAC", _july, _october.PlusDays(-1), other),
            ("SALES", _october, _yearEnd, other));
    }

    [Fact]
    public async Task TwoTeamsThatSwapPlaces_AreEachAnsweredByWhoeverWasOnTopThatDay()
    {
        // Arrange
        _harness.SetOwner(_crew, Emea, _january);
        _harness.SetOwner(_parent, Apac, _january);
        _harness.Crews.PutBeneath(_crew, OwnershipTestHarness.Crew, _parent, _january, _july.PlusDays(-1));
        _harness.Crews.PutBeneath(_parent, OwnershipTestHarness.Crew, _crew, _july);

        // Act
        var crew = await OwnersOfTheYear(_crew);
        var parent = await OwnersOfTheYear(_parent);

        // Assert
        (string, LocalDate, LocalDate, Guid?)[] expected = [("APAC", _january, _july.PlusDays(-1), _parent), ("EMEA", _july, _yearEnd, _crew)];
        crew.Should().Equal(expected);
        parent.Should().Equal(expected);
    }

    [Fact]
    public async Task AnOrganizationThatEnds_LeavesItsDaysAsTheyWere_AndItsSuccessorHasTheRest()
    {
        // Arrange
        _harness.SetOwner(_parent, Emea, _january);
        _harness.SetOwner(_parent, Apac, _april);
        _harness.Crews.PutBeneath(_crew, OwnershipTestHarness.Crew, _parent, _january);
        Apac.End(_harness.Organizations.Tree.Tree, _october.PlusDays(-1), Emea.Id, EventActor.System, BusinessTree.Now).IsSuccess.Should().BeTrue();

        // Act
        var owners = await OwnersOfTheYear(_crew);

        // Assert
        owners.Should().Equal(
            ("EMEA", _january, _april.PlusDays(-1), _parent),
            ("APAC", _april, _october.PlusDays(-1), _parent),
            ("EMEA", _october, _yearEnd, _parent));
    }

    [Fact]
    public async Task ACorrection_RewritesHistory_WhereAChangeKeepsIt()
    {
        // Arrange — it had always been APAC's, and moves to EMEA next quarter
        var ownership = _harness.SetOwner(_crew, Emea, _january);
        ownership.CorrectPeriod(_harness.Organizations.Tree.Tree, ownership.Periods[0].Id, Apac.Id, _january, EventActor.System, BusinessTree.Now).IsSuccess.Should().BeTrue();
        _harness.SetOwner(_crew, Emea, _october);

        // Act
        var owners = await OwnersOfTheYear(_crew);

        // Assert
        owners.Should().Equal(("APAC", _january, _october.PlusDays(-1), _crew), ("EMEA", _october, _yearEnd, _crew));
    }

    [Fact]
    public async Task OneDay_IsAnsweredForManyRecords_InOneReadPerLevel()
    {
        // Arrange
        Guid[] crews = [.. Enumerable.Range(0, 5).Select(_ => Guid.NewGuid())];
        foreach (var crew in crews)
            _harness.Crews.PutBeneath(crew, OwnershipTestHarness.Crew, _parent, _january);
        _harness.SetOwner(_parent, Emea, _july);

        // Act
        var result = await _harness.OwnersHandler.Handle(
            new GetRecordOwnersQuery(OwnershipTestHarness.Crew.Key.ToUpperInvariant(), [.. crews, _parent], _july, _july), TestContext.Current.CancellationToken);

        // Assert
        crews.Append(_parent).Select(c => result.Value.On(c, _july)!.OrganizationId).Should().AllBeEquivalentTo(Emea.Id);
        result.Value.On(_parent, _july.PlusDays(-1)).Should().BeNull("that day was not asked about");
        result.Value.On(Guid.NewGuid(), _july).Should().BeNull();
        _harness.Crews.ParentReads.Should().Be(1, "the parent was already among the records asked about");
    }

    [Fact]
    public async Task ALoopInTheData_IsAnswered_RatherThanFollowedForever()
    {
        // Arrange
        _harness.SetOwner(_parent, Apac, _january);
        _harness.Crews.PutBeneath(_crew, OwnershipTestHarness.Crew, _parent, _january);
        _harness.Crews.PutBeneath(_parent, OwnershipTestHarness.Crew, _crew, _january);

        // Act
        var owners = await OwnersOfTheYear(_crew);

        // Assert
        owners.Should().Equal(("APAC", _january, _yearEnd, _parent));
    }

    [Fact]
    public async Task AnUnregisteredSubjectType_IsRefused_AndAnUnregisteredParentTypeThrows()
    {
        // Arrange
        var orphanType = new OwnershipSubjectTypeDescriptor("test.ownership.unregistered", "Orphan", "Orphan");
        _harness.Crews.PutBeneath(_crew, orphanType, Guid.NewGuid());

        // Act
        var unknown = await _harness.OwnersHandler.Handle(new GetRecordOwnersQuery(orphanType.Key, [_crew], _january, _january), TestContext.Current.CancellationToken);
        var act = () => OwnersOfTheYear(_crew);

        // Assert
        unknown.Error.Should().Contain("cannot be owned");
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage($"*{nameof(IOwnershipSubjectType)}*");
    }
}
