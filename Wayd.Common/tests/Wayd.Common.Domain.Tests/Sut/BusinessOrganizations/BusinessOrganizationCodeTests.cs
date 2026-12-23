using System.Text.Json;
using Wayd.Common.Domain.BusinessOrganizations;

namespace Wayd.Common.Domain.Tests.Sut.BusinessOrganizations;

public sealed class BusinessOrganizationCodeTests
{
    [Theory]
    [InlineData("AB", "AB")]
    [InlineData(" sales ", "SALES")]
    [InlineData("ABCDEFGH10", "ABCDEFGH10")]
    public void Constructor_TrimsAndUppercases(string value, string expected)
    {
        // Act
        var code = new BusinessOrganizationCode(value);

        // Assert
        code.Value.Should().Be(expected);
        BusinessOrganizationCode.IsValid(value).Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("A")]
    [InlineData("ABCDEFGHI10")]
    [InlineData("SA-LES")]
    [InlineData("SA LES")]
    [InlineData("ÉTÉ")]
    public void Constructor_RejectsWhatIsNotACode(string value)
    {
        // Act
        var act = () => new BusinessOrganizationCode(value);

        // Assert
        act.Should().Throw<ArgumentException>();
        BusinessOrganizationCode.IsValid(value).Should().BeFalse();
    }

    [Fact]
    public void Codes_DifferingOnlyInCase_AreEqual_AndSerializeAsPlainText()
    {
        // Arrange
        var code = new BusinessOrganizationCode("sales");

        // Act
        var json = JsonSerializer.Serialize(code);

        // Assert
        code.Should().Be(new BusinessOrganizationCode("SALES"));
        json.Should().Be("\"SALES\"");
    }
}
