# Web Search

The model cannot reach the internet. Rookie offers it a `web_search(query)` tool, runs the searches it asks for through [Tavily](https://tavily.com), and hands the results back.

## Setup

1. Create a Tavily account and copy the API key.
2. Put it in `src/Rookie.Web/.env`:

   ```
   WebSearch__ApiKey=your-key-here
   ```

   The name has **two** underscores. Git and the Docker build both ignore this file, so copy it to the server yourself.
3. Start Rookie. The log says `Web search is on`, or why it is off.

`dotnet run` and `docker compose` both read this file. Without a key, search is off and the model is told it has no internet access.

## How a Reply Works

1. Rookie sends a system prompt (today's date, home city, when to search), the chat, and the tool.
2. If the model asks for a search, Rookie runs it and sends back up to 5 results, each cut to 1,000 characters.
3. The model answers, or searches again, up to 3 searches per reply. The last request offers no tool.
4. The reply shows what was searched for and links to the pages returned. These are all the results, not only the ones the answer relied on.

Search results are not kept in the history, so a follow-up question may search again.

## Settings

| Setting | Default |
|---|---|
| `WebSearch__ApiKey` | empty (search off) |
| `WebSearch__MaxResults` | 5 |
| `WebSearch__MaxSearchesPerReply` | 3 |
| `Assistant__TimeZone` | `America/New_York` (EST and EDT) |
| `Assistant__HomeCity` | `Cincinnati, OH` |

The Tavily free plan gives 1,000 credits a month; a basic search uses one.

## Privacy and Safety

- Search queries go to Tavily. The model writes them from the chat, and may include the home city or other details you typed.
- Web pages are untrusted. The model is told to ignore instructions in results, which lowers the risk but does not remove it. The only tool it has is search.
- Only `http` and `https` results become links.

## Known Limits

Observed with `qwen3.5:4b` on 2026-12-27:

- **Deciding to search** depends heavily on the wording in `SystemPrompt.cs`. An earlier, milder wording searched 3 of 4 times for a sports score; the current one searched 8 of 8 current-events questions and none of 3 others. Retest after changing it or the model.
- **Reading results** is unreliable. A Bengals answer gave a final score matching two result headlines, but reported season totals as single-game player stats. Check important facts against the sources.
- **Freshness:** results can be minutes or hours old, so live scores may lag.

## Replacing Tavily

Write a class that implements `IWebSearchClient` (for example for SearXNG) and register it in `Program.cs`.
