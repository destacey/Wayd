using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using ReverseMarkdown;

namespace Wayd.Integrations.AzureDevOps.Utils;

/// <summary>How an Azure DevOps rich-text field holds its value.</summary>
/// <remarks>Public only so the tests can take it as a theory parameter; nothing outside this assembly uses it.</remarks>
public enum RichTextFormat
{
    /// <summary>Azure DevOps did not say: the response's <c>multilineFieldsFormat</c> was missing or empty.</summary>
    Unknown,

    /// <summary>HTML, the format of every rich-text field an organization has not switched to Markdown.</summary>
    Html,

    /// <summary>Markdown, for a field an organization has switched over.</summary>
    Markdown,
}

/// <summary>
/// Turns an Azure DevOps rich-text field (Description, Acceptance Criteria, Repro Steps) into the Markdown
/// Wayd stores, whether the field holds HTML or, where the organization has switched it over, Markdown.
/// </summary>
/// <remarks>
/// <para>
/// Images are never kept as images. One points at an Azure DevOps attachment, or at any site the author chose;
/// rendered in Wayd it would load in every reader's browser, sending the reader's Azure DevOps cookies along or
/// telling a third party who read the item. Each becomes a link to the image instead, or its alt text where it
/// has no web address or already sits inside a link. Person mentions become plain <c>@Name</c> text, since the
/// link Azure DevOps gives them goes nowhere, and a link to anything but a web or mail address keeps only its text.
/// </para>
/// <para>
/// Both formats get the same treatment, because the stored text is served as it is by the API and the MCP server,
/// not only to the web client, which sanitizes what it renders. HTML left in a Markdown field keeps only the
/// elements and attributes in <see cref="_allowedHtml"/>; code is never touched.
/// </para>
/// </remarks>
internal static partial class RichTextMarkdown
{
    private const string DefaultImageLabel = "Image";

    /// <summary>
    /// Deeper than this, HTML is kept as its text alone. The converter recurses once per level, and a stack overflow
    /// cannot be caught: one hand-made description nested thousands deep would take the API host down with it.
    /// </summary>
    internal const int MaxHtmlDepth = 256;

    /// <summary>Elements whose text is code, which Markdown shows as written and so must not be escaped.</summary>
    private static readonly HashSet<string> _codeElements = new(StringComparer.OrdinalIgnoreCase) { "code", "pre", "kbd", "samp" };

    /// <summary>
    /// The HTML a Markdown field may keep, by element, with the attributes each may keep. Every other tag is dropped
    /// and its text kept; <c>a</c> and <c>img</c> are rebuilt separately.
    /// </summary>
    private static readonly Dictionary<string, string[]> _allowedHtml = new(StringComparer.OrdinalIgnoreCase)
    {
        ["abbr"] = [], ["b"] = [], ["big"] = [], ["blockquote"] = [], ["br"] = [], ["caption"] = [], ["cite"] = [],
        ["code"] = [], ["col"] = ["span"], ["colgroup"] = ["span"], ["dd"] = [], ["del"] = [], ["details"] = [],
        ["dfn"] = [], ["div"] = [], ["dl"] = [], ["dt"] = [], ["em"] = [], ["h1"] = [], ["h2"] = [], ["h3"] = [],
        ["h4"] = [], ["h5"] = [], ["h6"] = [], ["hr"] = [], ["i"] = [], ["ins"] = [], ["kbd"] = [], ["li"] = [],
        ["mark"] = [], ["ol"] = ["start"], ["p"] = [], ["pre"] = [], ["q"] = [], ["rp"] = [], ["rt"] = [],
        ["ruby"] = [], ["s"] = [], ["samp"] = [], ["small"] = [], ["span"] = [], ["strike"] = [], ["strong"] = [],
        ["sub"] = [], ["summary"] = [], ["sup"] = [], ["table"] = [], ["tbody"] = [], ["td"] = ["colspan", "rowspan"],
        ["tfoot"] = [], ["th"] = ["colspan", "rowspan"], ["thead"] = [], ["tr"] = [], ["tt"] = [], ["u"] = [],
        ["ul"] = [], ["var"] = [],
    };

