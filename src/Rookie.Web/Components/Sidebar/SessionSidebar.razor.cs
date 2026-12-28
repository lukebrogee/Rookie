using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Rookie.Web.Conversations;

namespace Rookie.Web.Components.Sidebar;

public partial class SessionSidebar : ComponentBase, IDisposable
{
    private readonly Dictionary<Guid, string> _dates = [];
    private List<Item> _sessions = [];

    /// <summary>Whether the menu is open. Only matters on phones.</summary>
    [Parameter] public bool Open { get; set; }

    [Parameter] public EventCallback OnClose { get; set; }

    [Inject] private ConversationService Conversations { get; set; } = default!;

    [Inject] private IJSRuntime JS { get; set; } = default!;

    protected override async Task OnInitializedAsync()
    {
        Conversations.Changed += OnChanged;
        await LoadAsync();
    }

    public void Dispose() => Conversations.Changed -= OnChanged;

    private void OnChanged(Guid sessionId) => _ = InvokeAsync(async () =>
    {
        try
        {
            // Replies change sessions many times a second; only redraw when the list itself changes.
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
        var latest = new List<Item>();
        foreach (var session in await Conversations.ListSessionsAsync())
        {
            // The browser formats the date, because only it knows the user's time zone.
            if (!_dates.TryGetValue(session.Id, out var date))
            {
                date = await JS.InvokeAsync<string>("rookie.shortDate", session.CreatedAt.ToString("O"));
                _dates[session.Id] = date;
            }

            latest.Add(new Item(session.Id, session.Title, date));
        }

        if (latest.SequenceEqual(_sessions))
        {
            return false;
        }

        _sessions = latest;
        return true;
    }

    private sealed record Item(Guid Id, string Title, string Date);
}
