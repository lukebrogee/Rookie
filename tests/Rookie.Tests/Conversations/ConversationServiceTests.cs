using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Rookie.Tests.Memories;
using Rookie.Web.Conversations;
using Rookie.Web.Memories;
using Rookie.Web.Ollama;
using Rookie.Web.Sessions;
using Rookie.Web.WebSearch;

namespace Rookie.Tests.Conversations;

public class ConversationServiceTests
{
    private readonly FakeOllamaClient _ollama = new();
    private readonly FakeWebSearchClient _search = new();
    private readonly FailingSessionStore _store = new();
    private readonly InMemoryMemoryStore _memoryStore = new();
    private readonly MemoryService _memory;
    private readonly ConversationService _service;
    private readonly AssistantOptions _assistant = new();

    public ConversationServiceTests()
    {
        var titles = new TitleGenerator(_ollama, NullLogger<TitleGenerator>.Instance);
        _memory = new MemoryService(
            _memoryStore,
            new MemoryExtractor(_ollama, NullLogger<MemoryExtractor>.Instance),
            TimeProvider.System);
        _service = new ConversationService(
            _store,
            _ollama,
            titles,
            _memory,
            _search,
            Options.Create(_assistant),
            Options.Create(new WebSearchOptions { MaxSearchesPerReply = 2 }),
            TimeProvider.System,
            NullLogger<ConversationService>.Instance);
    }

    private async Task<ChatSession> SendAndWaitAsync(Guid? id, string text, bool searchOn = true)
    {
        var result = await _service.SendAsync(id, text, searchOn);
        Assert.NotNull(result);
        await result.Completion.WaitAsync(TimeSpan.FromSeconds(5));
        return (await _store.GetAsync(result.SessionId))!;
    }

    [Fact]
    public async Task NewChat_RequestsTitleBeforeReply()
    {
        var session = await SendAndWaitAsync(null, "Hi there");

        Assert.Equal(["title", "reply"], _ollama.Calls);
        Assert.Equal("A Short Test Title", session.Title);
        Assert.Equal("Hello", session.Messages[1].Content);
        Assert.Equal(MessageStatus.Complete, session.Messages[1].Status);
        Assert.False(_service.IsGenerating(session.Id));
    }

    [Fact]
    public async Task LaterMessages_SendHistoryWithoutThinkingOrNewTitle()
    {
        _ollama.Reply = _ => FakeOllamaClient.Chunks(new("Pondering", ""), new("", "Answer"));
        var first = await SendAndWaitAsync(null, "One");

        var session = await SendAndWaitAsync(first.Id, "Two");

        Assert.Equal(["title", "reply", "reply"], _ollama.Calls);
        Assert.Equal("Pondering", session.Messages[1].Thinking);
        Assert.Equal(
            [new OllamaMessage("user", "One"), new OllamaMessage("assistant", "Answer"), new OllamaMessage("user", "Two")],
            _ollama.Histories[1].Skip(1));
        Assert.Equal("system", _ollama.Histories[1][0].Role);
    }

    [Fact]
    public async Task TitleFailure_UsesStartOfMessageAndStillReplies()
    {
        _ollama.Title = _ => Task.FromException<string>(new OllamaException("no title"));

        var session = await SendAndWaitAsync(null, "Help me plan a garden");

        Assert.Equal("Help me plan a garden", session.Title);
        Assert.Equal("Hello", session.Messages[1].Content);
    }

    [Fact]
    public async Task Stop_KeepsPartialReply()
    {
        var started = new TaskCompletionSource();
        _ollama.Reply = token => FakeOllamaClient.Endless(started, token);
        var result = (await _service.SendAsync(null, "Go on"))!;
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Null(await _service.SendAsync(result.SessionId, "Too soon"));
        _service.Stop(result.SessionId);
        await result.Completion.WaitAsync(TimeSpan.FromSeconds(5));

        var reply = (await _store.GetAsync(result.SessionId))!.Messages[1];
        Assert.Equal("Partial", reply.Content);
        Assert.Equal(MessageStatus.Stopped, reply.Status);
        Assert.False(_service.IsGenerating(result.SessionId));
    }

