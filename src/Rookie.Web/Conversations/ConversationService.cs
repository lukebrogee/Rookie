using System.Collections.Concurrent;
using System.Text;
using Rookie.Web.Ollama;
using Rookie.Web.Sessions;

namespace Rookie.Web.Conversations;

/// <summary>
/// Runs what happens after Send. One instance serves the whole app, so a reply keeps
/// generating when the browser switches sessions or refreshes.
/// </summary>
public sealed class ConversationService(
    ISessionStore store,
    IOllamaClient ollama,
    TitleGenerator titles,
    TimeProvider time,
    ILogger<ConversationService> logger)
{
    private const string NewSessionTitle = "New chat";

    /// <summary>Sessions with a reply in progress.</summary>
    private readonly ConcurrentDictionary<Guid, CancellationTokenSource> _active = new();

    /// <summary>Raised with the session id whenever a session changes. May fire on any thread.</summary>
    public event Action<Guid>? Changed;

    public Task<IReadOnlyList<ChatSession>> ListSessionsAsync() => store.ListAsync();

    public Task<ChatSession?> GetSessionAsync(Guid id) => store.GetAsync(id);

    public bool IsGenerating(Guid sessionId) => _active.ContainsKey(sessionId);

    /// <summary>
    /// Adds the message and starts the reply in the background. A null or unknown id starts a new session.
    /// Returns null if the text is blank or the session is already replying.
    /// </summary>
    public async Task<SendResult?> SendAsync(Guid? sessionId, string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var existing = sessionId is { } requested ? await store.GetAsync(requested) : null;
        var id = existing?.Id ?? Guid.NewGuid();

        var cancellation = new CancellationTokenSource();
        if (!_active.TryAdd(id, cancellation))
        {
            cancellation.Dispose();
            return null;
        }

        // Read again now that this call owns the session, so no earlier reply is lost.
        var session = await store.GetAsync(id) ?? new ChatSession(id, NewSessionTitle, time.GetUtcNow());
        var isNew = session.Messages.IsEmpty;

        session = session with
        {
            Messages = session.Messages
                .Add(new ChatMessage(Guid.NewGuid(), ChatRole.User, text.Trim()))
                .Add(new ChatMessage(Guid.NewGuid(), ChatRole.Assistant, "") { Status = MessageStatus.Waiting }),
        };
        await SaveAsync(session);

        var token = cancellation.Token;
        var completion = Task.Run(() => GenerateAsync(session, isNew, token));
        return new SendResult(id, completion);
    }

    public void Stop(Guid sessionId)
    {
        if (_active.TryGetValue(sessionId, out var cancellation))
        {
            try
            {
                cancellation.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // The reply finished at the same moment.
            }
        }
    }

    private async Task GenerateAsync(ChatSession session, bool isNew, CancellationToken cancellationToken)
    {
        var reply = session.Messages[^1];
        var thinking = new StringBuilder();
        var content = new StringBuilder();

        ChatSession WithReply(ChatMessage message) =>
            session with { Messages = session.Messages.SetItem(session.Messages.Count - 1, message) };

        try
        {
            if (isNew)
            {
                var title = await titles.GenerateAsync(session.Messages[0].Content, cancellationToken);
                session = session with { Title = title };
                await SaveAsync(session);
            }

            cancellationToken.ThrowIfCancellationRequested();

            await foreach (var chunk in ollama.StreamChatAsync(History(session), cancellationToken))
            {
                thinking.Append(chunk.Thinking);
                content.Append(chunk.Content);
                reply = reply with
                {
                    Thinking = thinking.ToString(),
                    Content = content.ToString(),
                    Status = MessageStatus.Streaming,
                };
                session = WithReply(reply);
                await SaveAsync(session);
            }

            reply = reply with { Status = MessageStatus.Complete };
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested)
        {
            reply = reply with { Status = MessageStatus.Stopped };
        }
        catch (OllamaException ex)
        {
            logger.LogWarning(ex, "Reply failed");
            reply = reply with { Status = MessageStatus.Failed, Error = ex.Message };
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Reply failed unexpectedly");
            reply = reply with { Status = MessageStatus.Failed, Error = "Something went wrong. Check Rookie's log." };
        }
        finally
        {
            // Release the session before the last notification, so the screen shows it as idle.
            if (_active.TryRemove(session.Id, out var cancellation))
            {
                cancellation.Dispose();
            }

            await SaveAsync(WithReply(reply));
        }
    }

    /// <summary>Everything said so far. Thinking is not sent back, and empty replies are left out.</summary>
    private static List<OllamaMessage> History(ChatSession session) =>
        session.Messages
            .Where(m => m.Content.Length > 0)
            .Select(m => new OllamaMessage(m.Role == ChatRole.User ? "user" : "assistant", m.Content))
            .ToList();

    private async Task SaveAsync(ChatSession session)
    {
        await store.SaveAsync(session);
        Changed?.Invoke(session.Id);
    }
}
