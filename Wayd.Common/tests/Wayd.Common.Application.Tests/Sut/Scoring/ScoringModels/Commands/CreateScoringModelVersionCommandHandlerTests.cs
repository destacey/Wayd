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

public class CreateScoringModelVersionCommandHandlerTests
{
    private readonly FakeWaydDbContext _dbContext = new();
    private readonly Mock<ICurrentUser> _currentUser = new();
    private readonly TestingDateTimeProvider _dateTimeProvider = new(new FakeClock(Instant.FromUtc(2026, 1, 15, 9, 30)));
    private readonly ScoringModelFaker _faker = new();

    private CreateScoringModelVersionCommandHandler CreateHandler() =>
        new(_dbContext, _currentUser.Object, _dateTimeProvider, NullLogger<CreateScoringModelVersionCommandHandler>.Instance);

    private ScoringModelFamily SeedActiveFamily()
    {
        var current = _faker.AsActiveWsjf();
        _dbContext.ScoringModelFamilies.Add(current.Family!);
        _dbContext.ScoringModels.Add(current);
        return current.Family!;
    }

    [Fact]
    public async Task Handle_AddsADraftCopiedFromTheCurrentVersion()
    {
        // Arrange
        var family = SeedActiveFamily();
        var current = family.CurrentVersion!;

        // Act
        var result = await CreateHandler().Handle(new CreateScoringModelVersionCommand(family.Id, "Revised"), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        var draft = _dbContext.ScoringModels.Should().ContainSingle(v => v.Id == result.Value).Subject;
        draft.Version.Should().Be(2);
        draft.State.Should().Be(ScoringModelVersionState.Proposed);
        draft.ChangeNote.Should().Be("Revised");
        draft.Criteria.Select(c => c.Token).Should().Equal(current.Criteria.Select(c => c.Token));
        _dbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_IsRefused_WhileADraftExists()
    {
        // Arrange
        var family = SeedActiveFamily();
        family.CreateVersion(null, EventActor.System, _dateTimeProvider.Now);

        // Act
        var result = await CreateHandler().Handle(new CreateScoringModelVersionCommand(family.Id, null), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("The scoring model already has a draft version.");
        _dbContext.ScoringModels.Should().ContainSingle();
        _dbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_AnswersConflict_WhenAnotherChangeWasSavedMeanwhile()
    {
        // Arrange
        var family = SeedActiveFamily();
        _dbContext.FailNextSaveWith = new DbUpdateConcurrencyException("stale");

        // Act
        var result = await CreateHandler().Handle(new CreateScoringModelVersionCommand(family.Id, null), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        ScoringModelSaves.IsConflict(result.Error).Should().BeTrue();
    }

    [Fact]
    public async Task Handle_ShouldFail_WhenTheModelIsNotFound()
    {
        // Arrange
        SeedActiveFamily();

        // Act
        var result = await CreateHandler().Handle(new CreateScoringModelVersionCommand(Guid.NewGuid(), null), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("not found");
        _dbContext.SaveChangesCallCount.Should().Be(0);
    }
}
