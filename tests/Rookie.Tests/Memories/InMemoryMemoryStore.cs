using System.Collections.Concurrent;

using Rookie.Web.Memories;

namespace Rookie.Tests.Memories;

/// <summary>Stands in for the database, so these tests run without one.</summary>
internal sealed class InMemoryMemoryStore : IMemoryStore
{
    private readonly ConcurrentDictionary<Guid, Memory> _memories = new();
    private bool _enabled = true;

    public bool Unreachable { get; set; }

    public Task<bool> IsEnabledAsync() => Unreachable ? Fail<bool>() : Task.FromResult(_enabled);

    public Task SetEnabledAsync(bool enabled)
    {
        _enabled = enabled;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Memory>> ListAsync() =>
        Unreachable ? Fail<IReadOnlyList<Memory>>() : Task.FromResult<IReadOnlyList<Memory>>(_memories.Values.OrderBy(m => m.CreatedAt).ToList());

    public Task SaveAsync(Memory memory)
    {
        _memories[memory.Id] = memory;
        return Task.CompletedTask;
    }

    private static Task<T> Fail<T>() =>
        Task.FromException<T>(new MemoryStoreException("Could not reach the database.", new TimeoutException()));

    public Task RemoveAsync(Guid id)
    {
        _memories.TryRemove(id, out _);
        return Task.CompletedTask;
    }
}
