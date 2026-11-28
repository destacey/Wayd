using Wayd.Common.Domain.Models;

namespace Wayd.Common.Domain.Tests.Sut.Models;

public sealed class ExternalLinkTests
{
    [Fact]
    public void Build_FillsTheExternalId()
    {
        // Arrange
        const string template = "https://dev.azure.com/contoso/_workitems/edit/{externalId}";

        // Act
        var link = ExternalLink.Build(template, "42");

        // Assert
        link.Should().Be("https://dev.azure.com/contoso/_workitems/edit/42");
    }

    [Fact]
    public void Build_FillsNamedValues_EscapingEachPathSegment()
    {
        // Arrange
        const string template = "https://dev.azure.com/contoso/{projectId}/_sprints/taskboard/{team}/{path}";
        var values = new Dictionary<string, string?>
        {
            ["projectId"] = "b2a6c1f4-0000-0000-0000-000000000001",
            ["TEAM"] = "Team A&B",
            ["path"] = "Atlas/Release 1/Sprint #3",
        };

        // Act
        var link = ExternalLink.Build(template, "17", values);

        // Assert
        link.Should().Be("https://dev.azure.com/contoso/b2a6c1f4-0000-0000-0000-000000000001/_sprints/taskboard/Team%20A%26B/Atlas/Release%201/Sprint%20%233");
    }

    [Theory]
    [InlineData(null, "42")]
    [InlineData(" ", "42")]
    [InlineData("https://dev.azure.com/contoso/_workitems/edit/{externalId}", null)]
    [InlineData("https://dev.azure.com/contoso/_workitems/edit/{externalId}", " ")]
    public void Build_ReturnsNull_WithoutATemplateOrAnExternalId(string? template, string? externalId)
    {
        // Arrange & Act
        var link = ExternalLink.Build(template, externalId);

        // Assert
        link.Should().BeNull();
    }

    [Theory]
    [InlineData("https://dev.azure.com/contoso/{projectId}/{externalId}")]
    [InlineData("https://dev.azure.com/contoso/{externalId")]
    public void Build_ReturnsNull_WhenAPlaceholderCannotBeFilled(string template)
    {
        // Arrange
        var values = new Dictionary<string, string?> { ["projectId"] = " " };

        // Act
        var link = ExternalLink.Build(template, "42", values);

        // Assert
        link.Should().BeNull();
    }
}
