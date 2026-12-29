# Setting up a Mistgate server

This guide goes from nothing to logging in with an unmodified PC client. It takes about fifteen minutes plus the time to
get the game data.

The repository ships **no game data and no keys**: no data tables, no navmesh, no content paks, no pak key and no
packet key. Every operator supplies them from their own, legitimately obtained copy of the client. The server reads the
packet key from the client's own tables at startup.

Contents:

1. [Prerequisites](#1-prerequisites)
2. [Get the server](#2-get-the-server)
3. [Game data](#3-game-data)
4. [Settings](#4-settings)
5. [Point the client at the server](#5-point-the-client-at-the-server)
6. [First run](#6-first-run)
7. [Admin account](#7-admin-account)
8. [Docker quick start](#8-docker-quick-start)
9. [Troubleshooting](#9-troubleshooting)

## 1. Prerequisites

- The PC client, installed and updated to the current version.
- One of:
  - the [.NET 10 SDK](https://dotnet.microsoft.com/download) to build from source, or
  - a release zip from the project's GitHub Releases page (self-contained, no .NET needed), or
  - Docker Engine 24+ with Compose v2 (section 8).
- Free TCP ports 8080 (HTTP: bootstrap, login, admin panel), 7000 (Front) and 7100 (Gateway). Open them on the firewall
  if players connect from other machines.
- Optional: PostgreSQL 16 (the default database is a local SQLite file), Redis 7 for running several nodes
  ([DEPLOY.md](../DEPLOY.md)).

## 2. Get the server

From source:

```sh
git clone https://github.com/me0wme0wm30w/mistgate.git mistgate
cd mistgate
dotnet build Mistgate.sln
```

Or unzip a release (`mistgate-server-<version>-<platform>.zip`). In this guide, the **server folder** is
`Mistgate.Server/` of the clone, or the unzipped `mistgate-server/` folder. Run every command from it:

| You use | Start the server | Run a one-shot command |
|---|---|---|
| the source | `cd Mistgate.Server && dotnet run` | `dotnet run -- <command> ...` |
| a release zip (Windows) | `Mistgate.Server.exe` | `Mistgate.Server.exe <command> ...` |
| a release zip (Linux, macOS) | `./Mistgate.Server` | `./Mistgate.Server <command> ...` |

The one-shot commands are `check` (section 6) and `setup` (section 4).

## 3. Game data

The server reads the game rules from the client's own data, in the `GameData` folder next to the server binaries:

| Folder | Contents |
|---|---|
| `GameData/tables/` | the client's data tables as `*.csv` (items, quests, monsters, stages, strings...) |
| `GameData/navmesh/` | one `NAVIMESH_*.bin` per map (monster pathing, ground height) |

With `dotnet run`, put them in `Mistgate.Server/GameData/`: each build copies that folder next to the binaries. With a
release zip, `GameData/` is already next to the binaries. Neither folder is ever committed (`.gitignore`) or packaged.

There are two ways to fill them.

### a) The built-in updater

The updater downloads the table set of the live game straight from the official content CDN, extracts it and swaps it
into place at every start, so the server follows the live game without anyone launching the client. It is off by default.
Turn it on in `appsettings.local.json` (section 4):

```json
{
  "Mistgate": {
    "Updater": {
      "Enabled": true,
      "EnvUrl": "<the official bootstrap document URL your client is configured with>",
      "PakAesKeyFile": "<path to a file holding your pak key as 64 hex characters>"
    }
  }
}
```

- **`EnvUrl`** is the `ServerInfoURL` value in your client's build settings file (section 5) before you point it at
  your server. `setup --point-client` keeps a copy of the original file, so you can look it up there later.
- **`PakAesKey`** or **`PakAesKeyFile`** is the AES-256 key of your client's content paks (64 hex characters). You supply it
  yourself; it is never part of this project. `PakAesKeyFile` wins when both are set. Keep the key out of git.
- **`ClientVersions`** must hold the version you start from: `setup` writes it.
- **`NavMesh: true`** also rebuilds the navmesh files of the maps that a release changes. Maps that no release touches are
  not built, so for a complete navmesh also use way b) once.
- **`LocalPaksDir`** can point at your client's downloaded paks folder: matching paks are read from there instead of being
  downloaded.

The updater also fills in `PatchRootUrl` and `PatchSubPath` (section 4) and puts the installed client version first in
`ClientVersions`. Whatever goes wrong, it logs the problem and the server starts on the data it has. Details, the
Docker setup and every updater setting: [DEPLOY.md section 10](../DEPLOY.md#10-following-the-live-game-updater).

### b) Export the data from your client

Export the data tables of your installed client as CSV into `GameData/tables/` and the navigation data of its maps into
`GameData/navmesh/`, with the tools of your choice. [Mistgate.Server/GameData/README.md](../Mistgate.Server/GameData/README.md)
lists the expected files. The tables must match the client version you accept (`ClientVersions`).

Either way, `check` (section 6) tells you what is still missing.

## 4. Settings

`Mistgate.Server/appsettings.json` holds the defaults (ports, database). Your own values go in **`appsettings.local.json`**
in the server folder. Git ignores it. Start from the example:

```sh
cp appsettings.local.example.json appsettings.local.json      # in the server folder
```

Any value in angle brackets (`<...>`) is a placeholder. The server treats it as not set.

The quickest way to fill in the client-specific values is the `setup` command. Give it your client's install folder:

```sh
dotnet run -- setup --client "<client install folder>" --host <address players connect to> --point-client
```

It does the following:

- finds the client's build settings file (`Content/additional/buildversion.ini`) anywhere below the folder you give,
  and reads the client version;
- creates `appsettings.local.json`, or merges into it and keeps every other value: it sets `ClientVersions` and, with
  `--host`, `PublicHost`;
- with `--point-client`, points the client at this server (section 5);
- prints what is still missing.

You can run it again at any time, for example after a client update.

| Setting (`Mistgate:...`) | What it is | Where it comes from |
|---|---|---|
| `PublicHost` | The address clients are told to connect to | `127.0.0.1` for this machine only; otherwise the server's LAN or public IP or DNS name. `setup --host` sets it |
| `ClientVersions` | Client versions the bootstrap document accepts (`Major.Minor.Patch`) | Your client's version. `setup` reads it from the client's build settings file |
| `BootstrapFieldPrefix` | Prefix of the service field names in the bootstrap document | The field prefix your client's bootstrap document uses. Open the official bootstrap document (`EnvUrl` above) in a browser: the field names end in `ServiceLogin`, `ServiceUrl` and `ServiceVersion`, and the prefix is the part in front of them |
| `PatchRootUrl` | Root of the content CDN clients patch from | What your client's live version check reports. The updater fills it in. Clients download from that CDN directly: the server never relays game content |
| `PatchSubPath` | Path of the current content patch on that CDN | Same as `PatchRootUrl` |
| `Updater:Enabled`, `Updater:EnvUrl`, `Updater:PakAesKey` / `PakAesKeyFile` | The built-in updater | Section 3a |
| `Admin:Enabled` | The admin panel under `/admin` | Section 7 |
| `HttpPort`, `FrontPort`, `GatewayPort` | Listening ports (8080, 7000, 7100) | Change them only if they are taken. Clients are told `PublicHost:port` |
| `DatabaseProvider`, `ConnectionString` | Database (default: SQLite file `mistgate.db`) | [DEPLOY.md](../DEPLOY.md) for PostgreSQL |

Gameplay settings (rates, level cap, schedules...) are listed in [settings.md](settings.md). Every setting can also be
given as an environment variable (`Mistgate__PublicHost=...`, lists as `Mistgate__ClientVersions__0=...`), which wins
over the files.

## 5. Point the client at the server

The client reads its first URL, the bootstrap document, from the `ServerInfoURL` setting of its build settings file,
`Content/additional/buildversion.ini` below its install folder. Point it at your server:

```ini
ServerInfoURL="http://<PublicHost>:<HttpPort>/env/WIN/env.json"
```

`setup --point-client` does this for you, with `--host` (or `127.0.0.1`) and the configured `HttpPort`. Before its first
change it keeps a copy of the original file next to it as `buildversion.ini.before-mistgate`. Copy that file back to
return the client to the official service. A client update may restore the original file: run `setup` again afterwards.

## 6. First run

Check that everything is in place:

```sh
dotnet run -- check
```

`check` prints the startup checklist and exits with 0 when the server is ready, or 1 when it is not. It starts nothing
and changes nothing. The same checklist is logged at every start:

```
readiness: NOT READY for clients, 2 item(s) to look at (docs/setup.md, "Troubleshooting")
  [error] Mistgate:BootstrapFieldPrefix is not set: clients will not find the version check
      fix: set it to the field prefix your client's bootstrap document uses (appsettings.local.json)
  [notice] navmesh missing: .../GameData/navmesh holds no .bin files (monsters walk in straight lines, ground height is guessed)
      fix: extract the navmesh from your client into that folder, or enable the updater with NavMesh on (docs/setup.md)
```

- **fatal**: the server cannot start, and it stops right after the checklist.
- **error**: the server starts, but clients cannot connect or play.
- **notice**: everything works; something is degraded, or a first-run step is left.

When `check` reports ready, start the server:

```sh
cd Mistgate.Server
dotnet run
```

Expect `readiness: ready`, `warm-up: ...` and `http: N endpoint classes` in the log. On its first start the server
creates `mistgate.db` (the database) and `auth.secret` (signs login tickets) in the server folder. Keep both private and
back them up.

Start the client the usual way. It loads the bootstrap document from your server, passes the version check, patches from
the official CDN if needed, and shows the login. Guest login is on by default (`Mistgate:GuestLoginAllowed`).

## 7. Admin account

The admin panel (web UI under `/admin`, JSON API under `/admin/api`) is off by default.

1. Set `"Admin": { "Enabled": true }` in `appsettings.local.json` and restart the server.
2. The log shows `admin: no admin account yet; first-run setup token: ...`. To choose the token yourself, set
   `Admin:SetupToken` instead.
3. Open `http://127.0.0.1:8080/admin` on the server machine and create the first owner account with that token. It works
   once. Then create gamemaster or viewer accounts from the panel.

The panel only answers requests from the server machine itself. For remote access see
[DEPLOY.md section 12](../DEPLOY.md#12-admin-panel). The API is described in [admin-api.md](admin-api.md).

## 8. Docker quick start

The compose setup runs the server with PostgreSQL. The image contains no game data and no settings: the game data is
mounted read-only from the host, and your settings come from `.env` and a mounted `appsettings.local.json`.

```sh
git clone https://github.com/me0wme0wm30w/mistgate.git mistgate && cd mistgate

# 1. game data on the host (section 3): tables/ and navmesh/ under one folder, readable by the container user (UID 1654)
mkdir -p Mistgate.Server/GameData/tables Mistgate.Server/GameData/navmesh   # then fill them
chmod -R a+rX Mistgate.Server/GameData

# 2. settings: .env (address, data folder) and appsettings.local.json (client values, section 4)
cp .env.example .env                                         # set MISTGATE_PUBLIC_HOST
cp Mistgate.Server/appsettings.local.example.json appsettings.local.json
chmod 644 appsettings.local.json                             # edit: ClientVersions, BootstrapFieldPrefix, PatchRootUrl, PatchSubPath

# 3. secrets: database password and ticket secret, never in git or in the image
mkdir -p secrets
openssl rand -base64 32 | tr -d '\n' > secrets/db_password
head -c 32 /dev/urandom > secrets/auth.secret
chmod 644 secrets/db_password secrets/auth.secret

# 4. check, then start
docker compose build
docker compose run --rm --no-deps server check
docker compose up -d
docker compose logs -f server
```

- `appsettings.local.json` is mounted read-only at `/app/appsettings.local.json`. Compose refuses to start when the file
  is missing (set `MISTGATE_LOCAL_SETTINGS` in `.env` to keep it elsewhere). Environment variables (`Mistgate__*` in
  `docker-compose.yml`, values from `.env`) win over it, so `PublicHost` comes from `MISTGATE_PUBLIC_HOST`.
- The game data folder is `MISTGATE_GAMEDATA_DIR` (default `./Mistgate.Server/GameData`).
- To fill `ClientVersions` with `setup`, run it on a machine with the client installed (from source or a release zip)
  and copy the resulting `appsettings.local.json`. Point the client at `http://<MISTGATE_PUBLIC_HOST>:8080/env/WIN/env.json`.
- The updater needs a writable game data folder and the pak key as a Docker secret: use `docker-compose.updater.yml`
  ([DEPLOY.md section 10](../DEPLOY.md#in-docker)).
- In Docker, admin requests from the host do not come from loopback. See
  [DEPLOY.md section 12](../DEPLOY.md#12-admin-panel) before you enable the panel.
- Backups, updates, moving from SQLite, clusters: [DEPLOY.md](../DEPLOY.md).

## 9. Troubleshooting

Find the line that `check` or the startup log printed.

**`game data tables missing: ... holds no .csv tables`** (fatal)
The server looks for the tables in `GameData/tables` next to its binaries; the message shows the full path. With
`dotnet run`, put them in `Mistgate.Server/GameData/tables` and build again (`dotnet run` builds). In Docker, check
`MISTGATE_GAMEDATA_DIR` and the folder permissions. Or enable the updater (section 3a).

**`game data tables incomplete: ... missing`** (fatal)
The listed tables are needed to start: character creation, the maps, and the strings that hold the packet key. Export
the complete table set of your client again.

**`navmesh missing`** (notice)
The server runs, but monsters walk in straight lines and the ground height is guessed. Add the navmesh files (section 3).

**`Mistgate:ClientVersions is empty`** (error)
No client is accepted. Run `setup --client <client install folder>`, or add your client's version to
`appsettings.local.json`. A client whose version is not listed stops at the version check.

**`Mistgate:BootstrapFieldPrefix is not set`** (error)
The client reads its version check address from fields that start with this prefix. Without it, the client stops right
after loading the bootstrap document. See the table in section 4.

**`Mistgate:PatchRootUrl / PatchSubPath not set`** (error)
The client cannot check its content patches. Set both to what your client's live version check reports, or enable the
updater, which fills them in.

**`Mistgate:PublicHost is not set`** (error) / **`Mistgate:PublicHost is 127.0.0.1`** (notice)
Clients connect to the address in `PublicHost`. The default `127.0.0.1` only works for a client on the server machine. A
leftover `<...>` placeholder from the example file counts as not set.

**`updater enabled but Mistgate:Updater:EnvUrl is not set`** (error)
Set `EnvUrl` to the official bootstrap document URL your client is configured with (section 3a), or turn the updater off.

**`updater enabled but no pak key is set`**, **`... the pak key is not 64 hex characters`**, **`... the pak key file ... does not exist`** (error)
Set `Updater:PakAesKey` to the 64 hex characters of your client's pak key, or `Updater:PakAesKeyFile` to a file holding
them. A leading `0x` is allowed.

**`admin panel on but no admin account exists yet`** (notice)
Create the first owner (section 7). `check` only reports this when it can read the database.

Other problems:

- **`config error: ...` at startup**: the cluster settings are inconsistent ([DEPLOY.md section 9](../DEPLOY.md#9-running-several-nodes-cluster)).
- **The server stops with an error about `auth.secret`**: the file must hold exactly 32 bytes. Delete it to have a new
  one created; players then log in again.
- **Address already in use**: another program uses 8080, 7000 or 7100. Change `HttpPort` / `FrontPort` / `GatewayPort`,
  and point the client at the new HTTP port.
- **The client reaches the server but does not get past the version check**: its version is not in `ClientVersions`, or
  the client was updated. Run `setup` again.
- **The client still talks to the official service**: it is not pointed at your server, or a client update restored its
  build settings file. Run `setup --point-client` again.

## Running the tests

```sh
dotnet test Mistgate.sln
```

Tests that need the real game data read it from `Mistgate.Server/GameData`. Without it, they are reported as skipped
("game data not present"), so a fresh clone passes. Install the data (section 3) to run them all.