    [Fact]
    public async Task Stop_DuringTitle_SendsNoReplyRequest()
    {
        var started = new TaskCompletionSource();
        _ollama.Title = async token =>
        {
            started.SetResult();
            await Task.Delay(Timeout.Infinite, token);
            return "";
        };
        var result = (await _service.SendAsync(null, "Never mind"))!;
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        _service.Stop(result.SessionId);
        await result.Completion.WaitAsync(TimeSpan.FromSeconds(5));

        var session = (await _store.GetAsync(result.SessionId))!;
        Assert.Equal(["title"], _ollama.Calls);
        Assert.Equal("Never mind", session.Title);
        Assert.Equal(MessageStatus.Stopped, session.Messages[1].Status);
    }

    [Fact]
    public async Task OllamaFailure_ShowsErrorAndAllowsRetry()
    {
        _ollama.Reply = _ => throw new OllamaException("Could not reach Ollama.");

        var session = await SendAndWaitAsync(null, "Hello?");

        Assert.Equal(MessageStatus.Failed, session.Messages[1].Status);
        Assert.Equal("Could not reach Ollama.", session.Messages[1].Error);
        Assert.False(_service.IsGenerating(session.Id));
    }

    private static OllamaChunk SearchRequest(string query) =>
        new("", "", [new OllamaToolCall(new OllamaFunctionCall("web_search", JsonSerializer.SerializeToElement(new { query })))]);

    /// <summary>The model asks to search this many times, then answers.</summary>
    private void SearchThenAnswer(int searches)
    {
        _search.IsConfigured = true;
        var round = 0;
        _ollama.Reply = _ => round++ < searches
            ? FakeOllamaClient.Chunks(SearchRequest("Bengals score"))
            : FakeOllamaClient.Chunks(new OllamaChunk("", "They won 24-17."));
    }

    [Fact]
    public async Task ToolCall_SearchesAndGivesResultsBackToModel()
    {
        SearchThenAnswer(1);

        var reply = (await SendAndWaitAsync(null, "Bengals score?")).Messages[1];

        Assert.Equal(["Bengals score"], _search.Queries);
        Assert.Equal("They won 24-17.", reply.Content);
        Assert.Equal(["Bengals score"], reply.Searches);
        Assert.Equal([new SearchSource("Box score", "https://example.com/score")], reply.Sources);
        Assert.False(reply.IsSearching);
        var toolResult = _ollama.Histories[1][^1];
        Assert.Equal("tool", toolResult.Role);
        Assert.Contains("Bengals 24", toolResult.Content);
        Assert.NotNull(_ollama.Histories[1][^2].ToolCalls);
    }

    [Fact]
    public async Task Searching_StopsAtTheLimit()
    {
        SearchThenAnswer(5);

        var reply = (await SendAndWaitAsync(null, "Bengals score?")).Messages[1];

        Assert.Equal(2, _search.Queries.Count);
        Assert.Null(_ollama.Tools[^1]);
        Assert.Equal(MessageStatus.Failed, reply.Status);
    }

    [Fact]
    public async Task SearchFailure_IsShownAndTheModelIsTold()
    {
        SearchThenAnswer(1);
        _search.Results = _ => throw new WebSearchException("Tavily rejected the API key.");

        var reply = (await SendAndWaitAsync(null, "Bengals score?")).Messages[1];

        Assert.Equal("Tavily rejected the API key.", reply.SearchError);
        Assert.Contains("search failed", _ollama.Histories[1][^1].Content);
        Assert.Equal(MessageStatus.Complete, reply.Status);
    }

    [Fact]
    public async Task NoApiKey_OffersNoTool()
    {
        await SendAndWaitAsync(null, "Hi");

        Assert.Null(_ollama.Tools[0]);
        Assert.Contains("cannot access the internet", _ollama.Histories[0][0].Content);
    }

    [Fact]
    public void SystemPrompt_UsesEasternDate()
    {
        // 03:00 UTC on the 28th is still the evening of the 27th in Cincinnati.
        var prompt = SystemPrompt.Build(
            new AssistantOptions { HomeCity = "Cincinnati, OH" },
            new DateTimeOffset(2026, 12, 28, 3, 0, 0, TimeSpan.Zero),
            canSearch: true);

        Assert.Contains("Sunday, December 27, 2026", prompt);
        Assert.Contains("Cincinnati, OH", prompt);
    }

