using System.Net;
using Microsoft.Extensions.Options;
using Rookie.Web.WebSearch;

namespace Rookie.Tests.WebSearch;

public class TavilySearchClientTests
{
    private sealed class StubHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public string Request { get; private set; } = "";

        public string? Authorization { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = await request.Content!.ReadAsStringAsync(cancellationToken);
            Authorization = request.Headers.Authorization?.ToString();
            return new HttpResponseMessage(status) { Content = new StringContent(body) };
        }
    }

    private static TavilySearchClient Client(StubHandler handler) => new(
        new HttpClient(handler) { BaseAddress = new Uri("http://tavily.test/") },
        Options.Create(new WebSearchOptions { ApiKey = "test-key", MaxResults = 4 }));

    [Fact]
    public async Task Search_SendsKeyAndKeepsOnlyWebLinks()
    {
        var handler = new StubHandler(HttpStatusCode.OK, """
            {"results":[
              {"title":"Good","url":"https://example.com/a","content":"text"},
              {"title":"Bad","url":"javascript:alert(1)","content":"text"}]}
            """);

        var results = await Client(handler).SearchAsync("rooks", CancellationToken.None);

        Assert.Equal([new SearchResult("Good", "https://example.com/a", "text")], results);
        Assert.Equal("Bearer test-key", handler.Authorization);
        Assert.Contains("\"max_results\":4", handler.Request);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "rejected the API key")]
    [InlineData(HttpStatusCode.TooManyRequests, "usage limit")]
    [InlineData(HttpStatusCode.InternalServerError, "500")]
    public async Task Search_ReportsErrors(HttpStatusCode status, string expected)
    {
        var client = Client(new StubHandler(status, "{}"));

        var error = await Assert.ThrowsAsync<WebSearchException>(() => client.SearchAsync("rooks", CancellationToken.None));

        Assert.Contains(expected, error.Message);
    }
}
