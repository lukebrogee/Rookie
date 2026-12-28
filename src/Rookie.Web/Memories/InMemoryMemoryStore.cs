using System.Collections.Concurrent;

namespace Rookie.Web.Memories;

/// <summary>Keeps memories until Rookie restarts.</summary>
public sealed class InMemoryMemoryStore : IMemoryStore
{
    private readonly ConcurrentDictionary<Guid, Memory> _memories = new();

    public Task<IReadOnlyList<Memory>> ListAsync() =>
        Task.FromResult<IReadOnlyList<Memory>>(_memories.Values.OrderBy(m => m.CreatedAt).ToList());

    public Task SaveAsync(Memory memory)
    {
        _memories[memory.Id] = memory;
        return Task.CompletedTask;
    }

    public Task RemoveAsync(Guid id)
    {
        _memories.TryRemove(id, out _);
        return Task.CompletedTask;
    }
}
