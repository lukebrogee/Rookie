namespace Rookie.Web.Sessions;

/// <summary>Where chats are kept.</summary>
/// <remarks>Each method throws <see cref="SessionStoreException"/> when the chats cannot be reached.</remarks>
public interface ISessionStore
{
    /// <summary>Sessions that are not archived, newest first, without their messages.</summary>
    Task<IReadOnlyList<ChatSession>> ListAsync();

    /// <summary>One session with its messages in order.</summary>
    Task<ChatSession?> GetAsync(Guid id);

    /// <summary>Adds a new session and the messages it already has.</summary>
    Task CreateAsync(ChatSession session);

    Task RenameAsync(Guid sessionId, string title);

    /// <summary>Hides the session from the list, or brings it back.</summary>
    Task SetArchivedAsync(Guid sessionId, bool archived);

    Task AddMessagesAsync(Guid sessionId, IReadOnlyList<ChatMessage> messages);

    /// <summary>Replaces the message with the same id.</summary>
    Task UpdateMessageAsync(Guid sessionId, ChatMessage message);
}
