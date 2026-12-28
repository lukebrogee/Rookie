# Web Search

The model cannot reach the internet. Rookie offers it a `web_search(query)` tool, runs the searches it asks for through [Tavily](https://tavily.com), and hands the results back.

## Setup

1. Create a Tavily account and copy the API key.
2. Put it in `src/Rookie.Web/.env`:

   ```
   WebSearch__ApiKey=your-key-here
   ```

   The name has **two** underscores. Git and the Docker build both ignore this file. It is for the laptop; on the server use an OS variable ([security.md](security.md)).
3. Start Rookie. The log says `Web search is on`, or why it is off.

`dotnet run` reads this file. Docker Compose does not unless you add `--env-file src/Rookie.Web/.env`. Without a key, search is off and the model is told it has no internet access.

## Turning Search Off

The button in the input bar is on by default and remembered per chat. Messages sent with it off, and their replies, are left out of every request that can search. With it off, the model sees the whole chat.

## How a Reply Works

1. Rookie sends a system prompt (the date, the time to the last quarter hour, time zone, home city, when to search), the chat, and the tool.
2. If the model asks for a search, Rookie runs it and sends back up to 5 results, each cut to 1,000 characters.
3. The model answers, or searches again, up to 3 searches per reply. The last request offers no tool.
4. The reply shows what was searched for and links to the pages returned (see [security.md](security.md) for the link rule). These are all the results, not only the ones the answer relied on.

Search results are not kept in the history, so a follow-up question may search again.

## Settings

| Setting | Default |
|---|---|
| `WebSearch__ApiKey` | empty (search off) |
| `WebSearch__MaxResults` | 5 |
| `WebSearch__MaxSearchesPerReply` | 3 |
| `Assistant__TimeZone` | `America/New_York` (EST and EDT) |
| `Assistant__HomeCity` | `Cincinnati, OH` |
| `Assistant__UserName` | empty; set it in `.env` or the OS |

`WebSearch/NameFilter.cs` removes your last name from every query, and your first and last name written as one, as in an email address. Your first name stays. The last name is the last word of the full name, so a search about anyone else with that last name loses the word too.

The Tavily free plan gives 1,000 credits a month; a basic search uses one.

## Privacy and Safety

- Search queries go to Tavily. The model writes them from the chat, and may include the home city or other details you typed.
- Web pages are untrusted. The model is told to ignore instructions in results, which lowers the risk but does not remove it. The only tool it has is search.
- Only `http` and `https` results become links.

## Known Limits

Observed with `qwen3.5:4b` on 2026-12-27:

- **Deciding to search** depends heavily on the wording in `SystemPrompt.cs`. An earlier, milder wording searched 3 of 4 times for a sports score; the current one searched 8 of 8 current-events questions and none of 3 others. Retest after changing it or the model.
- **Reading results** is unreliable. A Bengals answer gave a final score matching two result headlines, but reported season totals as single-game player stats. Check important facts against the sources.
- **Personal statements:** the model sometimes searches after an introduction. The name filter keeps your last name out of that query; turn search off for other things that must not reach Tavily.
- **Freshness:** results can be minutes or hours old, so live scores may lag.
- **The time may be wrong:** Rookie is given the time rounded down to the quarter hour, so it can be up to 14 minutes behind. It also comes from the server's clock. To be revisited ([TODO.md](../TODO.md)).

## Replacing Tavily

Write a class that implements `IWebSearchClient` (for example for SearXNG) and register it in `Program.cs`.
