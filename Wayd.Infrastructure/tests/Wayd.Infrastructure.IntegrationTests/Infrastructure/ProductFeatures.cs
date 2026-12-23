using Moq;
using Wayd.Common.Application.FeatureManagement;
using Wayd.Common.Domain.ModuleManagement;

namespace Wayd.Infrastructure.IntegrationTests.Infrastructure;

/// <summary>The feature state for tests that administer Product Management's workflows, which are hidden while it is off.</summary>
internal static class ProductFeatures
{
    /// <summary>Reads the Product Management module as on and everything else as off.</summary>
    public static IFeatureFlags On()
    {
        var featureFlags = new Mock<IFeatureFlags>();
        featureFlags.Setup(f => f.IsEnabled(Modules.Names.ProductManagement, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        return featureFlags.Object;
    }
}
