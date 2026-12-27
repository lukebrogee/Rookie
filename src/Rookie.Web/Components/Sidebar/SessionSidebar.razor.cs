using Microsoft.AspNetCore.Components;
using Rookie.Web.Conversations;

namespace Rookie.Web.Components.Sidebar;

public partial class SessionSidebar : ComponentBase, IDisposable
{
    private List<(Guid Id, string Title)> _sessions = [];

    [Inject] private ConversationService Conversations { get; set; } = default!;

    protected override async Task OnInitializedAsync()
    {
        Conversations.Changed += OnChanged;
        await LoadAsync();
    }

    public void Dispose() => Conversations.Changed -= OnChanged;

    private void OnChanged(Guid sessionId) => _ = InvokeAsync(async () =>
    {
        // Replies change sessions many times a second; only redraw when the list itself changes.
        if (await LoadAsync())
        {
            StateHasChanged();
        }
    });

    private async Task<bool> LoadAsync()
    {
        var latest = (await Conversations.ListSessionsAsync()).Select(s => (s.Id, s.Title)).ToList();
        if (latest.SequenceEqual(_sessions))
        {
            return false;
        }

        _sessions = latest;
        return true;
    }
}
