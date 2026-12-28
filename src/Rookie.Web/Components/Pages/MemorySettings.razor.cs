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

    [Inject] private MemoryService Memory { get; set; } = default!;

    protected override async Task OnInitializedAsync()
    {
        Memory.Changed += OnChanged;
        _memories = await Memory.ListAsync();
    }

    public void Dispose() => Memory.Changed -= OnChanged;

    private void OnChanged() => _ = InvokeAsync(async () =>
    {
        _memories = await Memory.ListAsync();
        StateHasChanged();
    });

    private async Task AddAsync()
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
    }

    // Two clicks, so one slip does not erase everything.
    private async Task ForgetAllAsync()
    {
        if (_confirmingClear)
        {
            await Memory.ClearAsync();
        }

        _confirmingClear = !_confirmingClear;
    }
}
