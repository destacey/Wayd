using AwesomeAssertions;
using NodaTime;
using Wayd.Common.Application.FeatureManagement.Queries;
using Wayd.Common.Application.Tests.Infrastructure;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.FeatureManagement;
using Wayd.Common.Domain.ModuleManagement;
using Wayd.Tests.Shared.Data;

namespace Wayd.Common.Application.Tests.Sut.ModuleManagement;

public sealed class GetClientFeatureFlagsQueryHandlerTests
{
    private static readonly Instant Now = Instant.FromUtc(2026, 12, 13, 12, 0);

    private readonly FakeWaydDbContext _dbContext = new();
    private readonly FeatureFlagFaker _faker = new();

    [Fact]
    public async Task Handle_ListsModulesThatAreOn_AndLeavesOutFlagsOfModulesThatAreOff()
    {
        // Arrange
        _dbContext.AddModuleSwitch(ModuleSwitch.Seed(Modules.ProductManagement, false, EventActor.System, Now));
        _dbContext.AddModuleSwitch(ModuleSwitch.Seed(Modules.DemandManagement, true, EventActor.System, Now));
        _dbContext.AddFeatureFlag(_faker.WithId(1).WithName("incident-management").WithModule(FeatureFlagModule.ProductManagement).AsEnabled().Generate());
        _dbContext.AddFeatureFlag(new FeatureFlagFaker().WithId(2).WithName("kpis").WithModule(FeatureFlagModule.Platform).AsEnabled().Generate());
        _dbContext.AddFeatureFlag(new FeatureFlagFaker().WithId(3).WithName("story-maps").WithModule(FeatureFlagModule.Planning).AsDisabled().Generate());

        // Act
        var result = await new GetClientFeatureFlagsQueryHandler(_dbContext)
            .Handle(new GetClientFeatureFlagsQuery(), TestContext.Current.CancellationToken);

        // Assert
        result.Select(f => f.Name).Should().Equal(Modules.Names.DemandManagement, "kpis");
        result.Should().AllSatisfy(f => f.IsEnabled.Should().BeTrue());
    }
}
