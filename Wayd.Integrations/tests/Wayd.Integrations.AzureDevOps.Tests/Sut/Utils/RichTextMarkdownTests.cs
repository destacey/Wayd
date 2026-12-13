using Wayd.Integrations.AzureDevOps.Utils;

namespace Wayd.Integrations.AzureDevOps.Tests.Sut.Utils;

public class RichTextMarkdownTests
{
    [Theory]
    [InlineData(null, RichTextFormat.Unknown)]
    [InlineData("", RichTextFormat.Html)]
    [InlineData("   ", RichTextFormat.Markdown)]
    [InlineData("<div><br></div>", RichTextFormat.Html)]
    [InlineData("<div>&nbsp;</div>", RichTextFormat.Html)]
    public void ToMarkdown_WithNothingToShow_ReturnsNull(string? value, RichTextFormat format)
    {
        // Act
        var result = RichTextMarkdown.ToMarkdown(value, format);

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public void ToMarkdown_WithHtml_ConvertsFormattingAndParagraphs()
    {
        // Arrange
        const string html = "<div>Hello <b>world</b></div><div>Tom &amp; Jerry</div><ul><li>One</li><li>Two</li></ul>";

        // Act
        var result = RichTextMarkdown.ToMarkdown(html, RichTextFormat.Html);

        // Assert
        result.Should().Be("Hello **world**\n\nTom & Jerry\n\n- One\n- Two");
    }

    [Fact]
    public void ToMarkdown_WithHtmlTable_ConvertsToAMarkdownTable()
    {
        // Arrange
        const string html = "<table><tr><td>a</td><td>b</td></tr><tr><td>c</td><td>d</td></tr></table>";

        // Act
        var result = RichTextMarkdown.ToMarkdown(html, RichTextFormat.Html);

        // Assert
        result.Should().Be("| a | b |\n| --- | --- |\n| c | d |");
    }

    [Fact]
    public void ToMarkdown_WithHtmlCode_KeepsItsTextAsWritten()
    {
        // Arrange - code is shown as written, so nothing in it is escaped
        const string html = "<div><code>a[0] `x`</code></div>";

        // Act
        var result = RichTextMarkdown.ToMarkdown(html, RichTextFormat.Html);

        // Assert
        result.Should().Contain("a[0]").And.NotContain(@"a\[0]");
    }

    [Theory]
    [InlineData("<div># not a heading</div>", @"\# not a heading")]
    [InlineData("<div>1. not a list</div>", @"1\. not a list")]
    [InlineData("<div>![x](https://evil.example/t.gif)</div>", @"!\[x](https://evil.example/t.gif)")]
    [InlineData("<div>[x](https://example.com)</div>", @"\[x](https://example.com)")]
    [InlineData("<div>a `b` c \\ d</div>", @"a \`b\` c \\ d")]
    [InlineData("<div>2 * 3</div>", @"2 \* 3")]
    public void ToMarkdown_WithHtmlTextThatLooksLikeMarkdown_KeepsItText(string html, string expected)
    {
        // Act
        var result = RichTextMarkdown.ToMarkdown(html, RichTextFormat.Html);

        // Assert
        result.Should().Be(expected);
    }

    [Fact]
    public void ToMarkdown_WithMarkdownFormat_KeepsTheTextAsWritten()
    {
        // Arrange - converted as HTML, the line breaks would collapse and the asterisks be escaped
        const string markdown = "## Steps\n\n1. Open *Settings*\n2. Click <b>Save</b>\n";

        // Act
        var result = RichTextMarkdown.ToMarkdown(markdown, RichTextFormat.Markdown);

        // Assert
        result.Should().Be("## Steps\n\n1. Open *Settings*\n2. Click <b>Save</b>");
    }

    [Fact]
    public void ToMarkdown_WithUnknownFormatAndNoMarkup_KeepsTheTextAsWritten()
    {
        // Arrange - text without tags may be Markdown, and must not be escaped
        const string text = "Line *one*\nLine _two_";

        // Act
        var result = RichTextMarkdown.ToMarkdown(text, RichTextFormat.Unknown);

        // Assert
        result.Should().Be(text);
    }

    [Fact]
    public void ToMarkdown_WithUnknownFormatAndHtml_ConvertsIt()
    {
        // Act
        var result = RichTextMarkdown.ToMarkdown("<div>Hello <i>there</i></div>", RichTextFormat.Unknown);

        // Assert
        result.Should().Be("Hello *there*");
    }

    [Fact]
    public void ToMarkdown_WithUnknownFormatAndAnImage_LinksToItInstead()
    {
        // Act
        var result = RichTextMarkdown.ToMarkdown("See ![x](https://evil.example/t.gif)", RichTextFormat.Unknown);

        // Assert
        result.Should().Be("See [x](https://evil.example/t.gif)");
    }

    [Fact]
    public void ToMarkdown_WithAMention_KeepsOnlyTheName()
    {
        // Arrange
        const string html = "<div><a href=\"#\" data-vss-mention=\"version:2.0,1d2c\">@Jane Doe</a> please review</div>";

        // Act
        var result = RichTextMarkdown.ToMarkdown(html, RichTextFormat.Html);

        // Assert
        result.Should().Be("@Jane Doe please review");
    }

    [Theory]
    [InlineData("https://example.com/spec", "See [the spec](https://example.com/spec)")]
    [InlineData("mailto:team@example.com", "See [the spec](mailto:team@example.com)")]
    public void ToMarkdown_WithAWebOrMailLink_KeepsTheLink(string href, string expected)
    {
        // Act
        var result = RichTextMarkdown.ToMarkdown($"<div>See <a href=\"{href}\">the spec</a></div>", RichTextFormat.Html);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:text/html,hi")]
    [InlineData("vbscript:x")]
    public void ToMarkdown_WithALinkToAnythingElse_KeepsOnlyItsText(string href)
    {
        // Act
        var result = RichTextMarkdown.ToMarkdown($"<div>See <a href=\"{href}\">this</a></div>", RichTextFormat.Html);

        // Assert
        result.Should().Be("See this");
    }

    [Theory]
    [InlineData("<img src=\"https://dev.azure.com/o/_apis/wit/attachments/1?fileName=a.png\" alt=\"Login page\">", "[Login page](https://dev.azure.com/o/_apis/wit/attachments/1?fileName=a.png)")]
    [InlineData("<img src=\"https://dev.azure.com/o/_apis/wit/attachments/1\">", "[Image](https://dev.azure.com/o/_apis/wit/attachments/1)")]
    public void ToMarkdown_WithAnHtmlImage_LinksToItInstead(string html, string expected)
    {
        // Act
        var result = RichTextMarkdown.ToMarkdown($"<div>{html}</div>", RichTextFormat.Html);

        // Assert
        result.Should().Be(expected);
    }

    [Fact]
    public void ToMarkdown_WithAnHtmlImageInsideALink_KeepsTheLinkAndTheAltText()
    {
        // Arrange - a link to the image inside the link would nest one link in another
        const string html = "<div><a href=\"https://example.com/\"><img src=\"https://dev.azure.com/a.png\" alt=\"logo\"></a></div>";

        // Act
        var result = RichTextMarkdown.ToMarkdown(html, RichTextFormat.Html);

        // Assert
        result.Should().Be("[logo](https://example.com/)");
    }

    [Fact]
    public void ToMarkdown_WithAnInlineHtmlImage_DropsItButKeepsItsAltText()
    {
        // Act
        var result = RichTextMarkdown.ToMarkdown("<div>Before <img src=\"data:image/png;base64,iVBORw0KGgo=\" alt=\"chart\"> after</div>", RichTextFormat.Html);

        // Assert
        result.Should().Be("Before chart after");
    }

    [Theory]
    [InlineData("See ![shot](https://dev.azure.com/o/a.png)", "See [shot](https://dev.azure.com/o/a.png)")]
    [InlineData("See ![](https://dev.azure.com/o/a.png \"title\")", "See [Image](https://dev.azure.com/o/a.png)")]
    [InlineData("See ![x][r]\n\n[r]: https://evil.example/t.gif", "See [x](https://evil.example/t.gif)\n\n[r]: https://evil.example/t.gif")]
    [InlineData("See ![a [b] c](https://evil.example/t.gif)", @"See [a \[b\] c](https://evil.example/t.gif)")]
    [InlineData("See <img src=\"https://dev.azure.com/o/a.png\" alt=\"shot\" />", "See [shot](https://dev.azure.com/o/a.png)")]
    [InlineData("See <image src=\"https://evil.example/t.gif\">", "See [Image](https://evil.example/t.gif)")]
    [InlineData("See <img src=\"https://e.example/t.gif\" alt=\"a>b\">", "See [a>b](https://e.example/t.gif)")]
    [InlineData("See <img alt=\"x\" data-src=\"y\" src=\"https://e.example/t.gif\">", "See [x](https://e.example/t.gif)")]
    [InlineData("See <img src=\"https://e.example/a (1).png\">", "See [Image](https://e.example/a%20%281%29.png)")]
    [InlineData("See <img src='data:image/png;base64,AAA=' alt='chart'>", "See chart")]
    public void ToMarkdown_WithAnImageInMarkdown_LinksToItInstead(string markdown, string expected)
    {
        // Act
        var result = RichTextMarkdown.ToMarkdown(markdown, RichTextFormat.Markdown);

        // Assert
        result.Should().Be(expected);
    }

    [Fact]
    public void ToMarkdown_WithAScript_DropsIt()
    {
        // Act
        var result = RichTextMarkdown.ToMarkdown("<div>Safe<script>alert(1)</script></div>", RichTextFormat.Html);

        // Assert
        result.Should().Be("Safe");
    }

    [Theory]
    [InlineData("```csharp\nvar first = items![0];\nlet v = vec![1, 2];\nx![]\n```")]
    [InlineData("Call `items![0]` or `<img src=\"https://e.example/a.png\">`")]
    [InlineData("Indented:\n\n    var first = items![0];\n    <script>kept</script>")]
    public void ToMarkdown_WithCodeInMarkdown_KeepsItExactlyAsWritten(string markdown)
    {
        // Act
        var result = RichTextMarkdown.ToMarkdown(markdown, RichTextFormat.Markdown);

        // Assert
        result.Should().Be(markdown);
    }

    [Fact]
    public void ToMarkdown_WithALinkedImageInMarkdown_KeepsTheLinkWithTheAltText()
    {
        // Arrange - a link to the image inside the link would nest one link in another
        const string markdown = "[![Build](https://e.example/badge.svg)](https://e.example/build)";

        // Act
        var result = RichTextMarkdown.ToMarkdown(markdown, RichTextFormat.Markdown);

        // Assert
        result.Should().Be("[Build](https://e.example/build)");
    }

    [Fact]
    public void ToMarkdown_WithAnImageInsideAnHtmlLinkInMarkdown_KeepsOnlyItsAltText()
    {
        // Act
        var result = RichTextMarkdown.ToMarkdown("<a href=\"https://e.example/\">![logo](https://e.example/l.png)</a>", RichTextFormat.Markdown);

        // Assert
        result.Should().Be("<a href=\"https://e.example/\">logo</a>");
    }

    [Theory]
    [InlineData("See [click](javascript:alert(1)) now", "See click now")]
    [InlineData("See [r][d] now\n\n[d]: javascript:alert(1)", "See r now\n\n[d]: javascript:alert(1)")]
    [InlineData("See [a *b*](data:text/html,hi) now", "See a b now")]
    [InlineData("See <javascript:alert(1)> now", "See javascript:alert(1) now")]
    [InlineData("See <a href=\"javascript:alert(1)\">this</a> now", "See <a>this</a> now")]
    [InlineData("See <a href=\"java&#115;cript:alert(1)\">this</a> now", "See <a>this</a> now")]
    public void ToMarkdown_WithAnUnsafeLinkInMarkdown_KeepsOnlyItsText(string markdown, string expected)
    {
        // Act
        var result = RichTextMarkdown.ToMarkdown(markdown, RichTextFormat.Markdown);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("See [the spec](https://example.com/spec) and <https://example.com/a>")]
    [InlineData("Mail <team@example.com> or [us](mailto:team@example.com)")]
    [InlineData("See <a href=\"https://example.com/\">this</a> now")]
    [InlineData("See <a href=\"https://example.com/?a=1&amp;b=2\">this</a> now")]
    public void ToMarkdown_WithASafeLinkInMarkdown_KeepsIt(string markdown)
    {
        // Act
        var result = RichTextMarkdown.ToMarkdown(markdown, RichTextFormat.Markdown);

        // Assert
        result.Should().Be(markdown);
    }

    [Theory]
    [InlineData("Hi <span onclick=\"steal()\" style=\"x\">there</span>", "Hi <span>there</span>")]
    [InlineData("Hi <font color=\"red\">there</font>", "Hi there")]
    [InlineData("Hi <custom-tag>there</custom-tag>", @"Hi \<custom-tag>there\</custom-tag>")]
    [InlineData("Hi <!-- note --> there", "Hi  there")]
    [InlineData("Before\n\n<script>alert(1)</script>\n\nAfter", "Before\n\n\n\nAfter")]
    [InlineData("<table onmouseover=\"x\">\n<tr><td colspan=\"2\" style=\"x\">a</td></tr>\n</table>", "<table>\n<tr><td colspan=\"2\">a</td></tr>\n</table>")]
    [InlineData("<div>\n<img src=\"https://e.example/a.png\" alt=\"a & b\">\n</div>", "<div>\n<a href=\"https://e.example/a.png\">a &amp; b</a>\n</div>")]
    public void ToMarkdown_WithHtmlInMarkdown_KeepsOnlyTheAllowedTagsAndAttributes(string markdown, string expected)
    {
        // Act
        var result = RichTextMarkdown.ToMarkdown(markdown, RichTextFormat.Markdown);

        // Assert
        result.Should().Be(expected);
    }

    [Fact]
    public void ToMarkdown_WithUnknownFormatAndMarkdownNamingAType_ReadsItAsMarkdownAndShowsTheType()
    {
        // Arrange - "<string>" is shaped like a tag but is not one the Azure DevOps editor writes, so the field is
        // Markdown; escaped, the type shows rather than vanishing as an unknown element
        const string markdown = "Returns List<string> items & more\n\n- one\n- two";

        // Act
        var result = RichTextMarkdown.ToMarkdown(markdown, RichTextFormat.Unknown);

        // Assert
        result.Should().Be(@"Returns List\<string> items & more" + "\n\n- one\n- two");
    }

    [Fact]
    public void ToMarkdown_WithAWorkItemMention_KeepsTheLink()
    {
        // Arrange - a person mention's address goes nowhere; a work item mention's goes to the item
        const string html = "<div>Blocked by <a href=\"https://dev.azure.com/o/p/_workitems/edit/123/\" data-vss-mention=\"version:1.0\">#123</a></div>";

        // Act
        var result = RichTextMarkdown.ToMarkdown(html, RichTextFormat.Html);

        // Assert
        result.Should().Be("Blocked by [#123](https://dev.azure.com/o/p/_workitems/edit/123/)");
    }

    [Theory]
    [InlineData("<div>use ~~old~~ flag</div>", @"use \~\~old\~\~ flag")]
    [InlineData("<div>write &amp;lt; for less-than</div>", @"write \&lt; for less-than")]
    [InlineData("<div>Fish &amp; chips</div>", "Fish & chips")]
    public void ToMarkdown_WithHtmlTextThatLooksLikeStrikethroughOrAnEntity_KeepsItText(string html, string expected)
    {
        // Act
        var result = RichTextMarkdown.ToMarkdown(html, RichTextFormat.Html);

        // Assert
        result.Should().Be(expected);
    }

    [Fact]
    public void ToMarkdown_WithHtmlNestedTooDeep_KeepsItsText()
    {
        // Arrange - deep enough to overflow the stack of a converter that recurses once per level
        var html = string.Concat(Enumerable.Repeat("<div>", 100_000)) + "deep [text]";

        // Act
        var result = RichTextMarkdown.ToMarkdown(html, RichTextFormat.Html);

        // Assert
        result.Should().Be(@"deep \[text\]");
    }

    [Fact]
    public void ToMarkdown_WithHtmlAtTheDepthLimit_ConvertsIt()
    {
        // Arrange
        var html = string.Concat(Enumerable.Repeat("<div>", RichTextMarkdown.MaxHtmlDepth - 1)) + "<b>deep</b>";

        // Act
        var result = RichTextMarkdown.ToMarkdown(html, RichTextFormat.Html);

        // Assert
        result.Should().Be("**deep**");
    }

    [Fact]
    public void ToMarkdown_WithMarkdownTheParserRefuses_KeepsItsText()
    {
        // Arrange - the Markdown parser throws on nesting this deep
        var markdown = new string('>', 100_000) + " deep";

        // Act
        var result = RichTextMarkdown.ToMarkdown(markdown, RichTextFormat.Markdown);

        // Assert
        result.Should().Be(string.Concat(Enumerable.Repeat(@"\>", 100_000)) + " deep");
    }

    [Fact]
    public void ToMarkdown_WithMarkdownTheParserRefuses_SaysWhyItKeptTheText()
    {
        // Arrange
        var markdown = new string('>', 100_000) + " deep";

        // Act
        RichTextMarkdown.ToMarkdown(markdown, RichTextFormat.Markdown, out var keptAsPlainText);

        // Assert
        keptAsPlainText.Should().NotBeNull();
    }

    [Fact]
    public void ToMarkdown_WithHtmlItConverts_SaysNothingWasKeptAsPlainText()
    {
        // Arrange
        const string html = "<div>Hello <b>there</b></div>";

        // Act
        RichTextMarkdown.ToMarkdown(html, RichTextFormat.Html, out var keptAsPlainText);

        // Assert
        keptAsPlainText.Should().BeNull();
    }

    [Fact]
    public void ToMarkdown_WithHtmlTheConverterPassesThrough_KeepsOnlyTheSafeAttributes()
    {
        // Arrange - a table inside a table, as pasted from an email, comes through as HTML
        const string html = "<table width=\"100%\"><tr><td style=\"color:red\"><table onclick=\"steal()\"><tr>"
            + "<td colspan=\"2\" style=\"x\"><a href=\"https://e.example/\" style=\"y\" onmouseover=\"z\">go</a>"
            + "<style>td{}</style><script>alert(1)</script></td></tr></table></td></tr></table>";

        // Act
        var result = RichTextMarkdown.ToMarkdown(html, RichTextFormat.Html);

        // Assert
        result.Should().Contain("<td colspan=\"2\"><a href=\"https://e.example/\">go</a></td>")
            .And.NotContainAny("style", "onclick", "onmouseover", "width", "alert", "td{}");
    }
}
