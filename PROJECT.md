# Rookie

Rookie is a self-hosted AI chat web app for a home server. It gives a browser-based, Gemini-style chat interface to a local Ollama model. The logo is described in [docs/branding.md](docs/branding.md).

## Status

Version 1 is built. It was tested on the Windows laptop, both with `dotnet run` and in Docker. It has not yet been run on the Ubuntu server.

## Running It

| Task | Command |
|---|---|
| Run on the laptop | `dotnet run --project src/Rookie.Web`, then open `http://localhost:5000` |
| Test | `dotnet test` |
| Run on the Ubuntu server | `docker compose up -d --build`, then open `http://<server-address>:5000` |
| Test the container on Windows | `docker compose build`, then `docker run --rm -p 5000:5000 --env-file src/Rookie.Web/.env -e Ollama__BaseUrl=http://host.docker.internal:11434 rookie` |

## Version 1 Scope

- Sidebar listing all chat sessions, with a "New chat" button
- Main chat window with a floating input bar
- Replies streamed as they are generated
- Model thinking shown in a collapsible section
- Web search when the model needs current information
- Memory of facts about the user across chats ([docs/memory.md](docs/memory.md))
- Light and dark mode
- Chats saved in PostgreSQL ([docs/database.md](docs/database.md))

Deferred work is in [TODO.md](TODO.md). The interface is described in [docs/UI.md](docs/UI.md), and the code layout in [docs/architecture.md](docs/architecture.md).

## Tech Stack

| Area | Choice |
|---|---|
| Runtime | .NET 10 (LTS) |
| UI | Blazor Web App, Interactive Server |
| Model server | Ollama |
| Web search | Tavily ([docs/web-search.md](docs/web-search.md)) |
| Database | PostgreSQL 18, through Npgsql |
| Deployment | Docker on Ubuntu Linux |
| Development | Windows 11 laptop |

## Users and Access

One user, on the home network and, from outside, through Tailscale. No login. Do not forward a port to Rookie from the internet. See [docs/security.md](docs/security.md).

## Architecture

```
Browser  <--SignalR-->  Rookie (Blazor Server)  <--HTTP-->  Ollama :11434
                                |        \----HTTPS-->  Tavily (web search)
                                |
                        Session store  --->  PostgreSQL
```

- The UI reaches Ollama and session storage only through interfaces, so the screens do not depend on where chats are kept.
- The model remembers nothing between requests. Rookie sends the session's message history with every request.

## Ollama

- Address: `http://localhost:11434` by default, set by configuration (`Ollama__BaseUrl` environment variable).
- Model: set by configuration (`Ollama__Model`). `qwen3.5:4b` (4.2B, Q4_K_M) is the laptop test model; the server will use a different one, not yet chosen. It must support thinking, or Rookie must leave out `"think": true`.
- Other settings: `Ollama__Think` (default `true`), `Ollama__ContextSize` (default `8192` tokens) and `Ollama__TimeoutMinutes` (default `10`). Defaults are in `src/Rookie.Web/appsettings.json`; the container's values are in `compose.yaml`.
- When a chat outgrows the context size, Ollama drops older text without saying so.
- Chat endpoint: `POST /api/chat` with `"stream": true` and `"think": true`. The response is one JSON object per line. Reasoning arrives in `message.thinking`, the answer in `message.content`, and the last line has `"done": true`.
- Observed on the Windows laptop (2026-12-27): the first request after the model unloads took about 65 s, of which 53 s was loading. A one-word reply generated 168 tokens because of thinking. The UI needs a clear waiting state.
- Also on the laptop (CPU only): a request for a one-line shell command produced about 13,500 characters of thinking over several minutes. With thinking off, a similar request finished in seconds.

### First message of a new chat

Two requests, one after the other:

1. **Title:** the first message plus an instruction to write a 3-6 word title, with `"think": false` and `"stream": false`.
2. **Reply:** the normal chat request. The title instruction is not part of the session history.

If the title request fails or returns nothing usable, use the start of the first message as the title and continue with the reply.

