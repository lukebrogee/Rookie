using Microsoft.Extensions.Logging.Abstractions;
using Rookie.Web.Conversations;
using Rookie.Web.Ollama;
using Rookie.Web.Sessions;

namespace Rookie.Tests.Conversations;

public class ConversationServiceTests
{
    private readonly FakeOllamaClient _ollama = new();
    private readonly InMemorySessionStore _store = new();
    private readonly ConversationService _service;

    public ConversationServiceTests()
    {
        var titles = new TitleGenerator(_ollama, NullLogger<TitleGenerator>.Instance);
        _service = new ConversationService(_store, _ollama, titles, TimeProvider.System, NullLogger<ConversationService>.Instance);
    }

    private async Task<ChatSession> SendAndWaitAsync(Guid? id, string text)
    {
        var result = await _service.SendAsync(id, text);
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
            _ollama.Histories[1]);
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
