<!--  --># Security

Rookie has no login. Its safety depends on who can reach it: this home network and the owner's Tailscale devices.

## In the App

| Protection | Behavior |
|---|---|
| Search on/off | Messages sent with search off, and their replies, are never shown to the model while it can search, so they cannot end up in a query |
| Memory | Private facts are never given to the model while it can search; only your own words are read for facts ([memory.md](memory.md)) |
| Name filter | The user's last name is removed from every search query before it is sent. The first name is not |
| Restricted links | Once a chat has searched, only addresses a search returned are clickable in that reply and later ones. Other links are written out as text |
| Safe Markdown | Raw HTML shows as text, images never load, only web and mail links work |
| Model update | Can only download the configured model. Opens no ports and runs no commands |

Limits to keep in mind:

- The name filter covers only the last name, taken from the configured full name and from names saved in memory, as written. It is the last word of a full name. Nicknames and misspellings pass. Other details, such as an employer, are not filtered.
- Privacy covers only messages sent with search **off**. Anything typed with it on can reach Tavily.
- A web page can still feed the model false information, and a returned source can itself be a bad site.
- A link you copy and paste yourself is not protected.

## Server Setup

### Network

- Do not forward any port on the router. Reach Rookie from outside through **Tailscale**, and do not enable Tailscale Funnel.
- Publish Ollama to the server only: `-p 127.0.0.1:11434:11434` (or `"127.0.0.1:11434:11434"` under `ports:`). Ports published by Docker can bypass `ufw`.
- PostgreSQL is open to the home Wi-Fi during development. To limit it to the server, set `listen_addresses = 'localhost'` in `postgresql.conf` and use `Host=localhost`. Never forward its port.
- Chats and memories, private ones included, are stored unencrypted in the database. "Private" only means they are kept out of searches.
- Rookie listens on port 5000 on every interface, so anyone on the home Wi-Fi can use it.

### API Key

Set `WebSearch__ApiKey` as an OS environment variable for the user who runs `docker compose up`, and keep no `.env` file on the server. Note that:

- The OS still stores it somewhere; restrict who can read that file.
- `sudo` drops environment variables. Run Docker without `sudo`, or use `sudo --preserve-env=WebSearch__ApiKey`.
- Docker saves the value with the container, so anyone with Docker access can read it with `docker inspect`.
- Running `docker compose up` from a shell without the variable turns search off.

Set `Assistant__UserName` to your full name the same way, and `Database__ConnectionString` as shown in [database.md](database.md).

### Updates

- **Model:** Settings, then "Update model".
- **Ubuntu:** `unattended-upgrades` for security patches.
- **Ollama, Rookie and Tailscale:** update on a schedule from the server, not from Rookie. For Rookie, `docker compose build --pull` picks up patched .NET images.

### Backups

A second drive covers disk failure only. Keep an occasional copy elsewhere of the database, for example with `pg_dump`.