    /// <summary>
    /// HTML elements a Markdown field loses, keeping their text: the rest of HTML outside <see cref="_allowedHtml"/>.
    /// A tag named for none of these is no element at all, and is kept as the text it was written as.
    /// </summary>
    private static readonly HashSet<string> _droppedHtml = new(StringComparer.OrdinalIgnoreCase)
    {
        "address", "area", "article", "aside", "audio", "base", "basefont", "bdi", "bdo", "blink", "body", "button",
        "canvas", "center", "data", "datalist", "dialog", "dir", "fieldset", "figcaption", "figure", "font", "footer",
        "form", "head", "header", "hgroup", "html", "input", "isindex", "label", "legend", "link", "main", "map",
        "marquee", "menu", "meta", "meter", "nav", "nobr", "optgroup", "option", "output", "param", "picture", "portal",
        "progress", "search", "section", "select", "slot", "source", "time", "track", "video", "wbr",
    };

    private static readonly MarkdownPipeline _markdownPipeline = new MarkdownPipelineBuilder().UsePreciseSourceLocation().Build();

    /// <summary>
    /// The field as Markdown, or null when it is empty. A field that cannot be converted, such as one nested too
    /// deep for the parser, is kept as its plain text rather than failing the sync of every item read with it.
    /// </summary>
    /// <param name="value">The field's value as Azure DevOps returned it.</param>
    /// <param name="format">How the field holds its value, from the item's <c>multilineFieldsFormat</c>.</param>
    internal static string? ToMarkdown(string? value, RichTextFormat format) => ToMarkdown(value, format, out _);

    /// <inheritdoc cref="ToMarkdown(string?, RichTextFormat)"/>
    /// <param name="value">The field's value as Azure DevOps returned it.</param>
    /// <param name="format">How the field holds its value, from the item's <c>multilineFieldsFormat</c>.</param>
    /// <param name="keptAsPlainText">
    /// Why the field could not be converted and was kept as its plain text; null when it was converted.
    /// </param>
    internal static string? ToMarkdown(string? value, RichTextFormat format, out Exception? keptAsPlainText)
    {
        keptAsPlainText = null;
        if (string.IsNullOrWhiteSpace(value))
            return null;

        // With no format reported, text with no HTML tags is kept as written: converting it as HTML would collapse
        // its line breaks and escape its Markdown, garbling a field that was Markdown all along.
        var isMarkdown = format == RichTextFormat.Markdown
            || (format == RichTextFormat.Unknown && !LooksLikeHtml(value));

        try
        {
            return NullIfBlank(isMarkdown ? CleanMarkdown(value) : ConvertHtml(value));
        }
        catch (Exception ex)
        {
            // Markdig refuses deeply nested Markdown with an ArgumentException; anything else a pathological value
            // provokes lands here too.
            keptAsPlainText = ex;
            return NullIfBlank(PlainText(isMarkdown ? value : WebUtility.HtmlDecode(AnyHtmlTag().Replace(value, " "))));
        }
    }

