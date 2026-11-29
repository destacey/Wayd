using Wayd.Infrastructure.Persistence.Context;

namespace Wayd.Infrastructure.Tests.Sut.Persistence.Context;

public sealed class WaydDbContextTests
{
    [Theory]
    [InlineData("search", "\"search*\"")]
    [InlineData("say \"hi\"", "\"say \"\"hi\"\"*\"")]
    [InlineData("\"", "\"\"\"*\"")]
    public void ToFullTextPrefixTerm_QuotesThePhraseAndDoublesEmbeddedQuotes(string searchTerm, string expected)
    {
        // Act
        var result = WaydDbContext.ToFullTextPrefixTerm(searchTerm);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("search", true)]
    [InlineData("ATLAS-12", true)]
    [InlineData("\"7\"", true)]
    [InlineData("é", true)]
    [InlineData("!!!", false)]
    [InlineData("-", false)]
    [InlineData("\"\"", false)]
    [InlineData("*", false)]
    [InlineData("  ", false)]
    public void HasFullTextWord_IsTrueOnlyForATermWithALetterOrDigit(string searchTerm, bool expected)
    {
        // Act
        var result = WaydDbContext.HasFullTextWord(searchTerm);

        // Assert
        result.Should().Be(expected);
    }
}
