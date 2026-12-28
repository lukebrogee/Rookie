# Rookie Architecture

Rookie is one ASP.NET Core app (Blazor, Interactive Server) with one test project. The browser shows the page, but all C# runs on the server. The two stay connected over SignalR.

```
Browser ──SignalR──> Components ──> Conversations ──> Sessions  (memory)
                                          │
                                          └─────────> Ollama ──HTTP──> model
                     Components ──> Formatting  (Markdown to HTML)
                     Conversations ──> WebSearch ──HTTPS──> Tavily
```

Calls go one way. `Sessions` and `Ollama` know nothing about the screen, and components never call them directly.

## Folders

All paths are under `src/Rookie.Web/`.

### `Components/`: what you see

| File | Job |
|---|---|
| `App.razor`, `Routes.razor` | The HTML page and URL routing |
| `Layout/MainLayout` | Sidebar on the left, page on the right |
| `Layout/ThemeToggle` | Light and dark button |
| `Layout/ReconnectModal` | Shown when the browser loses the server (from the .NET template) |
| `Pages/ChatPage` | Both `/` (new chat) and `/chat/{id}`. Loads the session, sends, stops, redraws |
| `Pages/Error`, `Pages/NotFound` | Template error pages |
| `Layout/Logo` | The logo, following the theme |
| `Sidebar/SessionSidebar` | "New chat" and the session list |
| `ChatWindow/MessageList` | The scrolling conversation, or the greeting |
| `ChatWindow/MessageBubble` | One message: text, thinking, loading, error |
| `ChatWindow/ThinkingSection` | Collapsible reasoning |
| `ChatWindow/PrivateMark` | Lock on messages sent with search off |
| `Pages/Settings` | Model update |
| `ChatWindow/SourceList` | Search queries and source links |
| `ChatWindow/LoadingIndicator` | Animated dots |
| `ChatWindow/ChatInput` | Text box with Send and Stop |

A component's markup is in `.razor`, its C# in `.razor.cs` and its styles in `.razor.css`. Very small ones keep their C# in the `.razor` file.

### `Conversations/`: what happens on Send

| File | Job |
|---|---|
| `ConversationService` | Runs the send flow, Stop and errors. The only thing that changes sessions |
| `TitleGenerator` | Asks the model for a title, with a fallback |
| `SearchedLinks` | Which links each reply may offer |
| `SystemPrompt` | `Instructions/rookie.md` (who Rookie is), then date, time and time zone, home city, memories and when to search |
| `WebSearchTool` | The tool definition and how results are worded |
| `AssistantOptions` | Time zone and home city |
| `SendResult` | The session id, and a task that ends when the reply does |

### `Sessions/`: where chats are kept

| File | Job |
|---|---|
| `ChatSession`, `ChatMessage` | The data. Both are immutable records |
| `SearchSource` | A page a search returned |
| `ChatRole`, `MessageStatus` | Who spoke, and where a reply is up to |
| `ISessionStore` | What any store must do: list, get, save |
| `InMemorySessionStore` | The current store |

### `Ollama/`: talking to the model

| File | Job |
|---|---|
| `IOllamaClient` | Stream a reply, or get a short answer at once |
| `OllamaClient` | `POST /api/chat`, reading one JSON line at a time |
| `OllamaContracts` | Request and response shapes |
| `OllamaOptions` | Settings |
| `OllamaException` | Errors, worded so they can be shown in the chat |

### `Memories/`: what is remembered across chats

| File | Job |
|---|---|
| `MemoryService` | Saves, recalls and forgets facts |
| `MemoryExtractor` | Asks the model for facts in a message |
| `IMemoryStore`, `InMemoryMemoryStore` | Where facts are kept |
| `Memory` | One fact |

The screens are `Pages/MemorySettings` and the note in `MessageBubble`. See [memory.md](memory.md).

### `ModelUpdates/`

| File | Job |
|---|---|
| `ModelUpdateService` | Downloads the configured model and tracks progress |

### `WebSearch/`: searching the web

| File | Job |
|---|---|
| `IWebSearchClient` | What a search service must do |
| `TavilySearchClient` | `POST /search` to Tavily |
| `WebSearchOptions`, `SearchResult`, `WebSearchException` | Settings, data and errors |

See [web-search.md](web-search.md).

### Other

| File | Job |
|---|---|
| `Formatting/MarkdownRenderer` | Markdown to safe HTML |
| `wwwroot/chat.js` | Enter key, box resizing, scrolling, theme, date format |
| `wwwroot/app.css` | Fonts and colors for both themes ([branding.md](branding.md)) |
| `wwwroot/logo/` | Logo, app icon and favicon files |
| `wwwroot/fonts/` | Poppins and Inter, with their licenses |
| `Configuration/DotEnvFile` | Reads secrets from `.env` |
| `Program.cs` | Startup and wiring |

## Sending a Message

1. `chat.js` sees Enter and calls `ChatInput.SubmitAsync`.
2. `ChatPage.SendAsync` calls `ConversationService.SendAsync`.
3. The service saves your message and an empty reply marked `Waiting`, then starts a background task and returns.
4. For a new chat, the task gets a title first and saves it.
5. It streams the reply. If the model asks for a search, the service runs it and asks the model again. Each piece is saved and raises `ConversationService.Changed`.
6. `ChatPage` and `SessionSidebar` listen for `Changed` and redraw. `ChatPage` groups redraws to about one every 60 ms.
7. The reply ends as `Complete`, `Stopped` or `Failed`.

## Design Choices

- **Replies run apart from the page.** `ConversationService` is shared by the whole app, so switching chats or refreshing does not cancel a reply. Only Stop does.
- **One reply per session at a time.** Different sessions can generate together; Ollama may queue them.
- **Immutable data.** The page can read a session while the background task writes the next version.
- **Interfaces at the edges.** `ISessionStore` and `IOllamaClient` let tests use fakes, and let a database replace the memory store.
- **Markdown is restricted.** Raw HTML is shown as text, only `http`, `https` and `mailto` links work, and images become links.

## Adding a Database Later

Implement `IMemoryStore` too. Store each message's `IsPrivate` flag and each chat's search on/off choice (now held in `ConversationService`). Losing either would expose private messages to searches.

Write a class that implements `ISessionStore` and register it in `Program.cs` instead of `InMemorySessionStore`. One thing to change first: the service saves after every streamed piece. That costs nothing in memory, but a database version should write less often.

## Tests

`tests/Rookie.Tests/` mirrors the folders above. The send flow is tested with a fake Ollama client, so no model is needed. The components have no automated tests.

## Debugging

| Problem | Start in | Good breakpoint |
|---|---|---|
| Something looks wrong | `Components/` | The component's `.razor` or `.razor.css` |
| Send, Stop or titles misbehave | `Conversations/` | `ConversationService.GenerateAsync` |
| A chat is missing or out of order | `Sessions/` | `InMemorySessionStore.SaveAsync` |
| No reply, or an Ollama error | `Ollama/` | `OllamaClient.PostAsync` |
| Search does not happen or fails | `WebSearch/`, `SystemPrompt` | `ConversationService.SearchAsync` |
| Code blocks or lists render badly | `Formatting/` | `MarkdownRenderer.ToHtml` |