    [Fact]
    public async Task PrivateMessages_AreHiddenWhileTheModelCanSearch()
    {
        _search.IsConfigured = true;
        var first = await SendAndWaitAsync(null, "Public one");
        await SendAndWaitAsync(first.Id, "My password is hunter2", searchOn: false);

        Assert.Null(_ollama.Tools[^1]);
        Assert.False(_service.IsSearchOn(first.Id));
        Assert.Contains(_ollama.Histories[^1], m => m.Content == "Public one");

        var session = await SendAndWaitAsync(first.Id, "Public two");

        Assert.NotNull(_ollama.Tools[^1]);
        Assert.Equal(["Public one", "Hello", "Public two"], _ollama.Histories[^1].Skip(1).Select(m => m.Content));
        Assert.Equal([false, false, true, true, false, false], session.Messages.Select(m => m.IsPrivate));
    }

    [Fact]
    public async Task SearchOff_StillSeesEarlierPrivateMessages()
    {
        _search.IsConfigured = true;
        var first = await SendAndWaitAsync(null, "Secret", searchOn: false);

        await SendAndWaitAsync(first.Id, "What did I say?", searchOn: false);

        Assert.Contains(_ollama.Histories[^1], m => m.Content == "Secret");
    }

    [Fact]
    public void SearchedLinks_RestrictFromTheFirstSearchOn()
    {
        var plain = new ChatMessage(Guid.NewGuid(), ChatRole.Assistant, "a");
        var searched = plain with { Searches = ["q"], Sources = [new SearchSource("S", "https://example.com/s")] };

        var links = SearchedLinks.ForEachMessage([plain, searched, plain]).Select(p => p.AllowedLinks).ToList();

        Assert.Null(links[0]);
        Assert.Equal(["https://example.com/s"], links[1]!);
        Assert.Equal(["https://example.com/s"], links[2]!);
    }

    [Fact]
    public async Task Memories_AreLearnedAndUsedInOtherChats()
    {
        _ollama.Facts = """{"facts":["The user's name is Alex."]}""";
        var first = await SendAndWaitAsync(null, "Hi, my name is Alex.");

        var saved = Assert.Single(await _memory.ListAsync());
        Assert.Equal(first.Messages[1].Id, saved.SourceMessageId);

        await SendAndWaitAsync(null, "What is my name?");

        Assert.Contains("The user's name is Alex.", _ollama.Histories[^1][0].Content);
        Assert.Single(await _memory.ListAsync());
    }

    [Fact]
    public async Task PrivateMemories_AreHiddenWhileTheModelCanSearch()
    {
        _search.IsConfigured = true;
        _ollama.Facts = """{"facts":["Banks at Example Bank."]}""";
        await SendAndWaitAsync(null, "I bank at Example Bank.", searchOn: false);
        _ollama.Facts = """{"facts":[]}""";

        await SendAndWaitAsync(null, "Hello");
        Assert.DoesNotContain("Example Bank", _ollama.Histories[^1][0].Content);
        Assert.DoesNotContain("Example Bank", _ollama.FactPrompts[^1]);

        await SendAndWaitAsync(null, "Hello", searchOn: false);
        Assert.Contains("Example Bank", _ollama.Histories[^1][0].Content);
    }

    [Fact]
    public async Task MemoryOff_LearnsAndRecallsNothing()
    {
        await _memory.AddAsync("Likes chess.", isPrivate: false);
        await _memory.SetEnabledAsync(false);

        await SendAndWaitAsync(null, "Hello");

        Assert.Empty(_ollama.FactPrompts);
        Assert.DoesNotContain("chess", _ollama.Histories[^1][0].Content);
    }

    private void SearchFor(string query)
    {
        _search.IsConfigured = true;
        var round = 0;
        _ollama.Reply = _ => round++ == 0
            ? FakeOllamaClient.Chunks(SearchRequest(query))
            : FakeOllamaClient.Chunks(new OllamaChunk("", "Done."));
    }

    [Fact]
    public async Task ConfiguredName_IsRemovedFromTheQuery()
    {
        _assistant.UserName = "Alex Rivera";
        SearchFor("Rookie app by Alex Rivera");

        var reply = (await SendAndWaitAsync(null, "Hi")).Messages[1];

        Assert.Equal(["Rookie app by Alex"], _search.Queries);
        Assert.Equal(["Rookie app by Alex"], reply.Searches);
    }

    [Fact]
    public async Task NameFromMemory_IsRemovedFromTheQuery()
    {
        await _memory.AddAsync("The user's name is Alex Rivera.", isPrivate: true);
        SearchFor("Alex Rivera chess club");

        await SendAndWaitAsync(null, "Hi");

        Assert.Equal(["Alex chess club"], _search.Queries);
    }