    private static string ConvertHtml(string html)
    {
        var parser = new HtmlParser();
        using var document = parser.ParseDocument(html);
        var body = document.Body;
        if (body is null)
            return string.Empty;

        if (DepthExceeds(body, MaxHtmlDepth))
            return PlainText(body.TextContent);

        // A work item mention carries the item's web address and stays a link; a person mention's goes nowhere.
        foreach (var mention in body.QuerySelectorAll("a[data-vss-mention]").ToList())
        {
            if (!IsWebAddress(mention.GetAttribute("href")?.Trim()))
                mention.Replace(document.CreateTextNode(mention.TextContent));
        }

        foreach (var link in body.QuerySelectorAll("a[href]").ToList())
        {
            if (!IsLinkAddress(link.GetAttribute("href")?.Trim()))
                link.Replace(document.CreateTextNode(link.TextContent));
        }

        foreach (var image in body.QuerySelectorAll("img").ToList())
            image.Replace(ImageReplacement(document, image));

        foreach (var removed in body.QuerySelectorAll(RemovedElements).ToList())
            removed.Remove();

        // The converter passes what Markdown cannot hold, such as a table inside a table, through as HTML, so
        // attributes are cut back here to those safe to serve.
        foreach (var element in body.QuerySelectorAll("*"))
        {
            foreach (var attribute in element.Attributes.ToList())
            {
                if (!IsKeptHtmlAttribute(element.LocalName, attribute.Name))
                    element.RemoveAttribute(attribute.Name);
            }
        }

        EscapeText(body);

        var converter = new Converter(new Config
        {
            GithubFlavored = true,
            Tags = { Unknown = Config.UnknownTagsOption.Bypass },
            // Fixed, so the stored text does not depend on which operating system ran the sync. Line starts are
            // escaped so a paragraph that begins "# " or "1. " stays the text it was rather than becoming a
            // heading or a list.
            Formatting = { RemoveComments = true, OutputLineEnding = "\n", EscapeLineStarts = true },
            Links = { SmartHref = true },
        });

        return converter.Convert(body.InnerHtml).Trim();
    }

    /// <summary>Elements whose content is script, style or something embedded, dropped content and all.</summary>
    private const string RemovedElements = "script, style, iframe, object, embed, template, noscript, noembed, noframes, textarea, select, title, svg, math, frame, frameset, applet, link, meta, base, form, input, button";

    /// <summary>
    /// Whether an attribute survives HTML conversion: a link's address (already checked), table spans, a list's
    /// start, and the class that names a code block's language.
    /// </summary>
    private static bool IsKeptHtmlAttribute(string element, string attribute) => (element, attribute) switch
    {
        ("a", "href") => true,
        ("td" or "th", "colspan" or "rowspan") => true,
        ("col" or "colgroup", "span") => true,
        ("ol", "start") => true,
        ("pre" or "code", "class") => true,
        _ => false,
    };

    private static bool DepthExceeds(IElement root, int maxDepth)
    {
        var pending = new Stack<(IElement Element, int Depth)>();
        pending.Push((root, 0));
        while (pending.TryPop(out var item))
        {
            if (item.Depth > maxDepth)
                return true;
            foreach (var child in item.Element.Children)
                pending.Push((child, item.Depth + 1));
        }
        return false;
    }

    /// <summary>
    /// Escapes, in every text node outside code, the characters the converter leaves alone that Markdown would read
    /// as markup: a <c>[</c> that would start a link or image, a backtick that would start code, a <c>~</c> that
    /// would strike text through, an <c>&amp;</c> that would start an entity, and the backslash itself. Without it,
    /// text an author typed in Azure DevOps, such as <c>![x](address)</c>, would become a live image in Wayd.
    /// </summary>
    private static void EscapeText(IElement root)
    {
        var pending = new Stack<IElement>();
        pending.Push(root);
        while (pending.TryPop(out var element))
        {
            foreach (var child in element.ChildNodes)
            {
                if (child is IText text)
                    text.Data = Escape(text.Data, @"\[`~");
                else if (child is IElement childElement && !_codeElements.Contains(childElement.LocalName))
                    pending.Push(childElement);
            }
        }
    }

    /// <summary>
    /// A link to an image Azure DevOps hosts, or its alt text when it has no web address or already sits inside a
    /// link, where a second link would nest.
    /// </summary>
    private static INode ImageReplacement(IDocument document, IElement image)
    {
        var alt = image.GetAttribute("alt")?.Trim();
        var src = image.GetAttribute("src")?.Trim();

        if (!IsWebAddress(src) || image.Closest("a") is not null)
            return document.CreateTextNode(string.IsNullOrEmpty(alt) ? string.Empty : alt);

        var link = document.CreateElement("a");
        link.SetAttribute("href", src);
        link.TextContent = string.IsNullOrEmpty(alt) ? DefaultImageLabel : alt;
        return link;
    }

