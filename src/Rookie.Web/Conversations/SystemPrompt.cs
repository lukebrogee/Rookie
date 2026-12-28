using System.Globalization;

namespace Rookie.Web.Conversations;

/// <summary>The instructions sent ahead of every chat.</summary>
public static class SystemPrompt
{
    public static string Build(
        AssistantOptions options,
        DateTimeOffset now,
        bool canSearch,
        IReadOnlyList<string>? memories = null,
        bool searchTurnedOff = false)
    {
        var zone = TimeZoneInfo.TryFindSystemTimeZoneById(options.TimeZone, out var found) ? found : TimeZoneInfo.Utc;

        // When the prompt changes, Ollama rereads the whole chat, so the time moves only every 15 minutes.
        var local = TimeZoneInfo.ConvertTime(now, zone);
        var today = local.ToString("dddd, MMMM d, yyyy", CultureInfo.InvariantCulture);
        var time = local.AddMinutes(-(local.Minute % 15)).ToString("h:mm tt", CultureInfo.InvariantCulture);
        var zoneName = zone.IsDaylightSavingTime(local) ? zone.DaylightName : zone.StandardName;

        var prompt = $"{options.Instructions}\nToday's date is {today}, and the time is about {time} {zoneName}.";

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
            : searchTurnedOff
                ? " Search is off for this message, so you cannot access the internet. " +
                  "If asked for current information, say so and suggest turning search on."
                : " You cannot access the internet, so say so if asked for current information.");
    }
}
