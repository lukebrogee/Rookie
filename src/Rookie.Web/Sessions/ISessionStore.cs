namespace Rookie.Web.Sessions;

/// <summary>Where chats are kept. A database version would implement this.</summary>
public interface ISessionStore
{
    /// <summary>All sessions, newest first.</summary>
    Task<IReadOnlyList<ChatSession>> ListAsync();

    Task<ChatSession?> GetAsync(Guid id);

    /// <summary>Adds the session, or replaces the one with the same id.</summary>
    Task SaveAsync(ChatSession session);
}
