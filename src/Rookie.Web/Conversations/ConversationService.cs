using System.Collections.Concurrent;
using System.Text;
using Microsoft.Extensions.Options;
using Rookie.Web.Memories;
using Rookie.Web.Ollama;
using Rookie.Web.Sessions;
using Rookie.Web.WebSearch;

namespace Rookie.Web.Conversations;

/// <summary>
/// Runs what happens after Send. One instance serves the whole app, so a reply keeps
/// generating when the browser switches sessions or refreshes.
/// </summary>
public sealed class ConversationService(
    ISessionStore store,
    IOllamaClient ollama,
    TitleGenerator titles,
    MemoryService memory,
    IWebSearchClient search,
    IOptions<AssistantOptions> assistant,
    IOptions<WebSearchOptions> searchOptions,
    TimeProvider time,
    ILogger<ConversationService> logger)
{
    private const string NewSessionTitle = "New chat";

    /// <summary>Sessions with a reply in progress.</summary>
    private readonly ConcurrentDictionary<Guid, CancellationTokenSource> _active = new();

    /// <summary>
    /// Sessions being replied to, newer than what is stored: the reply is written once, when it ends.
    /// A reply that could not be saved stays here, so it is still shown.
    /// </summary>
    private readonly ConcurrentDictionary<Guid, ChatSession> _live = new();

    /// <summary>Whether web search is turned off, for sessions where that is known. Search is on for all others.</summary>
    private readonly ConcurrentDictionary<Guid, bool> _searchOff = new();

    /// <summary>Raised with the session id whenever a session changes. May fire on any thread.</summary>
    public event Action<Guid>? Changed;

    /// <summary>Raised when the list of sessions changes: one is added or gets its title.</summary>
    public event Action? SessionsChanged;

    /// <summary>The sessions without their messages.</summary>
    public Task<IReadOnlyList<ChatSession>> ListSessionsAsync() => store.ListAsync();

    public async Task<ChatSession?> GetSessionAsync(Guid id)
    {
        if (_live.TryGetValue(id, out var live))
        {
            return live;
        }

        var session = await store.GetAsync(id);

        // After a restart, a chat keeps the search choice of its last message.
        if (session is { Messages.IsEmpty: false })
        {
            _searchOff.TryAdd(id, session.Messages[^1].IsPrivate);
        }

        return session;
    }

    public bool IsGenerating(Guid sessionId) => _active.ContainsKey(sessionId);

    /// <summary>False when no search service is set up.</summary>
    public bool IsSearchAvailable => search.IsConfigured;

    public bool IsSearchOn(Guid sessionId) => !(_searchOff.TryGetValue(sessionId, out var off) && off);

    public void SetSearchOn(Guid sessionId, bool on)
    {
        _searchOff[sessionId] = !on;
        Changed?.Invoke(sessionId);
    }

    /// <summary>
    /// Adds the message and starts the reply in the background. A null or unknown id starts a new session.
    /// Returns null if the text is blank or the session is already replying.
    /// Throws <see cref="SessionStoreException"/>, having sent nothing, if the message cannot be saved.
    /// </summary>
    public async Task<SendResult?> SendAsync(Guid? sessionId, string text, bool searchOn = true)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var existing = sessionId is { } requested ? await GetSessionAsync(requested) : null;
        var id = existing?.Id ?? Guid.CreateVersion7();

        var cancellation = new CancellationTokenSource();
        if (!_active.TryAdd(id, cancellation))
        {
            cancellation.Dispose();
            return null;
        }

        ChatSession session;
        bool isNew;
        try
        {
            // Read again now that this call owns the session, so no earlier reply is lost.
            var stored = existing is null ? null : await GetSessionAsync(id);
            var now = time.GetUtcNow();
            session = stored ?? new ChatSession(id, NewSessionTitle, now);
            isNew = session.Messages.IsEmpty;

            ChatMessage[] added =
            [
                new(Guid.CreateVersion7(), ChatRole.User, text.Trim()) { IsPrivate = !searchOn, CreatedAt = now },
                // A moment later, so the reply is always read back after the question.
                new(Guid.CreateVersion7(), ChatRole.Assistant, "")
                {
                    Status = MessageStatus.Waiting,
                    IsPrivate = !searchOn,
                    CreatedAt = now + TimeSpan.FromMicroseconds(1),
                },
            ];
            session = session with { Messages = session.Messages.AddRange(added) };

            if (stored is null)
            {
                await store.CreateAsync(session);
            }
            else
            {
                await store.AddMessagesAsync(id, added);
            }
        }
        catch
        {
            _active.TryRemove(id, out _);
            cancellation.Dispose();
            throw;
        }

        _live[id] = session;
        SetSearchOn(id, searchOn);
        SessionsChanged?.Invoke();

        var token = cancellation.Token;
        var completion = Task.Run(async () =>
        {
            await GenerateAsync(session, isNew, token);

            // After the reply, with the chat already free for the next message.
            // Only the user's own words are read, so web pages cannot plant memories.
            var (asked, reply) = (session.Messages[^2], session.Messages[^1]);
            try
            {
                await memory.LearnAsync(asked.Content, asked.IsPrivate, reply.Id, CancellationToken.None);
            }
            catch (MemoryStoreException ex)
            {
                logger.LogWarning(ex, "Memories could not be saved");
            }
        });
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

        // Keeps the reply being written and shows it on screen. It is saved once, when it ends.
        Task UpdateAsync(ChatMessage message)
        {
            reply = message;
            session = session with { Messages = session.Messages.SetItem(session.Messages.Count - 1, reply) };
            Show(session);
            return Task.CompletedTask;
        }

        try
        {
            if (isNew)
            {
                var title = await titles.GenerateAsync(session.Messages[0].Content, cancellationToken);
                session = session with { Title = title };
                Show(session);
                await RenameAsync(session.Id, title);
            }

            cancellationToken.ThrowIfCancellationRequested();

            await ReplyAsync(session, () => reply, UpdateAsync, cancellationToken);

            reply = reply.Content.Length == 0 && reply.Searches.Count > 0
                ? reply with { Status = MessageStatus.Failed, Error = "The model searched but gave no answer. Try asking again." }
                : reply with { Status = MessageStatus.Complete };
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
            await UpdateAsync(reply with { IsSearching = false });

            // Saved before the session is released, so the next message reads it.
            try
            {
                await store.UpdateMessageAsync(session.Id, reply);
                _live.TryRemove(session.Id, out _);
            }
            catch (SessionStoreException ex)
            {
                logger.LogError(ex, "A finished reply could not be saved");
                await UpdateAsync(reply with { SaveFailed = true });
            }

            // Release the session before the last notification, so the screen shows it as idle.
            if (_active.TryRemove(session.Id, out var cancellation))
            {
                cancellation.Dispose();
            }

            Changed?.Invoke(session.Id);
        }
    }

    private async Task RenameAsync(Guid sessionId, string title)
    {
        try
        {
            await store.RenameAsync(sessionId, title);
            SessionsChanged?.Invoke();
        }
        catch (SessionStoreException ex)
        {
            // The reply matters more than the title.
            logger.LogWarning(ex, "A title could not be saved");
        }
    }

    /// <summary>
    /// Streams the model's answer. When it asks for a search, runs it, hands back the results
    /// and asks the model again.
    /// </summary>
    private async Task ReplyAsync(
        ChatSession session,
        Func<ChatMessage> reply,
        Func<ChatMessage, Task> updateAsync,
        CancellationToken cancellationToken)
    {
        // A private message is one sent with search off.
        var canSearch = search.IsConfigured && !reply().IsPrivate;
        var maxSearches = searchOptions.Value.MaxSearchesPerReply;
        var messages = new List<OllamaMessage>
        {
            new("system", SystemPrompt.Build(
                assistant.Value,
                time.GetUtcNow(),
                canSearch,
                await RecallAsync(canSearch),
                searchTurnedOff: search.IsConfigured && reply().IsPrivate)),
        };
        messages.AddRange(History(session, canSearch));

        var thinking = new StringBuilder();
        var content = new StringBuilder();
        var searches = 0;

        // One round per search, plus one for the answer.
        for (var round = 0; round <= maxSearches; round++)
        {
            IReadOnlyList<OllamaTool>? tools = canSearch && searches < maxSearches ? [WebSearchTool.Definition] : null;
            var roundThinking = new StringBuilder();
            var roundContent = new StringBuilder();
            var calls = new List<OllamaToolCall>();

            await foreach (var chunk in ollama.StreamChatAsync(messages.ToList(), tools, cancellationToken))
            {
                calls.AddRange(chunk.ToolCalls ?? []);

                // A reply that searches is several answers from the model, so their counts are added up.
                if (chunk.Model is not null || chunk.InputTokens is not null || chunk.OutputTokens is not null)
                {
                    await updateAsync(reply() with
                    {
                        Model = chunk.Model ?? reply().Model,
                        InputTokens = Add(reply().InputTokens, chunk.InputTokens),
                        OutputTokens = Add(reply().OutputTokens, chunk.OutputTokens),
                    });
                }

                if (chunk.Thinking.Length == 0 && chunk.Content.Length == 0)
                {
                    continue;
                }

                // Keep what was written before a search apart from what comes after it.
                if (roundThinking.Length == 0 && chunk.Thinking.Length > 0 && thinking.Length > 0)
                {
                    thinking.Append("\n\n");
                }

                if (roundContent.Length == 0 && chunk.Content.Length > 0 && content.Length > 0)
                {
                    content.Append("\n\n");
                }

                roundThinking.Append(chunk.Thinking);
                roundContent.Append(chunk.Content);
                thinking.Append(chunk.Thinking);
                content.Append(chunk.Content);

                await updateAsync(reply() with
                {
                    Thinking = thinking.ToString(),
                    Content = content.ToString(),
                    Status = MessageStatus.Streaming,
                });
            }

            if (calls.Count == 0 || !canSearch)
            {
                return;
            }

            messages.Add(new OllamaMessage("assistant", roundContent.ToString())
            {
                Thinking = roundThinking.Length > 0 ? roundThinking.ToString() : null,
                ToolCalls = calls,
            });

            foreach (var call in calls)
            {
                string result;
                var query = WebSearchTool.ReadQuery(call);

                if (call.Function.Name != WebSearchTool.Name || query is null)
                {
                    result = "Unknown tool or missing query.";
                }
                else if (searches >= maxSearches)
                {
                    result = "Search limit reached. Answer with what you have.";
                }
                else
                {
                    // The last name never leaves the server, whatever the model wrote.
                    var safeQuery = await RemoveNamesAsync(query);
                    if (safeQuery is null)
                    {
                        result = "Not searched: searching is unavailable right now. Do not guess current facts.";
                    }
                    else if (safeQuery.Length == 0)
                    {
                        result = "Not searched: the query was only the user's last name, which is never searched.";
                    }
                    else
                    {
                        searches++;
                        result = await SearchAsync(safeQuery, reply, updateAsync, cancellationToken);
                    }
                }

                messages.Add(new OllamaMessage("tool", result) { ToolName = call.Function.Name });
            }
        }
    }

    /// <summary>The facts for the model. A reply goes ahead without them if they cannot be read.</summary>
    private async Task<IReadOnlyList<string>> RecallAsync(bool canSearch)
    {
        try
        {
            return await memory.RecallAsync(canSearch);
        }
        catch (MemoryStoreException ex)
        {
            logger.LogWarning(ex, "Memories could not be read");
            return [];
        }
    }

    /// <summary>Null if the saved names cannot be read, because the query might then hold one.</summary>
    private async Task<string?> RemoveNamesAsync(string query)
    {
        try
        {
            var (fullNames, lastNames) = await memory.KnownNamesAsync();
            return NameFilter.Remove(query, [assistant.Value.UserName, .. fullNames], lastNames);
        }
        catch (MemoryStoreException ex)
        {
            logger.LogWarning(ex, "Not searched: saved names could not be read");
            return null;
        }
    }

    /// <summary>Null stays null until Ollama has reported a count.</summary>
    private static int? Add(int? total, int? count) => count is null ? total : (total ?? 0) + count;

    /// <summary>Runs one search and records it on the reply. Returns the text to give the model.</summary>
    private async Task<string> SearchAsync(
        string query,
        Func<ChatMessage> reply,
        Func<ChatMessage, Task> updateAsync,
        CancellationToken cancellationToken)
    {
        await updateAsync(reply() with
        {
            Searches = reply().Searches.Add(query),
            IsSearching = true,
            Status = MessageStatus.Streaming,
        });

        try
        {
            var results = await search.SearchAsync(query, cancellationToken);
            var sources = reply().Sources;
            foreach (var found in results)
            {
                if (!sources.Any(s => s.Url == found.Url))
                {
                    sources = sources.Add(new SearchSource(found.Title, found.Url));
                }
            }

            await updateAsync(reply() with { Sources = sources, IsSearching = false });
            return WebSearchTool.FormatResults(results);
        }
        catch (WebSearchException ex)
        {
            logger.LogWarning(ex, "Web search failed");
            await updateAsync(reply() with { SearchError = ex.Message, IsSearching = false });
            return $"The search failed: {ex.Message} Tell the user you could not check, and do not guess current facts.";
        }
    }

    /// <summary>
    /// Everything said so far. Thinking and search results are not sent back, and empty replies are left out.
    /// While the model can search, private messages are left out so they cannot end up in a query.
    /// </summary>
    private static IEnumerable<OllamaMessage> History(ChatSession session, bool canSearch) =>
        session.Messages
            .Where(m => m.Content.Length > 0 && !(canSearch && m.IsPrivate))
            .Select(m => new OllamaMessage(m.Role == ChatRole.User ? "user" : "assistant", m.Content));

    private void Show(ChatSession session)
    {
        _live[session.Id] = session;
        Changed?.Invoke(session.Id);
    }
}
