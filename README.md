# Mistgate

An open-source, clean-room MMORPG server, written in C# on .NET 10.

The goal is a server that behaves like the official game: game rules come from the client's own data tables, and
values the client does not carry are operator settings rather than hardcoded guesses.

> **Disclaimer.** This project is not affiliated with, endorsed by, or connected to any game developer or publisher.
> Any trademarks belong to their respective owners. The project is non-commercial and is provided for education,
> preservation and interoperability research.
> It contains no game client, no game assets and no data tables: you need your own legitimately obtained copy of the
> client. Do not use it to run a commercial service.
>
> The server is an independently written, interoperable implementation: it contains no code, assets, data or keys from
> the original game. It only speaks the network protocol the client uses, so that an unmodified client can talk to it.

## Features

- Every client request handled: 838 of 838 packet handlers, one class per request, typed protobuf replies.
- Accounts and login (HTTP front, Lobby, Gateway), character creation and select, reconnect after a disconnect.
- Open world with area-of-interest visibility, monster AI on the client's navmesh, gathering, world objects.
- Server-side combat: hit/miss/crit, physical and spell damage, skills, buffs and debuffs with the client's attach rules.
- Story quests including phasing fights, achievements, missions, rewards.
- Inventory, equipment, crafting, shops, mail, trade/exchange, costs and cooldowns.
- Party, clans and alliances, friends, chat (world, clan, party, whisper), rankings.
- Instances and dungeons, world bosses, duels, player killing and alignment.
- Guild wars: castle siege, strong points, plunder, dark altar, tournaments.
- Multiple worlds per server, Wayfarer Travel, Expeditions and the Domination (cross-server) world.
- Optional clustering: several server processes sharing state through Redis.
- SQLite (default) or PostgreSQL, Docker images and compose files for production, development and clusters.

## Getting started

**Follow [docs/setup.md](docs/setup.md)**: the complete guide from a fresh clone to logging in, with the Docker quick
start and troubleshooting.

In short (.NET 10 SDK, your own installed client):

```sh
dotnet build Mistgate.sln
cd Mistgate.Server
dotnet run -- setup --client "<client install folder>" --point-client   # writes appsettings.local.json
dotnet run -- check                                                      # lists what is still missing
dotnet run
```

The repository contains no game data and no keys. You supply the data tables and navmesh from your own client (or let
the built-in updater fetch the tables), plus a few client-specific settings in `Mistgate.Server/appsettings.local.json`
(template: [appsettings.local.example.json](Mistgate.Server/appsettings.local.example.json)). At every start the server
logs a checklist of anything still missing. Release builds for Windows, Linux and macOS are attached to the GitHub
releases.

For Docker, PostgreSQL, backups, the updater and running several nodes, see [DEPLOY.md](DEPLOY.md).

## Project layout

| Project | Contents |
|---|---|
| `Mistgate.Protocol` | Network message definitions (`proto/`), generated C# |
| `Mistgate.Config` | Server settings |
| `Mistgate.Domain` | Persistent entities |
| `Mistgate.GameData` | Readers for the client's data tables |
| `Mistgate.Persistence`, `Mistgate.Persistence.Postgres` | EF Core context and migrations (SQLite, PostgreSQL) |
| `Mistgate.Net` | TCP sessions, packet framing and cipher, handler dispatch |
| `Mistgate.Cluster`, `Mistgate.Cluster.Redis` | Cluster bus and shared store (in-process, Redis) |
| `Mistgate.Game` | Game rules by area folder (`Guilds/`, `GuildWars/Siege/`, ...): services, runtime registries and their types |
| `Mistgate.Server` | Host, packet handlers, HTTP endpoints |
| `Mistgate.Server.Tests` | xUnit tests |

Project references are layered and enforced by the build (`DisableTransitiveProjectReferences`).

## Tests

```sh
dotnet test Mistgate.sln
```

Tests that need the real game data are skipped when `Mistgate.Server/GameData` has none.

## Contributing

Contributions are welcome. Please keep to the existing structure: one type per file, game code in the area folder of
its feature (no `Services/` or other per-role folders), and handlers reply with typed messages. Do not submit code,
data or assets taken from the official game or from leaked sources; everything here must be independently written.

Before opening a pull request, run the quality gate and the tests:

```sh
python tools/quality/quality_gate.py
dotnet test Mistgate.Server.Tests
```

## Rights holders

If you believe something in this repository infringes your rights, please open an issue titled "Rights notice" (or use
the contact address on the maintainer's profile). Reports are handled promptly, and content that is found to infringe
is removed.

## License

[MIT](LICENSE). The admin panel ships [Bootstrap](https://getbootstrap.com/) and
[Bootstrap Icons](https://icons.getbootstrap.com/) (MIT, licence files next to them in `Mistgate.Admin/wwwroot/lib`).
