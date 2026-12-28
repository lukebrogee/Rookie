using Rookie.Web.Formatting;

namespace Rookie.Tests.Formatting;

public class MarkdownRendererTests
{
    private readonly MarkdownRenderer _renderer = new();

    [Fact]
    public void RendersCodeBlocks() =>
        Assert.Contains("<pre><code class=\"language-bash\">ls", _renderer.ToHtml("```bash\nls\n```"));

    [Theory]
    [InlineData("<script>alert(1)</script>", "<script")]
    [InlineData("<img src=x onerror=alert(1)>", "<img")]
    [InlineData("[go](javascript:alert(1))", "javascript:")]
    [InlineData("<javascript:alert(1)>", "href=\"javascript:")]
    [InlineData("![x](https://example.com/a.png)", "<img")]
    [InlineData("# Title {onclick=alert(1)}", "<h1 onclick")]
    public void BlocksUnsafeContent(string markdown, string forbidden) =>
        Assert.DoesNotContain(forbidden, _renderer.ToHtml(markdown));

    [Theory]
    [InlineData("[click](https://evil.example/?d=secret)")]
    [InlineData("https://evil.example/?d=secret")]
    [InlineData("<https://evil.example/?d=secret>")]
    [InlineData("![x](https://evil.example/?d=secret)")]
    [InlineData("[click][r]\n\n[r]: https://evil.example/?d=secret")]
    [InlineData("<me@evil.example>")]
    [InlineData("[see https://evil.example](https://evil.example/?d=secret)")]
    [InlineData("[more](https://example.com/page?d=secret)")]
    public void RestrictedLinks_AreNotClickable(string markdown)
    {
        var html = _renderer.ToHtml(markdown, new HashSet<string> { "https://example.com/page" });

        Assert.DoesNotContain("<a ", html);
        Assert.Contains("evil.example", html.Replace("example.com/page", "evil.example"));
    }

    [Fact]
    public void RestrictedLinks_KeepReturnedSources()
    {
        var html = _renderer.ToHtml(
            "[**the page**](https://example.com/page) and [other](https://evil.example)",
            new HashSet<string> { "https://example.com/page" });

        Assert.Contains("href=\"https://example.com/page\"", html);
        Assert.Contains("other (https://evil.example)", html);
    }

    [Fact]
    public void WebLinksOpenInNewTab() =>
        Assert.Contains("target=\"_blank\"", _renderer.ToHtml("[site](https://example.com)"));
}
