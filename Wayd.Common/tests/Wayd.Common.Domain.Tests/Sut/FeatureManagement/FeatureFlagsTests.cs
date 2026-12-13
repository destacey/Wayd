using Wayd.Common.Domain.FeatureManagement;
using Wayd.Common.Domain.ModuleManagement;

namespace Wayd.Common.Domain.Tests.Sut.FeatureManagement;

public sealed class FeatureFlagsTests
{
    [Fact]
    public void All_ShouldHaveUniqueNames()
    {
        // Arrange
        var names = FeatureFlags.All.Select(d => d.Name.ToLowerInvariant());

        // Act
        var duplicates = names.GroupBy(n => n).Where(g => g.Count() > 1).Select(g => g.Key);

        // Assert
        duplicates.Should().BeEmpty();
    }

    [Fact]
    public void All_ShouldNotReuseAModuleKey()
    {
        // Arrange
        var moduleNames = Modules.All.Select(m => m.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Act
        var reused = FeatureFlags.All.Where(d => moduleNames.Contains(d.Name)).Select(d => d.Name);

        // Assert
        reused.Should().BeEmpty("a module and a flag of the same key would both be served under it, one hiding the other");
    }

    [Fact]
    public void All_ShouldDescribeEveryFlag()
    {
        // Act
        var undescribed = FeatureFlags.All.Where(d => string.IsNullOrWhiteSpace(d.Description)).Select(d => d.Name);

        // Assert
        undescribed.Should().BeEmpty();
    }

    [Fact]
    public void All_ShouldEachDefineAFlagTheSeederCanStore()
    {
        // Act
        var invalid = FeatureFlags.All.Where(d =>
                FeatureFlag.Create(d).IsFailure
                || d.Name != d.Name.Trim().ToLowerInvariant()
                || d.DisplayName.Length > FeatureFlag.DisplayNameMaxLength
                || d.Description.Length > FeatureFlag.DescriptionMaxLength)
            .Select(d => d.Name);

        // Assert
        invalid.Should().BeEmpty();
    }
}
