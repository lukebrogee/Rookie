using System.Collections.Concurrent;
using System.Collections.Immutable;

using Rookie.Web.Sessions;

namespace Rookie.Tests.Conversations;

/// <summary>Stands in for the database, so these tests run without one.</summary>
internal sealed class InMemorySessionStore : ISessionStore
{
    private readonly ConcurrentDictionary<Guid, ChatSession> _sessions = new();
    private readonly ConcurrentDictionary<Guid, bool> _archived = new();

    public Task<IReadOnlyList<ChatSession>> ListAsync() =>
        Task.FromResult<IReadOnlyList<ChatSession>>(_sessions.Values
            .Where(s => !_archived.ContainsKey(s.Id))
            .OrderByDescending(s => s.CreatedAt)
            .Select(s => s with { Messages = [] })
            .ToList());

    public Task<ChatSession?> GetAsync(Guid id) => Task.FromResult(_sessions.GetValueOrDefault(id));

    public Task CreateAsync(ChatSession session)
    {
        _sessions[session.Id] = session;
        return Task.CompletedTask;
    }

    public Task RenameAsync(Guid sessionId, string title) => Change(sessionId, s => s with { Title = title });

    public Task SetArchivedAsync(Guid sessionId, bool archived)
    {
        if (archived)
        {
            _archived[sessionId] = true;
        }
        else
        {
            _archived.TryRemove(sessionId, out _);
        }

        return Task.CompletedTask;
    }

    public Task AddMessagesAsync(Guid sessionId, IReadOnlyList<ChatMessage> messages) =>
        Change(sessionId, s => s with { Messages = s.Messages.AddRange(messages) });

    public Task UpdateMessageAsync(Guid sessionId, ChatMessage message) =>
        Change(sessionId, s => s with
        {
            Messages = s.Messages.Select(m => m.Id == message.Id ? message : m).ToImmutableList(),
        });

    private Task Change(Guid sessionId, Func<ChatSession, ChatSession> change)
    {
        if (_sessions.TryGetValue(sessionId, out var session))
        {
            _sessions[sessionId] = change(session);
        }

        return Task.CompletedTask;
    }
}
