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

    /// <summary>Sessions where the user turned web search off. Search is on for all others.</summary>
    private readonly ConcurrentDictionary<Guid, bool> _searchOff = new();

    /// <summary>Raised with the session id whenever a session changes. May fire on any thread.</summary>
    public event Action<Guid>? Changed;

    public Task<IReadOnlyList<ChatSession>> ListSessionsAsync() => store.ListAsync();

    public Task<ChatSession?> GetSessionAsync(Guid id) => store.GetAsync(id);

    public bool IsGenerating(Guid sessionId) => _active.ContainsKey(sessionId);

    /// <summary>False when no search service is set up.</summary>
    public bool IsSearchAvailable => search.IsConfigured;

    public bool IsSearchOn(Guid sessionId) => !_searchOff.ContainsKey(sessionId);

    public void SetSearchOn(Guid sessionId, bool on)
    {
        if (on)
        {
            _searchOff.TryRemove(sessionId, out _);
        }
        else
        {
            _searchOff[sessionId] = true;
        }

        Changed?.Invoke(sessionId);
    }

    /// <summary>
    /// Adds the message and starts the reply in the background. A null or unknown id starts a new session.
    /// Returns null if the text is blank or the session is already replying.
    /// </summary>
    public async Task<SendResult?> SendAsync(Guid? sessionId, string text, bool searchOn = true)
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
                .Add(new ChatMessage(Guid.NewGuid(), ChatRole.User, text.Trim()) { IsPrivate = !searchOn })
                .Add(new ChatMessage(Guid.NewGuid(), ChatRole.Assistant, "") { Status = MessageStatus.Waiting, IsPrivate = !searchOn }),
        };
        SetSearchOn(id, searchOn);
        await SaveAsync(session);

        var token = cancellation.Token;
        var completion = Task.Run(async () =>
        {
            await GenerateAsync(session, isNew, token);

            // After the reply, with the chat already free for the next message.
            // Only the user's own words are read, so web pages cannot plant memories.
            var (asked, reply) = (session.Messages[^2], session.Messages[^1]);
            await memory.LearnAsync(asked.Content, asked.IsPrivate, reply.Id, CancellationToken.None);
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

        // Keeps the reply being written and shows it on screen.
        async Task UpdateAsync(ChatMessage message)
        {
            reply = message;
            session = session with { Messages = session.Messages.SetItem(session.Messages.Count - 1, reply) };
            await SaveAsync(session);
        }

        try
        {
            if (isNew)
            {
                var title = await titles.GenerateAsync(session.Messages[0].Content, cancellationToken);
                session = session with { Title = title };
                await SaveAsync(session);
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
            // Release the session before the last notification, so the screen shows it as idle.
            if (_active.TryRemove(session.Id, out var cancellation))
            {
                cancellation.Dispose();
            }

            await UpdateAsync(reply with { IsSearching = false });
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
                await memory.RecallAsync(canSearch),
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
                    var (fullNames, lastNames) = await memory.KnownNamesAsync();
                    var safeQuery = NameFilter.Remove(query, [assistant.Value.UserName, .. fullNames], lastNames);
                    if (safeQuery.Length == 0)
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

    private async Task SaveAsync(ChatSession session)
    {
        await store.SaveAsync(session);
        Changed?.Invoke(session.Id);
    }
}
