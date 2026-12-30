namespace Rookie.Web.Memories;

/// <summary>Where memories and the memory switch are kept.</summary>
/// <remarks>Each method throws <see cref="MemoryStoreException"/> when they cannot be reached.</remarks>
public interface IMemoryStore
{
    /// <summary>All memories, oldest first.</summary>
    Task<IReadOnlyList<Memory>> ListAsync();

    /// <summary>Adds the memory, or replaces the one with the same id.</summary>
    Task SaveAsync(Memory memory);

    Task RemoveAsync(Guid id);

    /// <summary>Whether memory is in use. It is until turned off.</summary>
    Task<bool> IsEnabledAsync();

    Task SetEnabledAsync(bool enabled);
}
