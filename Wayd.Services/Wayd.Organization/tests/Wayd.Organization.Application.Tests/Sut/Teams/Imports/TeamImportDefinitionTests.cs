using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Moq;
using NodaTime;
using NodaTime.Testing;
using Wayd.Common.Application.BusinessOrganizations.Ownership;
using Wayd.Common.Application.Imports;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Links;
using Wayd.Common.Application.SystemSettings;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Enums.Imports;
using Wayd.Common.Domain.Enums.Organization;
using Wayd.Common.Domain.Identity;
using Wayd.Common.Domain.Imports;
using Wayd.Common.Domain.Models.Organizations;
using Wayd.Common.Domain.Settings;
using Wayd.Organization.Application.Teams.Dtos;
using Wayd.Organization.Application.Teams.Imports;
using Wayd.Organization.Application.Tests.Infrastructure;
using Wayd.Organization.Domain.Models;
using Wayd.Tests.Shared;

namespace Wayd.Organization.Application.Tests.Sut.Teams.Imports;

public sealed class TeamImportDefinitionTests : IDisposable
{
    private const int CreatePass = 0;

    private readonly FakeOrganizationDbContext _dbContext = new();
    private readonly Mock<ILinkWriter> _linkWriter = new();
    private readonly TeamOwnerTestHarness _owners;
    private readonly TeamImportDefinition _definition;

