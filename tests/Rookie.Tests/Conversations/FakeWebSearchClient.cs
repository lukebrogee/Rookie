using Rookie.Web.WebSearch;

namespace Rookie.Tests.Conversations;

internal sealed class FakeWebSearchClient : IWebSearchClient
{
    public bool IsConfigured { get; set; }

    public List<string> Queries { get; } = [];

    public Func<string, IReadOnlyList<SearchResult>> Results { get; set; } =
        _ => [new SearchResult("Box score", "https://example.com/score", "Bengals 24, Ravens 17")];

    public Task<IReadOnlyList<SearchResult>> SearchAsync(string query, CancellationToken cancellationToken)
    {
        Queries.Add(query);
        return Task.FromResult(Results(query));
    }
}
