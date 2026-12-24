using Microsoft.Extensions.Logging;
using Moq;
using NodaTime;
using NodaTime.Testing;
using Wayd.Common.Application.BusinessOrganizations.Ownership;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.SystemSettings;
using Wayd.Common.Domain.Identity;
using Wayd.Common.Domain.Models.Organizations;
using Wayd.Common.Domain.Settings;
using Wayd.Organization.Application.Teams.Commands;
using Wayd.Organization.Application.Tests.Infrastructure;
using Wayd.Common.Domain.Enums.Organization;
using Wayd.Tests.Shared;

namespace Wayd.Organization.Application.Tests.Sut.Teams.Commands;

public class CreateTeamCommandHandlerTests : IDisposable
{
    private readonly FakeOrganizationDbContext _dbContext = new();
    private readonly Mock<ISettings<SchedulingSettings>> _schedulingSettings = new();
    private readonly Mock<ISettings<GeneralSettings>> _generalSettings = new();
    private readonly TeamOwnerTestHarness _owners;
    private readonly CreateTeamCommandHandler _handler;

    public CreateTeamCommandHandlerTests()
    {
        var clock = new TestingDateTimeProvider(new FakeClock(Instant.FromUtc(2026, 6, 2, 0, 0)));

        var currentUser = new Mock<ICurrentUser>();
        currentUser.Setup(u => u.GetUserId()).Returns(SystemUser.Id);

        _owners = new(_dbContext);
        _schedulingSettings.Setup(s => s.Get(It.IsAny<CancellationToken>())).ReturnsAsync(new SchedulingSettings());
        _generalSettings.Setup(s => s.Get(It.IsAny<CancellationToken>())).ReturnsAsync(new GeneralSettings());

        _handler = new CreateTeamCommandHandler(
            _dbContext,
            clock,
            currentUser.Object,
            _schedulingSettings.Object,
            _generalSettings.Object,
            _owners.Writer,
            Mock.Of<ILogger<CreateTeamCommandHandler>>());
    }

    public void Dispose() => _dbContext.Dispose();

    [Fact]
    public async Task Handle_StartsTheOperatingModelFromTheSchedulingSettingsAndSystemTimeZone()
    {
        // Arrange
        _schedulingSettings
            .Setup(s => s.Get(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SchedulingSettings { DefaultCommitmentGraceDays = 2 });
        _generalSettings
            .Setup(s => s.Get(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GeneralSettings { TimeZone = "America/Chicago" });

        var activeDate = new LocalDate(2026, 1, 1);
        var command = new CreateTeamCommand("Payments", new TeamCode("PAY"), null, activeDate);

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var operatingModel = _dbContext.Teams.Single().OperatingModels.Should().ContainSingle().Subject;
        operatingModel.DateRange.Start.Should().Be(activeDate);
        operatingModel.Methodology.Should().Be(Methodology.Kanban);
        operatingModel.SizingMethod.Should().Be(SizingMethod.Count);
        operatingModel.TimeZone.Should().Be("America/Chicago");
        operatingModel.CommitmentGraceDays.Should().Be(2);
        _dbContext.SaveChangesCallCount.Should().Be(1);
        _owners.StagedOwners().Should().BeEmpty();
        _owners.BusinessOrganizations.CommitCallCount.Should().Be(0);
    }

    [Theory]
    [InlineData(null, 2)]
    [InlineData(5, 5)]
    public async Task Handle_SetsTheOwner_FromItsOwnDayOrTheActiveDate(int? ownerStartsInMonth, int expectedMonth)
    {
        // Arrange
        LocalDate? startsOn = ownerStartsInMonth is { } month ? new LocalDate(2026, month, 1) : null;
        var command = new CreateTeamCommand("Payments", new TeamCode("PAY"), null, new LocalDate(2026, 2, 1), _owners.Emea.Id, startsOn);

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _owners.StagedOwners().Should().Equal((_dbContext.Teams.Single().Id, "EMEA", new LocalDate(2026, expectedMonth, 1), null));
        _dbContext.SaveChangesCallCount.Should().Be(1);
        _owners.BusinessOrganizations.CommitCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_CreatesTheTeamWithNoOwnerSet_WhenTheRootIsNamed()
    {
        // Arrange
        var command = new CreateTeamCommand("Payments", new TeamCode("PAY"), null, new LocalDate(2026, 2, 1), _owners.Tree.Root.Id);

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _dbContext.Teams.Should().ContainSingle();
        _owners.StagedOwners().Should().BeEmpty();
        _dbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Theory]
    [InlineData(true, 2025, "is not in the tree")]
    [InlineData(false, 2026, RecordOwnershipErrors.TurnedOff)]
    public async Task Handle_CreatesNothing_WhenTheOwnerIsRefused(bool featureOn, int activeYear, string expectedError)
    {
        // Arrange — the organization is in the tree on the 2026 day and not on the 2025 one
        _owners.SetFeature(featureOn);
        var command = new CreateTeamCommand("Payments", new TeamCode("PAY"), null, new LocalDate(activeYear, 2, 1), _owners.Emea.Id);

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain(expectedError);
        _dbContext.Teams.Should().BeEmpty();
        _owners.StagedOwners().Should().BeEmpty();
        _dbContext.SaveChangesCallCount.Should().Be(0);
        _owners.BusinessOrganizations.CommitCallCount.Should().Be(0);
    }
}
