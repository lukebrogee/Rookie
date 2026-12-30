using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Rookie.Web.Memories;
using Rookie.Web.Sessions;

namespace Rookie.Web.Components.ChatWindow;

public partial class MessageList : ComponentBase
{
    private ElementReference _container;
    private Guid? _shownSession;
    private int _shownCount;

    [Parameter] public ChatSession? Session { get; set; }

    [Parameter] public IReadOnlyList<Memory> Memories { get; set; } = [];

    [Parameter] public bool LoadFailed { get; set; }

    /// <summary>Stays at the bottom while the messages scroll behind it.</summary>
    [Parameter] public RenderFragment? Footer { get; set; }

    [Inject] private IJSRuntime JS { get; set; } = default!;

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // Jump to the bottom for a new message or another chat. Otherwise follow the reply
        // only if the user has not scrolled up.
        var count = Session?.Messages.Count ?? 0;
        var force = Session?.Id != _shownSession || count != _shownCount;
        _shownSession = Session?.Id;
        _shownCount = count;

        await JS.InvokeVoidAsync("rookie.follow", _container, force);
    }
}
