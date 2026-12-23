using AwesomeAssertions;
using NodaTime;
using Wayd.Common.Application.BusinessOrganizations.Imports;
using Wayd.Common.Application.FeatureManagement;
using Wayd.Common.Application.Imports;
using Wayd.Common.Application.Tests.Infrastructure;
using Wayd.Common.Domain.BusinessOrganizations;
using Wayd.Common.Domain.Enums.Imports;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.BusinessOrganizations;
using Wayd.Common.Domain.FeatureManagement;
using Wayd.Common.Domain.Imports;

namespace Wayd.Common.Application.Tests.Sut.BusinessOrganizations.Imports;

public sealed class BusinessOrganizationImportDefinitionTests
{
    private static readonly LocalDate _start = new(2026, 2, 1);

    private readonly BusinessOrganizationTestHarness _harness = new();
    private readonly Mock<IFeatureFlags> _featureFlags = new();
    private readonly BusinessOrganizationImportDefinition _definition;
    private readonly int _existing;

    public BusinessOrganizationImportDefinitionTests()
    {
        _definition = new(_harness.Scope, _featureFlags.Object, _harness.CurrentUser.Object, new ImportPayloadSerializer());
        _existing = _harness.DbContext.BusinessOrganizations.Count();
    }

    private static ImportBusinessOrganizationDto Dto(string code, string? parent = null, string? label = null, LocalDate? start = null, LocalDate? end = null) =>
        new(code, $"The {code}", null, label, parent, start ?? _start, end);

    /// <summary>Runs the import's one pass and answers each row's outcome, by code.</summary>
    private async Task<Dictionary<string, ImportRowResult>> Import(params ImportBusinessOrganizationDto[] dtos)
    {
        var rows = dtos.Select((d, i) => ImportProcessRow.Create($"{d.Code}#{i}", i + 1, _definition.SerializeRow(d))).ToList();
        var result = await _definition.ExecutePass(Guid.CreateVersion7(), 0, rows, isFinalChunk: true, TestContext.Current.CancellationToken);
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        return result.Value.Rows.ToDictionary(r => r.ImportId);
    }

    private BusinessOrganization? Find(string code) =>
        _harness.DbContext.BusinessOrganizations.AsEnumerable().SingleOrDefault(o => o.Code.Value == code);

