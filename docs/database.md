# Database

Rookie saves chats in PostgreSQL 18 or newer. It does not start without a connection string.

## Setup

1. Create the tables with [schema.sql](../src/Rookie.Web/Database/schema.sql). It is safe to run again. Rookie does not run it itself.
2. Set `Database__ConnectionString`: in `src/Rookie.Web/.env` on the laptop, or as an OS variable on the server.

```
Host=<server>;Port=5432;Database=postgres;Username=<user>;Password=<password>
```

On the server, where Rookie and PostgreSQL share the machine, use `Host=localhost`. In `~/.profile`, put the whole value in single quotes, because it contains semicolons:

```bash
export Database__ConnectionString='Host=localhost;Port=5432;Database=postgres;Username=...;Password=...'
```

The startup log says `Chats are saved in PostgreSQL`, or why the database cannot be used.

## What Is Stored

| Table | Column | Content |
|---|---|---|
| `rookie_chat_sessions` | `title`, `created_at` | The chat's title and start |
| | `updated_at` | Changes with each message |
| | `is_archived` | Archived chats are left out of the sidebar. No button sets this yet |
| `rookie_chat_messages` | `role`, `content`, `private` | `user` or `assistant`, the text, and whether search was off |
| | `kind` | `text`, or `error` for a failed reply. `tool_call` and `tool_result` are not used |
| | `model`, `input_tokens`, `output_tokens` | On replies only |
| | `metadata` | Thinking, status, error text, searches and source links |
| `rookie_memories` | `content`, `private` | A fact about you, and whether it was learned with search off |
| | `source_message_id` | The reply it was saved after. Empty if typed in Settings |
| `rookie_settings` | `name`, `value` | `memory_enabled`, the "Use and save memories" switch |

## Behavior

- Your message and an empty reply are written when you send. The reply is written once more when it ends, so streaming does not write to the database.
- A reply cut off by a restart shows as stopped.
- A chat keeps the search choice of its last message.
- Token counts are Ollama's, added up over every round of a reply that searched. A stopped or failed reply has none. Title and memory requests are not counted.
- If the database cannot be reached, a message is not sent and stays in the text box. A reply that finishes but cannot be saved is shown with a warning until Rookie restarts.
- Memories are saved as they are learned. A memory keeps its text when the message it came from is deleted.

## Code

`Database/PostgresSessionStore` and `Database/PostgresMemoryStore` implement `ISessionStore` and `IMemoryStore` with plain SQL through `Npgsql`.

## Tests

The database tests are skipped unless `ROOKIE_TEST_DATABASE` names a throwaway database. **Never point it at real chats.**

```bash
docker run -d --rm --name rookie-test-db -e POSTGRES_PASSWORD=test-only -p 127.0.0.1:55432:5432 postgres:18
ROOKIE_TEST_DATABASE="Host=127.0.0.1;Port=55432;Username=postgres;Password=test-only;Database=postgres" dotnet test
docker stop rookie-test-db
```
