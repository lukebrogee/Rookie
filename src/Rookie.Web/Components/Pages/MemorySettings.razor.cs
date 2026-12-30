using Microsoft.AspNetCore.Components;
using Rookie.Web.Memories;

namespace Rookie.Web.Components.Pages;

public partial class MemorySettings : ComponentBase, IDisposable
{
    private IReadOnlyList<Memories.Memory> _memories = [];
    private string _text = "";
    private string _message = "";
    private bool _private;
    private bool _confirmingClear;
    private bool _enabled = true;
    private bool _unreachable;

    [Inject] private MemoryService Memory { get; set; } = default!;

    [Inject] private ILogger<MemorySettings> Logger { get; set; } = default!;

    protected override async Task OnInitializedAsync()
    {
        Memory.Changed += OnChanged;
        await LoadAsync();
    }

    public void Dispose() => Memory.Changed -= OnChanged;

    private void OnChanged() => _ = InvokeAsync(async () =>
    {
        await LoadAsync();
        StateHasChanged();
    });

    private Task LoadAsync() => TryAsync(async () =>
    {
        _enabled = await Memory.IsEnabledAsync();
        _memories = await Memory.ListAsync();
    });

    /// <summary>Shows a note instead of failing when the database cannot be reached.</summary>
    private async Task TryAsync(Func<Task> work)
    {
        try
        {
            await work();
            _unreachable = false;
        }
        catch (MemoryStoreException ex)
        {
            Logger.LogWarning(ex, "Memories could not be read or changed");
            _unreachable = true;
        }
    }

    private Task AddAsync() => TryAsync(async () =>
    {
        if (await Memory.AddAsync(_text, _private))
        {
            _text = "";
            _message = "";
        }
        else
        {
            _message = "Not added. It may be blank, already saved, look like a secret, or the list may be full.";
        }
    });

    private Task SetEnabledAsync(bool enabled) => TryAsync(async () =>
    {
        await Memory.SetEnabledAsync(enabled);
        _enabled = enabled;
    });

    private Task RemoveAsync(Guid id) => TryAsync(() => Memory.RemoveAsync(id));

    // Two clicks, so one slip does not erase everything.
    private async Task ForgetAllAsync()
    {
        if (_confirmingClear)
        {
            await TryAsync(Memory.ClearAsync);
        }

        _confirmingClear = !_confirmingClear;
    }
}
