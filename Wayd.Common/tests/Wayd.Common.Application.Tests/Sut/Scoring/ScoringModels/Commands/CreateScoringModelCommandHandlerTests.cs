using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using NodaTime;
using NodaTime.Testing;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Scoring.ScoringModels.Commands;
using Wayd.Common.Application.Tests.Infrastructure;
using Wayd.Common.Domain.Scoring.Enums;
using Wayd.Tests.Shared;

namespace Wayd.Common.Application.Tests.Sut.Scoring.ScoringModels.Commands;

public class CreateScoringModelCommandHandlerTests
{
    private readonly FakeWaydDbContext _dbContext = new();
    private readonly Mock<ICurrentUser> _currentUser = new();
    private readonly TestingDateTimeProvider _dateTimeProvider = new(new FakeClock(Instant.FromUtc(2026, 1, 15, 9, 30)));

    private CreateScoringModelCommandHandler CreateHandler() =>
        new(_dbContext, _currentUser.Object, _dateTimeProvider, NullLogger<CreateScoringModelCommandHandler>.Instance);

    [Fact]
    public async Task Handle_ShouldPersistModelAndReturnItsId()
    {
        // Arrange — a complete WSJF definition supplied as command input.
        var command = new CreateScoringModelCommand(
            "WSJF",
            "Weighted shortest job first.",
            Scales: [new("Impact", [new("High", 8m), new("Medium", 5m), new("Low", 1m)])],
            Criteria:
            [
                new("Business Value", "BV", null, null, "Impact"),
                new("Time Criticality", "TC", null, null, "Impact"),
                new("Risk Reduction", "RR", null, null, "Impact"),
                new("Job Size", "JS", null, null, "Impact"),
            ],
            Outputs:
            [
                new("Cost of Delay", "CoD", "BV + TC + RR", false),
                new("WSJF", "WSJF", "CoD / JS", true),
            ]);

        // Act
        var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);

        var family = await _dbContext.ScoringModelFamilies.SingleAsync(TestContext.Current.CancellationToken);
        family.Id.Should().Be(result.Value);
        family.Name.Should().Be("WSJF");
        family.State.Should().Be(ScoringModelFamilyState.Active);

        var persisted = family.Versions.Should().ContainSingle().Subject;
        persisted.Version.Should().Be(1);
        persisted.State.Should().Be(ScoringModelVersionState.Proposed);
        persisted.Criteria.Should().HaveCount(4);
        persisted.Outputs.Should().HaveCount(2);
        persisted.Outputs.Single(o => o.IsPrimary).Token.Should().Be("WSJF");
        _dbContext.SaveChangesCallCount.Should().Be(1);
    }
}
