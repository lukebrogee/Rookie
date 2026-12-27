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

    [Fact]
    public void WebLinksOpenInNewTab() =>
        Assert.Contains("target=\"_blank\"", _renderer.ToHtml("[site](https://example.com)"));
}