    /// <summary>
    /// Markdown with its images, unsafe links and HTML made safe, and everything else, code included, kept exactly
    /// as written.
    /// </summary>
    private static string CleanMarkdown(string value)
    {
        var markdown = value.ReplaceLineEndings("\n");
        var edits = new MarkdownEdits(markdown);
        edits.Collect(Markdown.Parse(markdown, _markdownPipeline));
        return edits.Apply().Trim();
    }

    /// <summary>
    /// The replacements one Markdown text needs, each over the exact span of the syntax it replaces, found by walking
    /// the parsed document in order without recursion.
    /// </summary>
    private sealed class MarkdownEdits(string markdown)
    {
        private readonly List<(int Start, int Length, string Text)> _edits = [];

        /// <summary>How many raw <c>&lt;a&gt;</c> tags are open, so an image inside one becomes text, not a link.</summary>
        private int _openHtmlLinks;

        public void Collect(MarkdownDocument document)
        {
            var pending = new Stack<(MarkdownObject Node, bool InLink)>();
            pending.Push((document, false));
            while (pending.TryPop(out var item))
            {
                switch (item.Node)
                {
                    case HtmlBlock block:
                        Replace(block, CleanHtml(Source(block), asMarkdown: false, item.InLink));
                        break;

                    case HtmlInline html:
                        Replace(html, CleanHtml(Source(html), asMarkdown: true, item.InLink));
                        break;

                    case AutolinkInline autolink:
                        if (!IsLinkAddress(autolink.IsEmail ? $"mailto:{autolink.Url}" : autolink.Url))
                            Replace(autolink, Escape(autolink.Url, MarkdownSpecials));
                        break;

                    case LinkInline { IsImage: true } image:
                        Replace(image, ImageAsMarkdown(image.Url, TextOf(image), item.InLink || _openHtmlLinks > 0));
                        break;

                    case LinkInline link when !IsLinkAddress(link.Url):
                        Replace(link, Escape(TextOf(link), MarkdownSpecials));
                        break;

                    case ContainerInline container:
                        PushInOrder(pending, Children(container), item.InLink || container is LinkInline);
                        break;

                    case LeafBlock { Inline: not null } leaf:
                        pending.Push((leaf.Inline, false));
                        break;

                    case ContainerBlock container:
                        PushInOrder(pending, container, false);
                        break;
                }
            }
        }

        public string Apply()
        {
            var result = new StringBuilder(markdown);
            foreach (var (start, length, text) in _edits.OrderByDescending(e => e.Start))
                result.Remove(start, length).Insert(start, text);
            return result.ToString();
        }

        private string Source(MarkdownObject node) => markdown.Substring(node.Span.Start, node.Span.Length);

        private void Replace(MarkdownObject node, string text)
        {
            if (node.Span.Start >= 0 && node.Span.Length > 0)
                _edits.Add((node.Span.Start, node.Span.Length, text));
        }

        private string CleanHtml(string html, bool asMarkdown, bool inLink)
        {
            var cleaned = RemovedHtml().Replace(html, string.Empty);
            return HtmlTag().Replace(cleaned, tag => CleanTag(tag, asMarkdown, inLink));
        }