On the laptop (2026-12-27), a title request took about 1.3 s once the model was loaded. On a cold start it also waits for the model to load (about 40 s in that test).

## Docker and Networking

Inside a container, `localhost` means the container itself. To keep using `localhost:11434`, Rookie runs with **host networking** (`network_mode: host`).

- **Ubuntu server:** host networking works natively. Rookie's web port is then opened directly on the server.
- **Windows laptop:** use `dotnet run` for daily development. Running the container there needs Docker Desktop's host networking option turned on.

The server needs its own Ollama with the model pulled.

Rookie listens on port 5000. Change it with `ASPNETCORE_HTTP_PORTS` in `compose.yaml`.

## Windows to Linux

No conversion step is needed. The Dockerfile compiles Rookie inside a Linux .NET image. Code rules that keep it portable:

- Match file name case exactly; Linux paths are case-sensitive.
- Build paths with `Path.Combine`, never hard-coded `\`.
- Do not use Windows-only APIs or packages.
- Keep shell scripts with LF line endings.
- Do not assume the server's time zone; containers default to UTC.

## Decisions

| Date | Decision | Reason |
|---|---|---|
| 2026-12-27 | .NET 10 | .NET 8 and 9 are out of support |
| 2026-12-27 | Web app, not WPF desktop | Runs in Docker on a Linux server |
| 2026-12-27 | Blazor | C# from front to back |
| 2026-12-29 | The database is required; no in-memory chats (replaces in-memory sessions) | A missing setting should stop the start, not lose chats on the next restart |
| 2026-12-29 | Memories and the memory switch in PostgreSQL (replaces in memory for now) | They must survive a restart |
| 2026-12-29 | Chats in PostgreSQL with plain SQL; a reply is written when it ends | Two tables do not need an ORM, and streaming should not write on every piece |
| 2026-12-27 | Ollama on `localhost` | User preference; revisit later |
| 2026-12-27 | Model-generated session titles, requested before the reply | User preference |
| 2026-12-27 | Thinking off for title requests | Keeps the added wait short |
| 2026-12-27 | No thinking on/off button | Not needed for now |
| 2026-12-27 | Port 5000 | User preference |
| 2026-12-27 | Own Ollama client; Markdig is the only added app library | Small surface, easy to debug |
| 2026-12-27 | Own CSS, no component library | Gemini-like look |
| 2026-12-27 | Royal purple palette, Poppins and Inter ([docs/branding.md](docs/branding.md)) | Softer look; the rook theme |
| 2026-12-27 | Fonts stored in the app | No dependency on outside font servers |
| 2026-12-27 | Stop keeps the partial reply | User preference |
| 2026-12-27 | A session appears once its first message is sent | No empty sessions |
| 2026-12-27 | Tavily for web search, behind `IWebSearchClient` | Free tier, built for models; replaceable |
| 2026-12-27 | The model decides when to search | User preference |
| 2026-12-27 | US Eastern time and Cincinnati, OH given to the model | Answers about "today" and local questions |
| 2026-12-27 | Secrets in `src/Rookie.Web/.env` on the laptop, an OS variable on the server | Kept out of Git and the image |
| 2026-12-27 | Search on/off button, on by default | Replaces the earlier "no button" choice, for private messages |
| 2026-12-27 | Restricted links after a search | Limits what a malicious page can do |
| 2026-12-27 | Model updates through Ollama's `/api/pull` | No ports or system commands |
| 2026-12-27 | Remote access through Tailscale | No open ports |
| 2026-12-27 | Memories saved automatically, from the user's messages only, in memory for now | User preference |
| 2026-12-27 | Facts from search-off messages stay private | Same rule as private messages |
| 2026-12-27 | Rookie's self-description is in `src/Rookie.Web/Instructions/rookie.md` | Editable without code; restart to apply. Keep it up to date with new features |
| 2026-12-27 | The user's last name is removed from search queries in code; the first name is not | Prompt wording alone did not stop it, and first names are common words in other searches |
