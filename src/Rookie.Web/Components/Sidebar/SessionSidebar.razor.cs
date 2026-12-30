using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Rookie.Web.Conversations;
using Rookie.Web.Sessions;

namespace Rookie.Web.Components.Sidebar;

public partial class SessionSidebar : ComponentBase, IDisposable
{
    private readonly Dictionary<Guid, string> _dates = [];
    private List<Item> _sessions = [];
    private bool _loadFailed;

    /// <summary>Whether the menu is open. Only matters on phones.</summary>
    [Parameter] public bool Open { get; set; }

    [Parameter] public EventCallback OnClose { get; set; }

    [Inject] private ConversationService Conversations { get; set; } = default!;

    [Inject] private IJSRuntime JS { get; set; } = default!;

    [Inject] private ILogger<SessionSidebar> Logger { get; set; } = default!;

    protected override async Task OnInitializedAsync()
    {
        Conversations.SessionsChanged += OnChanged;
        await LoadAsync();
    }

    public void Dispose() => Conversations.SessionsChanged -= OnChanged;

    private void OnChanged() => _ = InvokeAsync(async () =>
    {
        try
        {
            if (await LoadAsync())
            {
                StateHasChanged();
            }
        }
        catch (JSDisconnectedException)
        {
            // The browser went away while a date was being formatted.
        }
    });

    private async Task<bool> LoadAsync()
    {
        IReadOnlyList<ChatSession> sessions;
        try
        {
            sessions = await Conversations.ListSessionsAsync();
        }
        catch (SessionStoreException ex)
        {
            Logger.LogWarning(ex, "Chats could not be listed");
            _loadFailed = true;
            return true;
        }

        var latest = new List<Item>();
        foreach (var session in sessions)
        {
            // The browser formats the date, because only it knows the user's time zone.
            if (!_dates.TryGetValue(session.Id, out var date))
            {
                date = await JS.InvokeAsync<string>("rookie.shortDate", session.CreatedAt.ToString("O"));
                _dates[session.Id] = date;
            }

            latest.Add(new Item(session.Id, session.Title, date));
        }

        if (latest.SequenceEqual(_sessions) && !_loadFailed)
        {
            return false;
        }

        _loadFailed = false;

        _sessions = latest;
        return true;
    }

    private sealed record Item(Guid Id, string Title, string Date);
}