        private string CleanTag(Match tag, bool asMarkdown, bool inLink)
        {
            var closing = tag.Groups["close"].Success;
            var name = tag.Groups["name"].Value.ToLowerInvariant();

            switch (name)
            {
                case "a" when closing:
                    _openHtmlLinks = Math.Max(0, _openHtmlLinks - 1);
                    return "</a>";

                case "a":
                    _openHtmlLinks++;
                    var href = Attribute(tag.Value, "href");
                    return IsLinkAddress(href) ? $"<a href=\"{WebUtility.HtmlEncode(href)}\">" : "<a>";

                case "img" or "image" when closing:
                    return string.Empty;

                case "img" or "image":
                    var src = Attribute(tag.Value, "src");
                    var alt = Attribute(tag.Value, "alt")?.Trim() ?? string.Empty;
                    var nested = inLink || _openHtmlLinks > 0;
                    if (asMarkdown)
                        return ImageAsMarkdown(src, alt, nested);
                    if (nested || !IsWebAddress(src))
                        return WebUtility.HtmlEncode(alt);
                    return $"<a href=\"{WebUtility.HtmlEncode(src)}\">{WebUtility.HtmlEncode(alt.Length == 0 ? DefaultImageLabel : alt)}</a>";
            }

            if (!_allowedHtml.TryGetValue(name, out var attributes))
            {
                // Something like List<string> is text an author meant to show, not an element to hide.
                if (!_droppedHtml.Contains(name))
                    return asMarkdown ? $@"\{tag.Value}" : WebUtility.HtmlEncode(tag.Value);
                return string.Empty;
            }
            if (closing)
                return $"</{name}>";

            var kept = new StringBuilder($"<{name}");
            foreach (var attribute in attributes)
            {
                var attributeValue = Attribute(tag.Value, attribute);
                if (attributeValue is not null && attributeValue.All(char.IsAsciiDigit) && attributeValue.Length is > 0 and < 5)
                    kept.Append($" {attribute}=\"{attributeValue}\"");
            }
            return kept.Append('>').ToString();
        }

        private static void PushInOrder<T>(Stack<(MarkdownObject, bool)> pending, IEnumerable<T> children, bool inLink)
            where T : MarkdownObject
        {
            foreach (var child in children.Reverse())
                pending.Push((child, inLink));
        }

        private static IEnumerable<Inline> Children(ContainerInline container)
        {
            for (var child = container.FirstChild; child is not null; child = child.NextSibling)
                yield return child;
        }

        /// <summary>The text a reader sees in a link or image label, without its markup.</summary>
        private static string TextOf(ContainerInline container)
        {
            var text = new StringBuilder();
            var pending = new Stack<Inline>();
            PushChildren(container);
            while (pending.TryPop(out var inline))
            {
                switch (inline)
                {
                    case LiteralInline literal:
                        text.Append(literal.Content.ToString());
                        break;
                    case CodeInline code:
                        text.Append(code.Content);
                        break;
                    case HtmlEntityInline entity:
                        text.Append(entity.Transcoded.ToString());
                        break;
                    case LineBreakInline:
                        text.Append(' ');
                        break;
                    case ContainerInline inner:
                        PushChildren(inner);
                        break;
                }
            }
            return text.ToString().Trim();

            void PushChildren(ContainerInline parent)
            {
                foreach (var child in Children(parent).Reverse())
                    pending.Push(child);
            }
        }
    }

    /// <summary>A Markdown link to an image, or its alt text where it has no web address or a link would nest.</summary>
    private static string ImageAsMarkdown(string? src, string alt, bool insideLink)
    {
        if (insideLink || !IsWebAddress(src))
            return Escape(alt, MarkdownSpecials);

        return $"[{Escape(alt.Length == 0 ? DefaultImageLabel : alt, MarkdownSpecials)}]({LinkDestination(src!)})";
    }

    /// <summary>
    /// An address as a Markdown link destination, with the characters that would end or break it percent-encoded.
    /// </summary>
    private static string LinkDestination(string address) =>
        address.Replace(" ", "%20").Replace("(", "%28").Replace(")", "%29").Replace("<", "%3C").Replace(">", "%3E");

    /// <summary>An attribute's value from one tag, entities decoded; null when the tag does not carry it.</summary>
    private static string? Attribute(string tag, string name)
    {
        var match = Regex.Match(tag, $"""(?<![\w-]){name}\s*=\s*(?:"(?<v>[^"]*)"|'(?<v>[^']*)'|(?<v>[^\s>]+))""", RegexOptions.IgnoreCase);
        return match.Success ? WebUtility.HtmlDecode(match.Groups["v"].Value).Trim() : null;
    }

    /// <summary>The characters escaped in text placed inline in Markdown, such as a link label.</summary>
    private const string MarkdownSpecials = @"\`*_[]<~";

