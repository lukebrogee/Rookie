using Rookie.Web.Sessions;

namespace Rookie.Tests.Conversations;

/// <summary>An in-memory store that counts writes and can be told to fail.</summary>
internal sealed class FailingSessionStore : ISessionStore
{
    private readonly InMemorySessionStore _inner = new();

    public bool FailNewMessages { get; set; }

    public bool FailUpdates { get; set; }

    public int Updates { get; private set; }

    public Task<IReadOnlyList<ChatSession>> ListAsync() => _inner.ListAsync();

    public Task<ChatSession?> GetAsync(Guid id) => _inner.GetAsync(id);

    public Task CreateAsync(ChatSession session) => FailNewMessages ? Fail() : _inner.CreateAsync(session);

    public Task RenameAsync(Guid sessionId, string title) => _inner.RenameAsync(sessionId, title);

    public Task SetArchivedAsync(Guid sessionId, bool archived) => _inner.SetArchivedAsync(sessionId, archived);

    public Task AddMessagesAsync(Guid sessionId, IReadOnlyList<ChatMessage> messages) =>
        FailNewMessages ? Fail() : _inner.AddMessagesAsync(sessionId, messages);

    public Task UpdateMessageAsync(Guid sessionId, ChatMessage message)
    {
        Updates++;
        return FailUpdates ? Fail() : _inner.UpdateMessageAsync(sessionId, message);
    }

    private static Task Fail() =>
        Task.FromException(new SessionStoreException("Could not reach the database.", new TimeoutException()));
}
