using Wayd.Common.Domain.Metrics;

namespace Wayd.Common.Domain.Tests.Sut.Metrics;

public sealed class MetricUnitTests
{
    public static TheoryData<MetricUnit, string?, bool, bool> Units => new()
    {
        { MetricUnit.Fixed(" days "), "days", false, false },
        { MetricUnit.Sizing, null, true, true },
        { MetricUnit.SizingRatio, null, false, true },
        { MetricUnit.None, null, false, false },
    };

    [Theory]
    [MemberData(nameof(Units))]
    public void Unit_ShouldSayItsLabel_WhetherItCountsInSizing_AndWhetherItFollowsSizing(MetricUnit unit, string? label, bool countsInSizing, bool followsSizing)
    {
        // Act
        var actual = (unit.Label, unit.CountsInSizing, unit.FollowsSizing);

        // Assert
        actual.Should().Be((label, countsInSizing, followsSizing));
    }

    [Fact]
    public void Fixed_ShouldRefuse_ABlankLabel()
    {
        // Act
        var create = () => MetricUnit.Fixed(" ");

        // Assert
        create.Should().Throw<ArgumentException>().WithParameterName("label");
    }
}
