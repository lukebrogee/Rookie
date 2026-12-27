using System.Collections.Concurrent;

namespace Rookie.Web.Sessions;

/// <summary>Keeps chats until Rookie restarts.</summary>
public sealed class InMemorySessionStore : ISessionStore
{
    private readonly ConcurrentDictionary<Guid, ChatSession> _sessions = new();

    public Task<IReadOnlyList<ChatSession>> ListAsync() =>
        Task.FromResult<IReadOnlyList<ChatSession>>(_sessions.Values.OrderByDescending(s => s.CreatedAt).ToList());

    public Task<ChatSession?> GetAsync(Guid id) => Task.FromResult(_sessions.GetValueOrDefault(id));

    public Task SaveAsync(ChatSession session)
    {
        _sessions[session.Id] = session;
        return Task.CompletedTask;
    }
}