    /// <summary>
    /// The text with each of <paramref name="specials"/> backslash-escaped, and an <c>&amp;</c> escaped where it
    /// would start an entity.
    /// </summary>
    private static string Escape(string text, string specials)
    {
        var escaped = new StringBuilder(text.Length + 8);
        for (var i = 0; i < text.Length; i++)
        {
            var character = text[i];
            if (specials.Contains(character) || (character == '&' && EntityStart().IsMatch(text.AsSpan(i))))
                escaped.Append('\\');
            escaped.Append(character);
        }
        return escaped.ToString();
    }

    /// <summary>Text as Markdown that shows it exactly as written: every ASCII punctuation mark escaped, line by line.</summary>
    private static string PlainText(string text)
    {
        var plain = new StringBuilder(text.Length + text.Length / 4);
        foreach (var line in text.ReplaceLineEndings("\n").Split('\n'))
        {
            foreach (var character in line.TrimStart())
            {
                if (char.IsAscii(character) && (char.IsPunctuation(character) || char.IsSymbol(character)))
                    plain.Append('\\');
                plain.Append(character);
            }
            plain.Append('\n');
        }
        return plain.ToString().Trim();
    }

    private static bool IsWebAddress(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);

    /// <summary>
    /// Whether a link may keep its address: a web or mail address, or one inside the page. Anything else, such as
    /// <c>javascript:</c>, would be handed to every reader of the API and MCP server that serve this text.
    /// </summary>
    private static bool IsLinkAddress(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return false;
        if (value.StartsWith('#'))
            return true;
        return Uri.TryCreate(value, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeMailto);
    }

    private static bool LooksLikeHtml(string value) => KnownHtmlTag().IsMatch(value);

    private static string? NullIfBlank(string value) => string.IsNullOrWhiteSpace(value) ? null : value;

    /// <summary>
    /// A tag of an element the Azure DevOps editor writes. Only these count, so Markdown that mentions a type such as
    /// <c>List&lt;string&gt;</c> is not mistaken for HTML.
    /// </summary>
    [GeneratedRegex(@"</?(?:a|b|blockquote|br|code|del|div|em|font|h[1-6]|hr|i|img|li|ol|p|pre|s|span|strike|strong|sub|sup|table|tbody|td|th|thead|tr|u|ul)(?:\s[^<>]*)?/?>", RegexOptions.IgnoreCase)]
    private static partial Regex KnownHtmlTag();

    /// <summary>Any tag, for the plain-text fallback.</summary>
    [GeneratedRegex(@"<[^<>]*>")]
    private static partial Regex AnyHtmlTag();

    /// <summary>
    /// One tag; a quoted attribute value may hold a <c>&gt;</c>, as a browser reads it. <c>image</c> counts, since
    /// browsers read it as <c>img</c>.
    /// </summary>
    [GeneratedRegex("""<(?<close>/)?(?<name>[a-zA-Z][a-zA-Z0-9:-]*)(?:[^>"']|"[^"]*"|'[^']*')*>""")]
    private static partial Regex HtmlTag();

    /// <summary>
    /// What HTML in Markdown loses outright, content and all: comments, declarations and processing instructions, and
    /// the elements whose content is script, style or something embedded, to their closing tag or the end.
    /// </summary>
    [GeneratedRegex(@"<!--[\s\S]*?(?:-->|$)|<![\s\S]*?(?:>|$)|<\?[\s\S]*?(?:>|$)|<(?<raw>script|style|iframe|object|embed|template|noscript|noembed|noframes|textarea|title|svg|math|xmp|plaintext|frameset|frame|applet)\b[\s\S]*?(?:</\k<raw>\s*>|$)", RegexOptions.IgnoreCase)]
    private static partial Regex RemovedHtml();

    /// <summary>A character reference: what an <c>&amp;</c> starts in Markdown.</summary>
    [GeneratedRegex(@"^&(?:#[0-9]{1,7}|#[xX][0-9a-fA-F]{1,6}|[a-zA-Z][a-zA-Z0-9]{1,31});")]
    private static partial Regex EntityStart();
}