    [Fact]
    public void Definition_AppliesTheWholeFileAsOne()
    {
        // Arrange & Act & Assert
        _definition.Atomicity.Should().Be(ImportAtomicity.Atomic);
        _definition.Passes.Should().ContainSingle().Which.Scope.Should().Be(ImportPassScope.WholeSet);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task IsEnabled_FollowsTheFeatureFlag(bool enabled)
    {
        // Arrange
        _featureFlags.Setup(f => f.IsEnabled(FeatureFlags.Names.BusinessOrganizations, It.IsAny<CancellationToken>())).ReturnsAsync(enabled);

        // Act
        var result = await _definition.IsEnabled(TestContext.Current.CancellationToken);

        // Assert
        result.Should().Be(enabled);
    }

    [Fact]
    public async Task BeginExclusiveChange_TakesTheTreesLock_BeforeAnythingIsRead()
    {
        // Arrange
        var harness = new BusinessOrganizationTestHarness();
        var definition = new BusinessOrganizationImportDefinition(harness.Scope, _featureFlags.Object, harness.CurrentUser.Object, new ImportPayloadSerializer());

        // Act
        await using var change = await definition.BeginExclusiveChange(TestContext.Current.CancellationToken);
        await change!.CommitAsync(TestContext.Current.CancellationToken);

        // Assert
        harness.DbContext.CommitCallCount.Should().Be(1, "the change must be the tree's own");
        harness.DbContext.ReadBeforeTreeChange.Should().BeFalse();
    }

    [Fact]
    public async Task Create_PlacesEachBeneathTheParentItsRowNames_WhereverThatIsInTheFile()
    {
        // Arrange
        var label = _harness.AddLabel("Division");

        // Act
        var outcomes = await Import(
            Dto("LEAF", parent: "mid"), Dto("MID", parent: "TOP"), Dto("TOP", label: "division"), Dto("SOUTH", parent: "EMEA", end: new LocalDate(2026, 5, 31)));

        // Assert
        outcomes.Values.Should().HaveCount(4).And.AllSatisfy(r => r.Failed.Should().BeFalse(r.Error));
        Find("TOP")!.ParentPeriods.Single().ParentId.Should().Be(_harness.Root.Id);
        Find("TOP")!.LevelLabelId.Should().Be(label.Id);
        Find("MID")!.ParentPeriods.Single().ParentId.Should().Be(Find("TOP")!.Id);
        Find("LEAF")!.ParentPeriods.Single().ParentId.Should().Be(Find("MID")!.Id);
        var south = Find("SOUTH")!;
        south.Id.Should().Be(outcomes["SOUTH#3"].CreatedEntityId!.Value);
        (south.ParentPeriods.Single().ParentId, south.StartsOn, south.EndsOn).Should().Be((_harness.Emea.Id, _start, new LocalDate(2026, 5, 31)));
    }

    [Fact]
    public async Task Create_RecordsTheImportAsWhatCreatedThem()
    {
        // Arrange & Act
        await Import(Dto("TOP"));

        // Assert
        var organization = Find("TOP")!;
        organization.ExecutePostPersistenceActions();
        organization.DomainEvents.OfType<BusinessOrganizationCreatedEvent>().Should().ContainSingle()
            .Which.Actor.Should().Be(EventActor.Import("user-1"));
    }

    [Fact]
    public async Task Create_RejectsWhatItCannotUse_NamesEveryRow_AndAddsNothing()
    {
        // Arrange
        _harness.AddLabel("Retired", isActive: false);

        // Act
        var outcomes = await Import(
            Dto("GOOD"), Dto("sales"), Dto("TWICE"), Dto("twice"), Dto("LOST", parent: "NOWHERE"), Dto("UNDER", parent: "LOST"),
            Dto("OLDLABEL", label: "Retired"), Dto("NOLABEL", label: "Missing"));

        // Assert
        outcomes["GOOD#0"].Failed.Should().BeFalse();
        outcomes["sales#1"].Error.Should().Contain("already has the code");
        outcomes["TWICE#2"].Failed.Should().BeFalse();
        outcomes["twice#3"].Error.Should().Contain("Another row");
        outcomes["LOST#4"].Error.Should().Contain("'NOWHERE'");
        outcomes["UNDER#5"].Error.Should().Contain("'LOST' was rejected");
        outcomes["OLDLABEL#6"].Error.Should().Contain("'Retired'");
        outcomes["NOLABEL#7"].Error.Should().Contain("'Missing'");
        _harness.DbContext.BusinessOrganizations.Count().Should().Be(_existing);
    }

    [Fact]
    public async Task Create_RejectsRowsWhoseParentsGoRoundInALoop()
    {
        // Arrange & Act
        var outcomes = await Import(Dto("ONE", parent: "TWO"), Dto("TWO", parent: "ONE"), Dto("SELF", parent: "SELF"), Dto("HANGER", parent: "ONE"));

        // Assert
        outcomes.Values.Should().HaveCount(4).And.AllSatisfy(r => r.Error.Should().Contain("never reaches the top"));
    }

    [Fact]
    public async Task Create_ReportsTheDomainsReason_ForAnEighthLevelAndAParentNotThereYet()
    {
        // Arrange: the root is level one, so L6 is on the seventh
        var chain = Enumerable.Range(1, 7).Select(i => Dto($"L{i}", parent: i == 1 ? null : $"L{i - 1}"));

        // Act
        var outcomes = await Import([.. chain, Dto("LATER", start: _start.PlusDays(1)), Dto("EARLY", parent: "LATER")]);

        // Assert
        outcomes["L6#5"].Failed.Should().BeFalse(outcomes["L6#5"].Error);
        outcomes["L7#6"].Error.Should().Contain("8 levels");
        outcomes["EARLY#8"].Error.Should().Contain("not in the tree for the whole time");
    }

    [Fact]
    public async Task DescribeCreatedRecords_LinksEachToItsPage()
    {
        // Arrange & Act
        var links = await _definition.DescribeCreatedRecords([_harness.Emea.Id, Guid.NewGuid()], TestContext.Current.CancellationToken);

        // Assert
        links.Should().ContainSingle().Which.Should().Be(new KeyValuePair<Guid, ImportRecordLink>(
            _harness.Emea.Id, new ImportRecordLink(ImportRecordType.BusinessOrganization, _harness.Emea.Key.ToString(), _harness.Emea.Name)));
    }
}