    public TeamImportDefinitionTests()
    {
        var clock = new TestingDateTimeProvider(new FakeClock(Instant.FromUtc(2026, 6, 2, 0, 0)));

        var currentUser = new Mock<ICurrentUser>();
        currentUser.Setup(u => u.GetUserId()).Returns(SystemUser.Id);

        _owners = new(_dbContext);
        _definition = new TeamImportDefinition(
            _dbContext, clock, currentUser.Object,
            Mock.Of<ISettings<SchedulingSettings>>(s => s.Get(It.IsAny<CancellationToken>()) == Task.FromResult(new SchedulingSettings())),
            Mock.Of<ISettings<GeneralSettings>>(s => s.Get(It.IsAny<CancellationToken>()) == Task.FromResult(new GeneralSettings())),
            _linkWriter.Object,
            _owners.BusinessOrganizations,
            _owners.Writer,
            new ImportPayloadSerializer());

        _linkWriter
            .Setup(w => w.Add(It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<EventActor>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Guid.NewGuid());
    }

    public void Dispose() => _dbContext.Dispose();

    private static ImportTeamDto Row(TeamType type, string name, string code) =>
        new(type, name, new TeamCode(code), Description: null, ActiveDate: new LocalDate(2026, 1, 1));

    private static ImportTeamDto InactiveRow(
        TeamType type, string name, string code, LocalDate activeDate, LocalDate inactiveDate) =>
        new(type, name, new TeamCode(code), Description: null, ActiveDate: activeDate,
            IsActive: false, InactiveDate: inactiveDate);

    private ImportProcessRow[] Rows(params ImportTeamDto[] teams) =>
        [.. teams.Select((t, i) => ImportProcessRow.Create($"r{i + 1}", i + 1, _definition.SerializeRow(t)))];

    private Task<CSharpFunctionalExtensions.Result<ImportPassResult>> Run(
        int passIndex, ImportProcessRow[] rows) =>
        _definition.ExecutePass(
            Guid.CreateVersion7(), passIndex, rows, isFinalChunk: true, TestContext.Current.CancellationToken);

    [Fact]
    public void Definition_IsAtomicWithTwoPasses()
    {
        // Arrange & Act
        var passes = _definition.Passes;

        // Assert — creating a team replicates it into PPM, Planning and Work, so a half-applied file
        // leaves those areas holding half an organization
        _definition.Atomicity.Should().Be(ImportAtomicity.Atomic);
        passes.Select(p => p.Name).Should().Equal("CreateTeams");
    }

    [Fact]
    public async Task CreateTeams_CreatesEachKindByType()
    {
        // Arrange
        var rows = Rows(
            Row(TeamType.Team, "Payments Core", "PAY"),
            Row(TeamType.Team, "Platform Enablement", "PLAT"),
            Row(TeamType.TeamOfTeams, "Payments Group", "PAYG"));

        // Act
        var result = await Run(CreatePass, rows);

        // Assert
        result.Value.Rows.Should().NotBeEmpty().And.AllSatisfy(r => r.Failed.Should().BeFalse());

        var teams = await _dbContext.Teams.ToListAsync(TestContext.Current.CancellationToken);
        var teamsOfTeams = await _dbContext.TeamOfTeams.ToListAsync(TestContext.Current.CancellationToken);

        teams.Select(t => t.Code.Value).Should().BeEquivalentTo(["PAY", "PLAT"]);
        teamsOfTeams.Single().Code.Value.Should().Be("PAYG");
    }

    [Fact]
    public async Task CreateTeams_SetsEachRowsOwner_FromItsOwnDayOrTheActiveDate()
    {
        // Arrange
        LocalDate may = new(2026, 5, 1);
        var rows = Rows(
            Row(TeamType.Team, "Payments Core", "PAY") with { OwnerOrganizationCode = "emea" },
            Row(TeamType.TeamOfTeams, "Payments Group", "PAYG") with { OwnerOrganizationCode = "APAC", OwnerStartsOn = may },
            Row(TeamType.Team, "Platform Enablement", "PLAT"));

        // Act
        var result = await Run(CreatePass, rows);

        // Assert
        result.Value.Rows.Should().NotBeEmpty().And.AllSatisfy(r => r.Failed.Should().BeFalse());
        var ids = result.Value.Rows.Select(r => r.CreatedEntityId!.Value).ToList();
        _owners.StagedOwners().Should().BeEquivalentTo(
            [(ids[0], "EMEA", new LocalDate(2026, 1, 1), (LocalDate?)null), (ids[1], "APAC", may, null)]);
    }

    [Theory]
    [InlineData("NOSUCH", true, "No business organization has the code 'NOSUCH'")]
    [InlineData("LATER", true, "LATER is not in the tree")]
    [InlineData("EMEA", false, "turned off")]
    public async Task CreateTeams_RejectsTheRowWhoseOwnerCannotBeSet_SettingNone(string code, bool featureOn, string reason)
    {
        // Arrange — LATER starts after the team does
        _owners.BusinessOrganizations.AddOrganizations(_owners.Tree.Add("LATER", start: new LocalDate(2026, 4, 1)));
        _owners.SetFeature(featureOn);
        var rows = Rows(
            Row(TeamType.Team, "Payments Core", "PAY") with { OwnerOrganizationCode = code },
            Row(TeamType.Team, "Platform Enablement", "PLAT"));

        // Act
        var result = await Run(CreatePass, rows);

        // Assert
        result.Value.Rows.Select(r => r.Failed).Should().Equal(true, false);
        result.Value.Rows[0].Error.Should().Contain(reason);
        _owners.StagedOwners().Should().BeEmpty();
    }

    [Theory]
    [InlineData("EMEA")]
    [InlineData("NOSUCH")]
    public async Task CreateTeams_RejectsARowNamingAnOwner_WithoutTellingWhetherItExists_WhenTheSubmitterCannotViewThem(string code)
    {
        // Arrange
        _owners.SetCanViewOrganizations(false);
        var rows = Rows(
            Row(TeamType.Team, "Payments Core", "PAY") with { OwnerOrganizationCode = code },
            Row(TeamType.Team, "Platform Enablement", "PLAT"));

        // Act
        var result = await Run(CreatePass, rows);

        // Assert
        result.Value.Rows.Select(r => r.Failed).Should().Equal(true, false);
        result.Value.Rows[0].Error.Should().Be(RecordOwnershipErrors.CannotView);
        _owners.StagedOwners().Should().BeEmpty();
    }

    [Fact]
    public async Task BeginExclusiveChange_HoldsTheBusinessOrganizationTree()
    {
        // Act
        await using var unitOfWork = await _definition.BeginExclusiveChange(TestContext.Current.CancellationToken);
        await unitOfWork!.CommitAsync(TestContext.Current.CancellationToken);

        // Assert
        _owners.BusinessOrganizations.CommitCallCount.Should().Be(1);
    }

    [Theory]
    [InlineData(TeamType.Team)]
    [InlineData(TeamType.TeamOfTeams)]
    public async Task CreateTeams_AddsTheRowsLinks_ToTheTeamItCreated(TeamType type)
    {
        // Arrange
        var row = Row(type, "Payments Core", "PAY") with
        {
            Links = "Charter|https://example.com/charter; Wiki|https://example.com/wiki",
        };

        // Act
        var result = await Run(CreatePass, Rows(row));

        // Assert
        var outcome = result.Value.Rows.Single();
        outcome.Failed.Should().BeFalse();
        var teamId = outcome.CreatedEntityId!.Value;

        _linkWriter.Verify(w => w.Add("organization.team", teamId, "Charter", "https://example.com/charter",
            It.Is<EventActor>(a => a.Kind == EventActorKind.Import && a.UserId == SystemUser.Id), It.IsAny<CancellationToken>()), Times.Once);
        _linkWriter.Verify(w => w.Add("organization.team", teamId, "Wiki", "https://example.com/wiki",
            It.IsAny<EventActor>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateTeams_RejectsARowWithAMalformedLink_CreatingNeitherTheTeamNorAnyLink()
    {
        // Arrange
        var row = Row(TeamType.Team, "Payments Core", "PAY") with
        {
            Links = "Charter|https://example.com/charter; Wiki https://example.com/wiki",
        };

        // Act
        var result = await Run(CreatePass, Rows(row));

        // Assert
        var outcome = result.Value.Rows.Single();
        outcome.Failed.Should().BeTrue();
        outcome.Error.Should().Be("Links entry 'Wiki https://example.com/wiki' must be written as Name|URL.");
        _dbContext.Teams.Should().BeEmpty();
        _linkWriter.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task CreateTeams_ReportsTheTeamItCreatedAgainstTheRow()
    {
        // Arrange & Act — the created id is the durable link back, since the import id is not stored on it
        var result = await Run(CreatePass, Rows(Row(TeamType.Team, "Payments Core", "PAY")));

        // Assert
        var outcome = result.Value.Rows.Single();
        outcome.CreatedEntityId.Should().NotBeNull();
        _dbContext.Teams.Single().Id.Should().Be(outcome.CreatedEntityId!.Value);
    }

    [Fact]
    public async Task CreateTeams_ImportsARetiredTeamAsInactive()
    {
        // Arrange — created active, which is the only way the domain allows, then deactivated through the
        // same behaviour the UI uses so the event fires
        var rows = Rows(InactiveRow(
            TeamType.Team, "Legacy Payments", "LEG",
            new LocalDate(2024, 1, 1), new LocalDate(2025, 6, 30)));

        // Act
        var result = await Run(CreatePass, rows);

        // Assert
        result.Value.Rows.Single().Failed.Should().BeFalse();

        var team = _dbContext.Teams.Single();
        team.IsActive.Should().BeFalse();
        team.InactiveDate.Should().Be(new LocalDate(2025, 6, 30));
    }

    [Fact]
    public async Task CreateTeams_ImportsAMixOfActiveAndRetired()
    {
        // Arrange
        var rows = Rows(
            Row(TeamType.Team, "Payments Core", "PAY"),
            InactiveRow(TeamType.Team, "Legacy Payments", "LEG",
                new LocalDate(2024, 1, 1), new LocalDate(2025, 6, 30)));

        // Act
        await Run(CreatePass, rows);

        // Assert
        var teams = await _dbContext.Teams.ToListAsync(TestContext.Current.CancellationToken);
        teams.Single(t => t.Code.Value == "PAY").IsActive.Should().BeTrue();
        teams.Single(t => t.Code.Value == "LEG").IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task CreateTeams_RejectsARowWhoseCodeIsAlreadyTaken()
    {
        // Arrange — a unique index, so this used to surface as a constraint violation when the batch saved
        var existing = Team.Create(
            "Existing", new TeamCode("PAY"), null, new LocalDate(2024, 1, 1),
            Methodology.Kanban,
            SizingMethod.Count, "UTC", 1,
            WorkingWeek.MondayToFriday,
            Wayd.Common.Domain.Events.EventActor.System, Instant.FromUtc(2024, 1, 1, 0, 0));
        _dbContext.AddTeam(existing);

        // Act
        var result = await Run(CreatePass, Rows(Row(TeamType.Team, "Payments Core", "PAY")));

        // Assert — named per row, so the person knows which line to fix
        var outcome = result.Value.Rows.Single();
        outcome.Failed.Should().BeTrue();
        outcome.Error.Should().Contain("PAY");
    }
}
