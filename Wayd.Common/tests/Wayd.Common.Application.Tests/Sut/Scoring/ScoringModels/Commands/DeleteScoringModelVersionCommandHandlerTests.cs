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

public class DeleteScoringModelVersionCommandHandlerTests
{
    private readonly FakeWaydDbContext _dbContext = new();
    private readonly Mock<ICurrentUser> _currentUser = new();
    private readonly TestingDateTimeProvider _dateTimeProvider = new(new FakeClock(Instant.FromUtc(2026, 1, 15, 9, 30)));
    private readonly ScoringModelFaker _faker = new();

    private DeleteScoringModelVersionCommandHandler CreateHandler() =>
        new(_dbContext, _currentUser.Object, _dateTimeProvider, NullLogger<DeleteScoringModelVersionCommandHandler>.Instance);

    [Fact]
    public async Task Handle_RemovesTheDraft()
    {
        // Arrange
        var current = _faker.AsActiveWsjf();
        var family = current.RequireFamily();
        var draft = family.CreateVersion(null, EventActor.System, _dateTimeProvider.Now).Value;
        _dbContext.ScoringModelFamilies.Add(family);
        _dbContext.ScoringModels.AddRange(current, draft);

        // Act
        var result = await CreateHandler().Handle(new DeleteScoringModelVersionCommand(draft.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : null);
        _dbContext.ScoringModels.Should().ContainSingle().Which.Should().BeSameAs(current);
        family.Versions.Should().ContainSingle().Which.Should().BeSameAs(current);
        _dbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_IsRefused_ForTheOnlyVersion()
    {
        // Arrange
        var draft = _faker.AsProposedWsjf();
        _dbContext.ScoringModelFamilies.Add(draft.Family!);
        _dbContext.ScoringModels.Add(draft);

        // Act
        var result = await CreateHandler().Handle(new DeleteScoringModelVersionCommand(draft.Id), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("This is the scoring model's only version; delete the scoring model instead.");
        _dbContext.ScoringModels.Should().ContainSingle();
        _dbContext.SaveChangesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_ShouldFail_WhenTheVersionIsNotFound()
    {
        // Arrange
        var draft = _faker.AsProposedWsjf();
        _dbContext.ScoringModelFamilies.Add(draft.Family!);
        _dbContext.ScoringModels.Add(draft);

        // Act
        var result = await CreateHandler().Handle(new DeleteScoringModelVersionCommand(Guid.NewGuid()), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("not found");
        _dbContext.SaveChangesCallCount.Should().Be(0);
    }
}
