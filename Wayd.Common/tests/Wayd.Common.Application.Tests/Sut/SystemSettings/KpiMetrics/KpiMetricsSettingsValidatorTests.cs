using AwesomeAssertions;
using Wayd.Common.Application.SystemSettings.KpiMetrics;
using Wayd.Common.Domain.Settings;

namespace Wayd.Common.Application.Tests.Sut.SystemSettings.KpiMetrics;

public class KpiMetricsSettingsValidatorTests
{
    private readonly KpiMetricsSettingsValidator _sut = new();

    [Fact]
    public void Validate_AcceptsTheDefaults()
    {
        // Act
        var result = _sut.Validate(new KpiMetricsSettings());

        // Assert
        result.IsValid.Should().BeTrue();
        new KpiMetricsSettings().SettleDays.Should().Be(14);
    }

    [Theory]
    [InlineData(KpiMetricsSettings.MinSettleDays, true)]
    [InlineData(KpiMetricsSettings.MaxSettleDays, true)]
    [InlineData(KpiMetricsSettings.MinSettleDays - 1, false)]
    [InlineData(KpiMetricsSettings.MaxSettleDays + 1, false)]
    public void Validate_BoundsTheSettlePeriod(int settleDays, bool isValid)
    {
        // Act
        var result = _sut.Validate(new KpiMetricsSettings { SettleDays = settleDays });

        // Assert
        result.IsValid.Should().Be(isValid);
    }
}
