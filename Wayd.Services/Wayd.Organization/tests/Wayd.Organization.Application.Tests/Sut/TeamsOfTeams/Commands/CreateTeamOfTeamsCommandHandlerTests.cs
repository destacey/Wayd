using Microsoft.Extensions.Logging;
using Moq;
using NodaTime;
using NodaTime.Testing;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.SystemSettings;
using Wayd.Common.Domain.Identity;
using Wayd.Common.Domain.Models.Organizations;
using Wayd.Common.Domain.Settings;
using Wayd.Organization.Application.Tests.Infrastructure;
using Wayd.Organization.Application.TeamsOfTeams.Commands;
using Wayd.Tests.Shared;

namespace Wayd.Organization.Application.Tests.Sut.TeamsOfTeams.Commands;

public class CreateTeamOfTeamsCommandHandlerTests : IDisposable
{
    private readonly FakeOrganizationDbContext _dbContext = new();
    private readonly Mock<ISettings<GeneralSettings>> _generalSettings = new();
    private readonly TeamOwnerTestHarness _owners;
    private readonly CreateTeamOfTeamsCommandHandler _handler;

    public CreateTeamOfTeamsCommandHandlerTests()
    {
        var clock = new TestingDateTimeProvider(new FakeClock(Instant.FromUtc(2026, 6, 2, 0, 0)));

        var currentUser = new Mock<ICurrentUser>();
        currentUser.Setup(u => u.GetUserId()).Returns(SystemUser.Id);

        _owners = new(_dbContext);
        _generalSettings.Setup(s => s.Get(It.IsAny<CancellationToken>())).ReturnsAsync(new GeneralSettings());

        _handler = new CreateTeamOfTeamsCommandHandler(
            _dbContext,
            clock,
            currentUser.Object,
            _generalSettings.Object,
            _owners.Writer,
            Mock.Of<ILogger<CreateTeamOfTeamsCommandHandler>>());
    }

    public void Dispose() => _dbContext.Dispose();

    [Theory]
    [InlineData(null, 2)]
    [InlineData(5, 5)]
    public async Task Handle_SetsTheOwner_FromItsOwnDayOrTheActiveDate(int? ownerStartsInMonth, int expectedMonth)
    {
        // Arrange
        LocalDate? startsOn = ownerStartsInMonth is { } month ? new LocalDate(2026, month, 1) : null;
        var command = new CreateTeamOfTeamsCommand("Payments ART", new TeamCode("ART"), null, new LocalDate(2026, 2, 1), _owners.Emea.Id, startsOn);

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _owners.StagedOwners().Should().Equal((_dbContext.TeamOfTeams.Single().Id, "EMEA", new LocalDate(2026, expectedMonth, 1), null));
        _dbContext.SaveChangesCallCount.Should().Be(1);
        _owners.BusinessOrganizations.CommitCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_CreatesNothing_WhenTheOwnerIsRefused()
    {
        // Arrange — the organization starts after the day it would own the team of teams from
        var command = new CreateTeamOfTeamsCommand("Payments ART", new TeamCode("ART"), null, new LocalDate(2025, 1, 1), _owners.Emea.Id);

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        _dbContext.TeamOfTeams.Should().BeEmpty();
        _dbContext.SaveChangesCallCount.Should().Be(0);
        _owners.BusinessOrganizations.CommitCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_StartsTheOperatingModelFromTheSystemTimeZone()
    {
        // Arrange
        _generalSettings
            .Setup(s => s.Get(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GeneralSettings { TimeZone = "America/Chicago" });

        var activeDate = new LocalDate(2026, 1, 1);
        var command = new CreateTeamOfTeamsCommand("Payments ART", new TeamCode("ART"), null, activeDate);

        // Act
        var result = await _handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var operatingModel = _dbContext.TeamOfTeams.Single().OperatingModels.Should().ContainSingle().Subject;
        operatingModel.DateRange.Start.Should().Be(activeDate);
        operatingModel.DateRange.End.Should().BeNull();
        operatingModel.TimeZone.Should().Be("America/Chicago");
        _dbContext.SaveChangesCallCount.Should().Be(1);
    }
}
