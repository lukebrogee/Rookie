namespace Rookie.Web.WebSearch;

/// <summary>A search service. A SearXNG version would implement this.</summary>
public interface IWebSearchClient
{
    /// <summary>False when no API key is set; the model is then not offered the tool.</summary>
    bool IsConfigured { get; }

    Task<IReadOnlyList<SearchResult>> SearchAsync(string query, CancellationToken cancellationToken);
}
