using Microsoft.AspNetCore.Components;
using Rookie.Web.Formatting;
using Rookie.Web.Memories;
using Rookie.Web.Sessions;

namespace Rookie.Web.Components.ChatWindow;

public partial class MessageBubble : ComponentBase
{
    private (string Content, int? Links)? _rendered;
    private MarkupString _html;

    [Parameter, EditorRequired] public ChatMessage Message { get; set; } = default!;

    /// <summary>When set, only these addresses become links.</summary>
    [Parameter] public IReadOnlySet<string>? AllowedLinks { get; set; }

    /// <summary>Memories saved after this reply.</summary>
    [Parameter] public IReadOnlyList<Memory> Saved { get; set; } = [];

    [Inject] private MarkdownRenderer Markdown { get; set; } = default!;

    private bool IsThinking => Message.Status == MessageStatus.Streaming && Message.Content.Length == 0;

    private bool IsReadingResults =>
        Message.Status == MessageStatus.Streaming && Message.Searches.Count > 0 && Message.Content.Length == 0;

    protected override void OnParametersSet()
    {
        // Converting Markdown is the costly part, so only do it when the text changes.
        var input = (Message.Content, AllowedLinks?.Count);
        if (Message.Role == ChatRole.Assistant && input != _rendered)
        {
            _rendered = input;
            _html = new MarkupString(Markdown.ToHtml(Message.Content, AllowedLinks));
        }
    }
}
