using Microsoft.AspNetCore.Components;
using Rookie.Web.Conversations;
using Rookie.Web.Memories;
using Rookie.Web.Sessions;

namespace Rookie.Web.Components.Pages;

public partial class ChatPage : ComponentBase, IDisposable
{
    /// <summary>Least time between redraws while a reply streams in.</summary>
    private static readonly TimeSpan RedrawInterval = TimeSpan.FromMilliseconds(60);

    private ChatSession? _session;
    private IReadOnlyList<Memory> _memories = [];
    private bool _isGenerating;
    private int _redrawPending;
    private bool _disposed;
    private bool _newChatSearchOn = true;
    private bool _loadFailed;

    [Parameter] public Guid? Id { get; set; }

    [Inject] private ConversationService Conversations { get; set; } = default!;

    [Inject] private NavigationManager Navigation { get; set; } = default!;

    // Read from the service each time, so another tab's choice is never overridden by a stale copy.
    private bool SearchOn => Id is { } id ? Conversations.IsSearchOn(id) : _newChatSearchOn;

    [Inject] private MemoryService Memory { get; set; } = default!;

    [Inject] private ILogger<ChatPage> Logger { get; set; } = default!;

    protected override void OnInitialized()
    {
        Conversations.Changed += OnChanged;
        Memory.Changed += OnMemoryChanged;
    }

    protected override async Task OnParametersSetAsync()
    {
        // The next new chat starts with search on again.
        if (Id is not null)
        {
            _newChatSearchOn = true;
        }

        await LoadMemoriesAsync();
        await LoadAsync();

        // The link points at a chat that no longer exists, for example after a restart.
        if (Id is not null && _session is null && !_loadFailed)
        {
            Navigation.NavigateTo("", replace: true);
        }
    }

    public void Dispose()
    {
        _disposed = true;
        Conversations.Changed -= OnChanged;
        Memory.Changed -= OnMemoryChanged;
    }

    private async Task SendAsync(string text)
    {
        var result = await Conversations.SendAsync(Id, text, SearchOn);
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

    private void ToggleSearch()
    {
        if (Id is { } id)
        {
            Conversations.SetSearchOn(id, !SearchOn);
        }
        else
        {
            _newChatSearchOn = !_newChatSearchOn;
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
        ChatSession? session = null;
        var failed = false;
        try
        {
            session = id is { } value ? await Conversations.GetSessionAsync(value) : null;
        }
        catch (SessionStoreException ex)
        {
            Logger.LogWarning(ex, "A chat could not be loaded");
            failed = true;
        }

        // Ignore the answer if another chat was opened while this one loaded.
        if (id == Id)
        {
            _session = session;
            _loadFailed = failed;
            _isGenerating = id is { } current && Conversations.IsGenerating(current);
        }
    }

    private async Task LoadMemoriesAsync()
    {
        try
        {
            _memories = await Memory.ListAsync();
        }
        catch (MemoryStoreException ex)
        {
            // Only the "Memory saved" notes depend on this.
            Logger.LogWarning(ex, "Memories could not be read");
        }
    }

    private void OnMemoryChanged() => _ = InvokeAsync(async () =>
    {
        await LoadMemoriesAsync();
        StateHasChanged();
    });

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
