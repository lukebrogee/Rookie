using Microsoft.AspNetCore.Components;
using Rookie.Web.Formatting;
using Rookie.Web.Sessions;

namespace Rookie.Web.Components.ChatWindow;

public partial class MessageBubble : ComponentBase
{
    private string? _renderedContent;
    private MarkupString _html;

    [Parameter, EditorRequired] public ChatMessage Message { get; set; } = default!;

    [Inject] private MarkdownRenderer Markdown { get; set; } = default!;

    private bool IsThinking => Message.Status == MessageStatus.Streaming && Message.Content.Length == 0;

    private bool IsReadingResults =>
        Message.Status == MessageStatus.Streaming && Message.Searches.Count > 0 && Message.Content.Length == 0;

    protected override void OnParametersSet()
    {
        // Converting Markdown is the costly part, so only do it when the text changes.
        if (Message.Role == ChatRole.Assistant && Message.Content != _renderedContent)
        {
            _renderedContent = Message.Content;
            _html = new MarkupString(Markdown.ToHtml(Message.Content));
        }
    }
}
