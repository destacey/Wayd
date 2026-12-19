using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using NodaTime;
using NodaTime.Testing;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.Scoring.ScoringModels;
using Wayd.Common.Application.Scoring.ScoringModels.Commands;
using Wayd.Common.Application.Tests.Infrastructure;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Scoring;
using Wayd.Common.Domain.Scoring.Enums;
using Wayd.Common.Domain.Tests.Data;
using Wayd.Tests.Shared;

namespace Wayd.Common.Application.Tests.Sut.Scoring.ScoringModels.Commands;

public class UpdateScoringModelVersionCommandHandlerTests
{
    private readonly FakeWaydDbContext _dbContext = new();
    private readonly Mock<ICurrentUser> _currentUser = new();
    private readonly TestingDateTimeProvider _dateTimeProvider = new(new FakeClock(Instant.FromUtc(2026, 1, 15, 9, 30)));
    private readonly ScoringModelFaker _faker = new();

    private UpdateScoringModelVersionCommandHandler CreateHandler() =>
        new(_dbContext, _currentUser.Object, _dateTimeProvider, NullLogger<UpdateScoringModelVersionCommandHandler>.Instance);

    private ScoringModel Seed(ScoringModel version)
    {
        _dbContext.ScoringModelFamilies.Add(version.Family!);
        _dbContext.ScoringModels.Add(version);
        return version;
    }

    [Fact]
    public async Task Handle_ChangesTheDraftsChangeNote()
    {
        // Arrange
        var draft = Seed(_faker.AsProposedWsjf());

        // Act
        var result = await CreateHandler().Handle(new UpdateScoringModelVersionCommand(draft.Id, "Revised"), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        draft.ChangeNote.Should().Be("Revised");
        _dbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_IsRefused_ForAnActiveVersion()
    {
        // Arrange
        var current = Seed(_faker.AsActiveWsjf());

        // Act
        var result = await CreateHandler().Handle(new UpdateScoringModelVersionCommand(current.Id, "Late"), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        current.ChangeNote.Should().BeNull();
        _dbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldFail_WhenTheVersionIsNotFound()
    {
        // Arrange
        Seed(_faker.AsProposedWsjf());

        // Act
        var result = await CreateHandler().Handle(new UpdateScoringModelVersionCommand(Guid.NewGuid(), "Note"), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("not found");
        _dbContext.SaveChangesCallCount.Should().Be(0);
    }
}
