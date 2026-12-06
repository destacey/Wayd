using Wayd.Infrastructure.Auth.Bootstrap;

namespace Wayd.Infrastructure.Tests.Sut.Auth.Bootstrap;

public class BootstrapSettingsTests
{
    private static readonly string LongEnough = new('x', BootstrapSettings.MinimumTokenLength);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ConfiguredToken_IsNull_WhenNoTokenIsSet(string? token)
    {
        // Arrange
        var settings = new BootstrapSettings { Token = token };

        // Act
        var configured = settings.ConfiguredToken;

        // Assert
        configured.Should().BeNull();
        settings.IsValid().Should().BeTrue("an unset token means one is generated");
    }

    [Fact]
    public void ConfiguredToken_DropsSurroundingWhitespace()
    {
        // Arrange — a secret mounted as a file usually ends with a newline nobody types.
        var settings = new BootstrapSettings { Token = $" {LongEnough}\n" };

        // Act
        var configured = settings.ConfiguredToken;

        // Assert
        configured.Should().Be(LongEnough);
    }

    [Fact]
    public void IsValid_IsTrue_ForATokenOfTheMinimumLength()
    {
        // Arrange
        var settings = new BootstrapSettings { Token = LongEnough };

        // Act
        var valid = settings.IsValid();

        // Assert
        valid.Should().BeTrue();
    }

    [Fact]
    public void IsValid_IsFalse_ForATokenShorterThanTheMinimum_EvenWithWhitespacePadding()
    {
        // Arrange
        var settings = new BootstrapSettings { Token = $"{LongEnough[1..]}  " };

        // Act
        var valid = settings.IsValid();

        // Assert
        valid.Should().BeFalse();
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(24, true)]
    [InlineData(720, true)]
    [InlineData(721, false)]
    public void IsValid_HoldsTheTokenLifetimeToOneHourThrough720(int hours, bool expected)
    {
        // Arrange
        var settings = new BootstrapSettings { TokenLifetimeHours = hours };

        // Act
        var valid = settings.IsValid();

        // Assert
        valid.Should().Be(expected);
    }
}
