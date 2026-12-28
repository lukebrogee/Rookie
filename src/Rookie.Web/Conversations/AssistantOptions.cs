namespace Rookie.Web.Conversations;

/// <summary>Settings from the "Assistant" section: what Rookie knows about where and when it is.</summary>
public sealed class AssistantOptions
{
    public const string SectionName = "Assistant";

    /// <summary>IANA time zone name, used for "today". America/New_York switches between EST and EDT.</summary>
    public string TimeZone { get; set; } = "America/New_York";

    /// <summary>Used for questions such as the weather. Leave empty to share no location.</summary>
    public string HomeCity { get; set; } = "";
}
