using Microsoft.AspNetCore.Components;
using Rookie.Web.Conversations;
using Rookie.Web.Sessions;

namespace Rookie.Web.Components.Pages;

public partial class ChatPage : ComponentBase, IDisposable
{
    /// <summary>Least time between redraws while a reply streams in.</summary>
    private static readonly TimeSpan RedrawInterval = TimeSpan.FromMilliseconds(60);

    private ChatSession? _session;
    private bool _isGenerating;
    private int _redrawPending;
    private bool _disposed;

    [Parameter] public Guid? Id { get; set; }

    [Inject] private ConversationService Conversations { get; set; } = default!;

    [Inject] private NavigationManager Navigation { get; set; } = default!;

    protected override void OnInitialized() => Conversations.Changed += OnChanged;

    protected override async Task OnParametersSetAsync()
    {
        await LoadAsync();

        // The link points at a chat that no longer exists, for example after a restart.
        if (Id is not null && _session is null)
        {
            Navigation.NavigateTo("", replace: true);
        }
    }

    public void Dispose()
    {
        _disposed = true;
        Conversations.Changed -= OnChanged;
    }

    private async Task SendAsync(string text)
    {
        var result = await Conversations.SendAsync(Id, text);
        if (result is null)
        {
            return;
        }

        if (result.SessionId != Id)
        {
            Navigation.NavigateTo($"chat/{result.SessionId}");
        }
        else
        {
            await LoadAsync();
        }
    }

    private void Stop()
    {
        if (Id is { } id)
        {
            Conversations.Stop(id);
        }
    }

    private async Task LoadAsync()
    {
        var id = Id;
        var session = id is { } value ? await Conversations.GetSessionAsync(value) : null;

        // Ignore the answer if another chat was opened while this one loaded.
        if (id == Id)
        {
            _session = session;
            _isGenerating = id is { } current && Conversations.IsGenerating(current);
        }
    }

    private void OnChanged(Guid sessionId)
    {
        // Many changes arrive per second; fold those close together into one redraw.
        if (sessionId == Id && Interlocked.Exchange(ref _redrawPending, 1) == 0)
        {
            _ = RedrawSoonAsync();
        }
    }

    private async Task RedrawSoonAsync()
    {
        await Task.Delay(RedrawInterval);
        Interlocked.Exchange(ref _redrawPending, 0);

        if (!_disposed)
        {
            await InvokeAsync(async () =>
            {
                await LoadAsync();
                StateHasChanged();
            });
        }
    }
}
