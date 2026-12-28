using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace Rookie.Web.WebSearch;

/// <summary>Calls Tavily's POST /search.</summary>
public sealed class TavilySearchClient(HttpClient http, IOptions<WebSearchOptions> options) : IWebSearchClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly WebSearchOptions _options = options.Value;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_options.ApiKey);

    public async Task<IReadOnlyList<SearchResult>> SearchAsync(string query, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "search")
        {
            // "max_results" is Tavily's name for the field.
            Content = JsonContent.Create(new Dictionary<string, object>
            {
                ["query"] = query,
                ["max_results"] = _options.MaxResults,
            }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey.Trim());

        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                throw new WebSearchException(response.StatusCode switch
                {
                    HttpStatusCode.Unauthorized => "Tavily rejected the API key.",
                    HttpStatusCode.TooManyRequests or (HttpStatusCode)432 or (HttpStatusCode)433
                        => "The Tavily usage limit has been reached.",
                    _ => $"Tavily returned an error ({(int)response.StatusCode}).",
                });
            }

            var body = await response.Content.ReadFromJsonAsync<Response>(Json, cancellationToken);
            return (body?.Results ?? [])
                .Where(r => IsWebLink(r.Url))
                .Select(r => new SearchResult(r.Title ?? r.Url!, r.Url!, r.Content ?? ""))
                .ToList();
        }
        catch (HttpRequestException ex)
        {
            throw new WebSearchException("Could not reach Tavily. Is the server online?", ex);
        }
        catch (JsonException ex)
        {
            throw new WebSearchException("Tavily sent a response Rookie could not read.", ex);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new WebSearchException("The search took too long.", ex);
        }
    }

    /// <summary>These addresses become links on the page, so only web addresses are accepted.</summary>
    private static bool IsWebLink(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    private sealed record Response(List<Result>? Results);

    private sealed record Result(string? Title, string? Url, string? Content);
}
