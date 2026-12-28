using System.Net;
using Microsoft.Extensions.Options;
using Rookie.Web.Ollama;

namespace Rookie.Tests.Ollama;

public class OllamaClientTests
{
    private sealed class StubHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public string Request { get; private set; } = "";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status) { Content = new StringContent(body) };
        }
    }

    private static OllamaClient Client(StubHandler handler) => new(
        new HttpClient(handler) { BaseAddress = new Uri("http://ollama.test/") },
        Options.Create(new OllamaOptions { Model = "test-model", ContextSize = 4096 }));

    private static async Task<List<OllamaChunk>> ReadAsync(OllamaClient client)
    {
        var chunks = new List<OllamaChunk>();
        await foreach (var chunk in client.StreamChatAsync([new("user", "Hi")], null, CancellationToken.None))
        {
            chunks.Add(chunk);
        }

        return chunks;
    }

    [Fact]
    public async Task Stream_SplitsThinkingFromContent()
    {
        var handler = new StubHandler(HttpStatusCode.OK, """
            {"message":{"role":"assistant","content":"","thinking":"Hmm"},"done":false}
            {"message":{"role":"assistant","content":"Hi"},"done":false}
            {"message":{"role":"assistant","content":""},"done":true}
            """);

        var chunks = await ReadAsync(Client(handler));

        Assert.Equal([new OllamaChunk("Hmm", ""), new OllamaChunk("", "Hi")], chunks);
        Assert.Contains("\"model\":\"test-model\"", handler.Request);
        Assert.Contains("\"think\":true", handler.Request);
        Assert.Contains("\"num_ctx\":4096", handler.Request);
    }

    [Fact]
    public async Task Complete_TurnsThinkingOff_AndKeepsContextSize()
    {
        var handler = new StubHandler(HttpStatusCode.OK, """{"message":{"content":"Title"},"done":true}""");

        var text = await Client(handler).CompleteAsync([new("user", "Hi")], CancellationToken.None);

        Assert.Equal("Title", text);
        Assert.Contains("\"think\":false", handler.Request);
        Assert.Contains("\"stream\":false", handler.Request);
        Assert.Contains("\"num_ctx\":4096", handler.Request);
    }

    [Fact]
    public async Task Stream_ReadsToolCalls_AndOmitsUnusedFields()
    {
        var handler = new StubHandler(HttpStatusCode.OK, """
            {"message":{"content":"","tool_calls":[{"function":{"name":"web_search","arguments":{"query":"rook"}}}]},"done":false}
            {"message":{"content":""},"done":true}
            """);

        var chunk = Assert.Single(await ReadAsync(Client(handler)));

        var call = Assert.Single(chunk.ToolCalls!);
        Assert.Equal("web_search", call.Function.Name);
        Assert.Equal("rook", call.Function.Arguments.GetProperty("query").GetString());
        Assert.DoesNotContain("tool", handler.Request);
    }

    [Fact]
    public async Task Pull_ReportsProgressUntilSuccess()
    {
        var handler = new StubHandler(HttpStatusCode.OK, """
            {"status":"pulling abc","total":100,"completed":40}
            {"status":"success"}
            """);
        var steps = new List<OllamaPullProgress>();

        await foreach (var step in Client(handler).PullModelAsync("test-model", CancellationToken.None))
        {
            steps.Add(step);
        }

        Assert.Equal([new("pulling abc", 40, 100), new("success")], steps);
        Assert.Contains("\"model\":\"test-model\"", handler.Request);
    }

    [Theory]
    [InlineData("""{"error":"file does not exist"}""", "file does not exist")]
    [InlineData("""{"status":"pulling abc"}""", "before it finished")]
    public async Task Pull_ReportsErrors(string body, string expected)
    {
        var client = Client(new StubHandler(HttpStatusCode.OK, body));

        var error = await Assert.ThrowsAsync<OllamaException>(async () =>
        {
            await foreach (var _ in client.PullModelAsync("test-model", CancellationToken.None))
            {
            }
        });

        Assert.Contains(expected, error.Message);
    }

    [Fact]
    public async Task Complete_WithAFormat_TurnsRandomnessOff()
    {
        var handler = new StubHandler(HttpStatusCode.OK, """{"message":{"content":"{}"},"done":true}""");
        var format = System.Text.Json.JsonSerializer.SerializeToElement(new { type = "object" });

        await Client(handler).CompleteAsync([new("user", "Hi")], CancellationToken.None, format);

        Assert.Contains("\"temperature\":0", handler.Request);
        Assert.Contains("\"format\":{\"type\":\"object\"}", handler.Request);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, """{"error":"model not found"}""", "model not found")]
    [InlineData(HttpStatusCode.OK, """{"error":"out of memory"}""", "out of memory")]
    [InlineData(HttpStatusCode.OK, """{"message":{"content":"Hal"},"done":false}""", "cut off")]
    public async Task Stream_ReportsErrors(HttpStatusCode status, string body, string expected)
    {
        var error = await Assert.ThrowsAsync<OllamaException>(() => ReadAsync(Client(new StubHandler(status, body))));

        Assert.Contains(expected, error.Message);
    }
}
