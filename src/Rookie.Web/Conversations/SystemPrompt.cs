using System.Globalization;

namespace Rookie.Web.Conversations;

/// <summary>The instructions sent ahead of every chat.</summary>
public static class SystemPrompt
{
    public static string Build(
        AssistantOptions options,
        DateTimeOffset now,
        bool canSearch,
        IReadOnlyList<string>? memories = null)
    {
        var zone = TimeZoneInfo.TryFindSystemTimeZoneById(options.TimeZone, out var found) ? found : TimeZoneInfo.Utc;

        // The date but not the time: a prompt that changes every minute makes Ollama reread the whole chat.
        var today = TimeZoneInfo.ConvertTime(now, zone).ToString("dddd, MMMM d, yyyy", CultureInfo.InvariantCulture);

        var prompt = $"You are Rookie, a helpful assistant. Today's date is {today}.";

        if (!string.IsNullOrWhiteSpace(options.HomeCity))
        {
            prompt += $" The user lives in {options.HomeCity}.";
        }

        // The firm wording matters: a small model otherwise says it has no live access instead of searching.
        if (memories is { Count: > 0 })
        {
            prompt += "\nYou remember these facts about the user from earlier chats. Use them when relevant:\n- " +
                string.Join("\n- ", memories) + "\n";

            if (canSearch)
            {
                prompt += "Leave personal details out of web searches unless the question needs them.";
            }
        }

        return prompt + (canSearch
            ? " You can search the web with the web_search tool. For anything that may have changed recently, " +
              "such as news, sports scores, weather, prices or who holds a job, call web_search before answering. " +
              "Never say you lack real-time access and never tell the user to check another site: search instead. " +
              "For everything else, such as math, writing, code or the user telling you about themselves, " +
              "answer directly without searching. " +
              "When you use search results, say so if they do not clearly answer the question or may be out of date."
            : " You cannot access the internet, so say so if asked for current information.");
    }
}
