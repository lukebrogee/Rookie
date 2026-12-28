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

    /// <param name="markdown">The reply text.</param>
    /// <param name="allowedLinks">
    /// When set, only links to exactly these addresses work. Others are written out as plain text.
    /// </param>
    public string ToHtml(string markdown, IReadOnlySet<string>? allowedLinks = null)
    {
        var document = Markdown.Parse(markdown, _pipeline);

        if (allowedLinks is not null)
        {
            WriteOutOtherLinks(document, allowedLinks);
        }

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

    private static void WriteOutOtherLinks(MarkdownDocument document, IReadOnlySet<string> allowedLinks)
    {
        var allowed = allowedLinks.Select(Normalize).ToHashSet(StringComparer.Ordinal);

        // Innermost first, and listed up front because the tree changes underneath.
        foreach (var link in document.Descendants<LinkInline>().Reverse().ToList())
        {
            var url = link.Url ?? "";
            if (allowed.Contains(Normalize(url)))
            {
                continue;
            }

            var label = string.Concat(link.Descendants<LiteralInline>().Select(l => l.Content.ToString()));
            while (link.FirstChild is { } child)
            {
                child.Remove();
                link.InsertBefore(child);
            }

            // Show where it pointed, unless the text already is the address.
            if (url.Length > 0 && label != url)
            {
                link.InsertBefore(new LiteralInline($" ({url})"));
            }

            link.Remove();
        }

        foreach (var link in document.Descendants<AutolinkInline>().ToList())
        {
            if (link.IsEmail || !allowed.Contains(Normalize(link.Url)))
            {
                link.ReplaceBy(new LiteralInline(link.Url));
            }
        }
    }

    private static string Normalize(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.AbsoluteUri : url;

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
