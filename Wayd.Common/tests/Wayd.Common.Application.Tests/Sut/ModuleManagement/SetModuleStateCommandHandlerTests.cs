using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NodaTime;
using NodaTime.Testing;
using Wayd.Common.Application.FeatureManagement;
using Wayd.Common.Application.Interfaces;
using Wayd.Common.Application.ModuleManagement.Commands;
using Wayd.Common.Application.Tests.Infrastructure;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.ModuleManagement;
using Wayd.Common.Domain.ModuleManagement;
using Wayd.Tests.Shared;

namespace Wayd.Common.Application.Tests.Sut.ModuleManagement;

public sealed class SetModuleStateCommandHandlerTests
{
    private static readonly Instant Now = Instant.FromUtc(2026, 12, 13, 12, 0);

    private readonly FakeWaydDbContext _dbContext = new();
    private readonly Mock<IFeatureFlagCacheInvalidator> _cacheInvalidator = new();
    private readonly Mock<ICurrentUser> _currentUser = new();

    public SetModuleStateCommandHandlerTests()
    {
        _currentUser.Setup(u => u.GetUserId()).Returns("admin");
    }

    private SetModuleStateCommandHandler CreateHandler() =>
        new(_dbContext, _cacheInvalidator.Object, _currentUser.Object, new TestingDateTimeProvider(new FakeClock(Now)),
            NullLogger<SetModuleStateCommandHandler>.Instance);

    [Fact]
    public async Task Handle_TurnsTheModuleOn_RecordsWhoDidIt_AndClearsTheCache()
    {
        // Arrange
        var moduleSwitch = ModuleSwitch.Seed(Modules.DemandManagement, false, EventActor.System, Now);
        moduleSwitch.ClearDomainEvents();
        _dbContext.AddModuleSwitch(moduleSwitch);

        // Act
        var result = await CreateHandler().Handle(
            new SetModuleStateCommand(Modules.Names.DemandManagement, true), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        moduleSwitch.IsEnabled.Should().BeTrue();
        moduleSwitch.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<ModuleTurnedOnEvent>()
            .Which.Actor.UserId.Should().Be("admin");
        _dbContext.SaveChangesCallCount.Should().Be(1);
        _dbContext.CommitCallCount.Should().Be(1);
        _cacheInvalidator.Verify(c => c.InvalidateCache(), Times.Once);
    }

    [Fact]
    public async Task Handle_SavesNothing_WhenTheModuleIsAlreadyInThatState()
    {
        // Arrange
        _dbContext.AddModuleSwitch(ModuleSwitch.Seed(Modules.ProductManagement, true, EventActor.System, Now));

        // Act
        var result = await CreateHandler().Handle(
            new SetModuleStateCommand(Modules.Names.ProductManagement, true), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _dbContext.SaveChangesCallCount.Should().Be(0);
        _dbContext.CommitCallCount.Should().Be(0);
        _cacheInvalidator.Verify(c => c.InvalidateCache(), Times.Never);
    }

    [Fact]
    public async Task Handle_SeedsTheSwitch_WhenNoneIsStored()
    {
        // Act
        var result = await CreateHandler().Handle(
            new SetModuleStateCommand(Modules.Names.ProductManagement, true), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _dbContext.ModuleSwitches.Should().ContainSingle(m => m.Name == Modules.Names.ProductManagement && m.IsEnabled);
        _dbContext.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_Fails_ForAKeyNoModuleHas()
    {
        // Act
        var result = await CreateHandler().Handle(
            new SetModuleStateCommand("no-such-module", true), TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("No module is named 'no-such-module'.");
        _dbContext.SaveChangesCallCount.Should().Be(0);
    }
}
