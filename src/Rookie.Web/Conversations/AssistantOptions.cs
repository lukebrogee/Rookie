namespace Rookie.Web.Conversations;

/// <summary>Settings from the "Assistant" section: what Rookie knows about where and when it is.</summary>
public sealed class AssistantOptions
{
    public const string SectionName = "Assistant";

    /// <summary>IANA time zone name, used for "today". America/New_York switches between EST and EDT.</summary>
    public string TimeZone { get; set; } = "America/New_York";

    /// <summary>Used for questions such as the weather. Leave empty to share no location.</summary>
    public string HomeCity { get; set; } = "";

    /// <summary>
    /// The user's full name. The last name is removed from every search query. It is personal, so set it in .env or the OS,
    /// not in appsettings.json.
    /// </summary>
    public string UserName { get; set; } = "";

    /// <summary>Who Rookie is, read from Instructions/rookie.md at startup.</summary>
    public string Instructions { get; set; } = "";
}