    [Fact]
    public async Task LastNameFromMemory_IsRemovedFromTheQuery()
    {
        await _memory.AddAsync("The user's last name is Rivera.", isPrivate: false);
        SearchFor("Rivera chess club");

        await SendAndWaitAsync(null, "Hi");

        Assert.Equal(["chess club"], _search.Queries);
    }

    [Fact]
    public async Task QueryThatIsOnlyTheLastName_IsNotSent()
    {
        _assistant.UserName = "Alex Rivera";
        SearchFor("Rivera");

        await SendAndWaitAsync(null, "Who am I?");

        Assert.Empty(_search.Queries);
    }

    [Fact]
    public async Task Reply_IsSavedOnce_WhenItEnds()
    {
        _ollama.Reply = _ => FakeOllamaClient.Chunks(new("", "One "), new("", "two "), new("", "three"));

        var session = await SendAndWaitAsync(null, "Count");

        Assert.Equal(1, _store.Updates);
        Assert.Equal("One two three", session.Messages[1].Content);
    }

    [Fact]
    public async Task TokenCounts_GoOnTheReplyOnly_AddedAcrossASearch()
    {
        _search.IsConfigured = true;
        var round = 0;
        _ollama.Reply = _ => round++ == 0
            ? FakeOllamaClient.Chunks(SearchRequest("news"), new OllamaChunk("", "") { Model = "m", InputTokens = 100, OutputTokens = 5 })
            : FakeOllamaClient.Chunks(new("", "Done."), new OllamaChunk("", "") { Model = "m", InputTokens = 300, OutputTokens = 7 });

        var session = await SendAndWaitAsync(null, "Hi");

        var (asked, reply) = (session.Messages[0], session.Messages[1]);
        Assert.Equal((null, null, null), (asked.InputTokens, asked.OutputTokens, asked.Model));
        Assert.Equal((400, 12, "m"), (reply.InputTokens, reply.OutputTokens, reply.Model));
        Assert.True(asked.CreatedAt < reply.CreatedAt);
    }

    [Fact]
    public async Task MessageThatCannotBeSaved_IsNotSent_AndTheChatStaysUsable()
    {
        var first = await SendAndWaitAsync(null, "One");
        _store.FailNewMessages = true;

        await Assert.ThrowsAsync<SessionStoreException>(() => _service.SendAsync(first.Id, "Two"));

        Assert.False(_service.IsGenerating(first.Id));
        _store.FailNewMessages = false;
        Assert.Equal(4, (await SendAndWaitAsync(first.Id, "Two")).Messages.Count);
    }

    [Fact]
    public async Task ReplyThatCannotBeSaved_IsStillShown()
    {
        _store.FailUpdates = true;

        var result = await _service.SendAsync(null, "Hi");
        await result!.Completion.WaitAsync(TimeSpan.FromSeconds(5));
        var session = await _service.GetSessionAsync(result.SessionId);

        Assert.Equal("Hello", session!.Messages[1].Content);
        Assert.True(session.Messages[1].SaveFailed);
    }

    [Fact]
    public async Task StoredChat_KeepsTheSearchChoiceOfItsLastMessage()
    {
        var id = Guid.NewGuid();
        await _store.CreateAsync(new ChatSession(id, "Old", DateTimeOffset.UnixEpoch)
        {
            Messages = [new ChatMessage(Guid.NewGuid(), ChatRole.User, "Secret") { IsPrivate = true }],
        });

        await _service.GetSessionAsync(id);

        Assert.False(_service.IsSearchOn(id));
    }

    [Fact]
    public async Task UnreadableMemories_StillGiveAReply_ButNoSearch()
    {
        _memoryStore.Unreachable = true;
        SearchFor("news");

        var session = await SendAndWaitAsync(null, "Hi");

        Assert.Equal("Done.", session.Messages[1].Content);
        Assert.Empty(_search.Queries);
    }

    [Fact]
    public async Task BlankMessage_CreatesNothing()
    {
        Assert.Null(await _service.SendAsync(null, "   "));
        Assert.Empty(await _store.ListAsync());
    }

    [Theory]
    [InlineData("\"Ubuntu Backup Setup.\"\n", "Ubuntu Backup Setup")]
    [InlineData("**Garden Planning Help**", "Garden Planning Help")]
    [InlineData("", null)]
    [InlineData("Sure! Here is a title you could use for this chat about your backups", null)]
    public void Clean_TidiesOrRejectsTitles(string raw, string? expected) =>
        Assert.Equal(expected, TitleGenerator.Clean(raw));
}
