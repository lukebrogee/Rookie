using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Rookie.Web.Sessions;

namespace Rookie.Web.Components.ChatWindow;

public partial class ChatInput : ComponentBase, IDisposable
{
    private ElementReference _textarea;
    private DotNetObjectReference<ChatInput>? _self;
    private bool _sendFailed;

    [Parameter] public bool IsGenerating { get; set; }

    [Parameter] public bool ShowSearchToggle { get; set; }

    [Parameter] public bool SearchOn { get; set; }

    [Parameter] public EventCallback OnToggleSearch { get; set; }

    [Parameter] public EventCallback<string> OnSend { get; set; }

    [Parameter] public EventCallback OnStop { get; set; }

    [Inject] private IJSRuntime JS { get; set; } = default!;

    [Inject] private ILogger<ChatInput> Logger { get; set; } = default!;

    /// <summary>Called by chat.js when Enter is pressed, and by the Send button.</summary>
    [JSInvokable]
    public async Task SubmitAsync()
    {
        // While a reply is running, leave the typed text where it is.
        if (IsGenerating)
        {
            return;
        }

        var text = await JS.InvokeAsync<string>("rookie.takeInput", _textarea);
        if (!string.IsNullOrWhiteSpace(text))
        {
            _sendFailed = false;
            try
            {
                await OnSend.InvokeAsync(text);
            }
            catch (SessionStoreException ex)
            {
                Logger.LogWarning(ex, "A message could not be saved");
                _sendFailed = true;
                await JS.InvokeVoidAsync("rookie.restoreInput", _textarea, text);
            }

            // A call from JavaScript does not redraw on its own.
            StateHasChanged();
        }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            _self = DotNetObjectReference.Create(this);
            await JS.InvokeVoidAsync("rookie.initInput", _textarea, _self);
        }
    }

    public void Dispose() => _self?.Dispose();
}
