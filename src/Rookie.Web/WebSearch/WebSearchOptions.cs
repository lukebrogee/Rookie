namespace Rookie.Web.WebSearch;

/// <summary>Settings from the "WebSearch" section. The API key belongs in .env, never in appsettings.json.</summary>
public sealed class WebSearchOptions
{
    public const string SectionName = "WebSearch";

    /// <summary>Tavily API key. Web search is off while this is empty.</summary>
    public string ApiKey { get; set; } = "";

    public string BaseUrl { get; set; } = "https://api.tavily.com";

    public int MaxResults { get; set; } = 5;

    public int MaxSearchesPerReply { get; set; } = 3;
}
