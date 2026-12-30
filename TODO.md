# TODO

## Version 1

- [x] Create the .NET 10 Blazor solution and test project
- [x] Ollama client with streaming
- [x] In-memory session store
- [x] Sidebar, chat window and input bar ([docs/UI.md](docs/UI.md))
- [x] Collapsible thinking section
- [x] Loading state
- [x] Model-generated session titles
- [x] Stop button and Markdown rendering
- [x] Light and dark mode
- [x] Dockerfile and compose file

## Later

- [x] Web search (Tavily)
- [ ] Sports data tool for truly live scores
- [ ] Find a better way to give Rookie the time: it can be up to 14 minutes behind, and the exact time would make Ollama reread the chat every minute
- [x] Search on/off, restricted links, model update button
- [ ] Tailscale on the server
- [x] Save the private flag and search choice in the database
- [x] Memory across chats
- [x] Save memories in the database
- [ ] Summaries of past chats in memory
- [x] Database for chats ([docs/database.md](docs/database.md))
- [ ] Archive button for chats (the store already supports it)
- [ ] Limit PostgreSQL to the server once development over Wi-Fi is done
- [ ] `+` button for file uploads
- [ ] Three-dot menu on each session: pin, rename, delete
- [x] Rookie logo
- [ ] Choose the server's model
- [ ] Revisit how Rookie connects to Ollama (currently `localhost`)
- [ ] Decide how code gets from the Windows laptop to the Ubuntu server
- [ ] Run Rookie on the Ubuntu server
