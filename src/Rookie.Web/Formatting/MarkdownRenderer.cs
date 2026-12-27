using Markdig;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Rookie.Web.Formatting;

/// <summary>
/// Turns a reply into HTML that is safe to put on the page: raw HTML is shown as text,
/// only web and mail links work, and images are not loaded.
/// </summary>
public sealed class MarkdownRenderer
{
    // Do not switch to UseAdvancedExtensions(): it lets a reply add HTML attributes such as onclick.
    private readonly MarkdownPipeline _pipeline = new MarkdownPipelineBuilder()
        .DisableHtml()
        .UsePipeTables()
        .UseTaskLists()
        .UseAutoLinks()
        .UseEmphasisExtras()
        .Build();

    public string ToHtml(string markdown)
    {
        var document = Markdown.Parse(markdown, _pipeline);

        foreach (var link in document.Descendants<LinkInline>())
        {
            // An image becomes a plain link.
            link.IsImage = false;

            if (!IsSafe(link.Url))
            {
                link.Url = "";
            }
            else
            {
                OpenInNewTab(link);
            }
        }

        foreach (var link in document.Descendants<AutolinkInline>())
        {
            if (!link.IsEmail && !IsSafe(link.Url))
            {
                link.Url = "";
            }
            else
            {
                OpenInNewTab(link);
            }
        }

        return document.ToHtml(_pipeline);
    }

    private static bool IsSafe(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeMailto);

    private static void OpenInNewTab(IMarkdownObject link)
    {
        var attributes = link.GetAttributes();
        attributes.AddPropertyIfNotExist("target", "_blank");
        attributes.AddPropertyIfNotExist("rel", "noopener noreferrer");
    }
}
