using AwesomeAssertions;
using NodaTime;
using Wayd.Common.Application.BusinessOrganizations.Ownership;
using Wayd.Common.Application.FeatureManagement;
using Wayd.Common.Application.Tests.Infrastructure;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.BusinessOrganizations;
using Wayd.Common.Domain.FeatureManagement;

namespace Wayd.Common.Application.Tests.Sut.BusinessOrganizations.Ownership;

public sealed class RecordOwnershipWriterTests
{
    private static readonly LocalDate _july = new(2026, 7, 1);

    private readonly OwnershipTestHarness _harness = new();
    private readonly Mock<IFeatureFlags> _featureFlags = new();
    private readonly RecordOwnershipWriter _sut;

    public RecordOwnershipWriterTests()
    {
        SetFeature(true);
        _sut = new(_harness.Organizations.DbContext, _harness.Organizations.DateTimeProvider, _featureFlags.Object, _harness.Principal.Object);
    }

    private void SetFeature(bool enabled) =>
        _featureFlags.Setup(f => f.IsEnabled(FeatureFlags.Names.BusinessOrganizations, It.IsAny<CancellationToken>())).ReturnsAsync(enabled);

    [Fact]
    public async Task BeginCreation_StagesTheOwnerUnderTheLock_AndLeavesTheSaveAndCommitToTheCaller()
    {
        // Arrange
        var crew = Guid.NewGuid();

        // Act
        var begun = await _sut.BeginCreation(
            OwnershipTestHarness.Crew.Key, crew, _harness.Organizations.Emea.Id, _july, EventActor.System, TestContext.Current.CancellationToken);

        // Assert
        begun.IsSuccess.Should().BeTrue();
        var ownership = _harness.Organizations.DbContext.RecordOwnerships.Should().ContainSingle().Subject;
        ownership.SubjectId.Should().Be(crew);
        ownership.Periods.Select(p => (p.OrganizationId, p.DateRange.Start, p.DateRange.End)).Should().Equal((_harness.Organizations.Emea.Id, _july, null));
        _harness.Organizations.DbContext.ReadBeforeTreeChange.Should().BeFalse();
        _harness.Organizations.DbContext.SaveChangesCallCount.Should().Be(0);
        _harness.Organizations.DbContext.CommitCallCount.Should().Be(0);
    }

    [Fact]
    public async Task BeginCreation_StagesNothing_WhenTheOrganizationIsNotInTheTreeFromThatDayOn()
    {
        // Arrange
        var ending = _harness.Organizations.Add("ENDING", end: _july.PlusDays(30));

        // Act
        var begun = await _sut.BeginCreation(
            OwnershipTestHarness.Crew.Key, Guid.NewGuid(), ending.Id, _july, EventActor.System, TestContext.Current.CancellationToken);

        // Assert
        begun.IsFailure.Should().BeTrue();
        _harness.Organizations.DbContext.RecordOwnerships.Should().BeEmpty();
    }

    [Fact]
    public async Task BeginCreation_StagesNothing_ForTheRoot_WhichOwnsARecordWithNoOwnerSet()
    {
        // Act
        var begun = await _sut.BeginCreation(
            OwnershipTestHarness.Crew.Key, Guid.NewGuid(), _harness.Organizations.Root.Id, _july, EventActor.System, TestContext.Current.CancellationToken);

        // Assert
        begun.IsSuccess.Should().BeTrue();
        _harness.Organizations.DbContext.RecordOwnerships.Should().BeEmpty();
    }

    [Fact]
    public async Task BeginCreation_IsRefused_WhileTheFeatureIsOff()
    {
        // Arrange
        SetFeature(false);

        // Act
        var begun = await _sut.BeginCreation(
            OwnershipTestHarness.Crew.Key, Guid.NewGuid(), _harness.Organizations.Emea.Id, _july, EventActor.System, TestContext.Current.CancellationToken);

        // Assert
        begun.Error.Should().Be(RecordOwnershipErrors.TurnedOff);
        _harness.Organizations.DbContext.RecordOwnerships.Should().BeEmpty();
    }

    [Fact]
    public async Task BeginCreation_IsRefused_WhenTheCallerCannotViewBusinessOrganizations()
    {
        // Arrange
        _harness.SetCanView(false);

        // Act
        var begun = await _sut.BeginCreation(
            OwnershipTestHarness.Crew.Key, Guid.NewGuid(), _harness.Organizations.Emea.Id, _july, EventActor.System, TestContext.Current.CancellationToken);

        // Assert
        begun.Error.Should().Be(RecordOwnershipErrors.CannotView);
        RecordOwnershipErrors.IsForbidden(begun.Error).Should().BeTrue();
        _harness.Organizations.DbContext.RecordOwnerships.Should().BeEmpty();
    }

    [Theory]
    [InlineData("EMEA", true)]
    [InlineData(" emea ", true)]
    [InlineData("NOSUCH", false)]
    public async Task LoadForNewRecords_FindsAnOrganizationByCode(string code, bool isFound)
    {
        // Arrange
        var owners = await _sut.LoadForNewRecords(OwnershipTestHarness.Crew.Key, EventActor.System, TestContext.Current.CancellationToken);

        // Act
        var id = owners.Value.FindOrganization(code);

        // Assert
        id.Should().Be(isFound ? _harness.Organizations.Emea.Id : null);
    }

    [Fact]
    public async Task BeginRemoval_RemovesOnlyTheRecordsOwnerships_AndLeavesTheSaveAndCommitToTheCaller()
    {
        // Arrange
        Guid[] crews = [Guid.NewGuid(), Guid.NewGuid()];
        var removed = crews.Select(c => _harness.SetOwner(c, _harness.Organizations.Emea, _july)).ToList();
        var kept = _harness.SetOwner(Guid.NewGuid(), _harness.Organizations.Emea, _july);

        // Act
        await using var unitOfWork = await _sut.BeginRemoval(OwnershipTestHarness.Crew.Key, crews, EventActor.System, TestContext.Current.CancellationToken);

        // Assert
        _harness.Organizations.DbContext.RecordOwnerships.Should().ContainSingle().Which.Should().BeSameAs(kept);
        removed.SelectMany(o => o.DomainEvents).Should().AllBeOfType<RecordOwnershipRemovedEvent>()
            .Which.Select(e => e.SubjectId).Should().Equal(crews);
        _harness.Organizations.DbContext.SaveChangesCallCount.Should().Be(0);
        _harness.Organizations.DbContext.CommitCallCount.Should().Be(0);
    }

    [Fact]
    public async Task BeginRemoval_Throws_ForAnUnknownKind()
    {
        // Act
        var unknown = () => _sut.BeginRemoval("test.ownership.unknown", [Guid.NewGuid()], EventActor.System, TestContext.Current.CancellationToken);

        // Assert
        await unknown.Should().ThrowAsync<ArgumentException>();
    }
}
