namespace Rookie.Web.Memories;

/// <summary>Where memories are kept. A database version would implement this.</summary>
public interface IMemoryStore
{
    /// <summary>All memories, oldest first.</summary>
    Task<IReadOnlyList<Memory>> ListAsync();

    /// <summary>Adds the memory, or replaces the one with the same id.</summary>
    Task SaveAsync(Memory memory);

    Task RemoveAsync(Guid id);
}
