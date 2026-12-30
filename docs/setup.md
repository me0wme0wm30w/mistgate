# Setting up a Mistgate server

This guide goes from nothing to logging in with an unmodified PC client. It takes about ten minutes.

**The short way**, once you have the server (section 2) and your pak key in a file (section 3):

```sh
dotnet run -- setup --client "<client install folder>" --pak-key-file <key file> --host <address players connect to> --point-client
dotnet run
```

`setup` reads everything it can from your client, downloads the game data of the live game, points the client at your
server and prints what is still missing. The rest of this guide explains each step.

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

The one-shot commands are `setup` (sections 3 and 4), `harvest` (section 3) and `check` (section 6).

## 3. Game data

The server reads the game rules from the client's own data, in the `GameData` folder next to the server binaries:

| Folder | Contents |
|---|---|
| `GameData/tables/` | the client's data tables as `*.csv` (items, quests, monsters, stages, strings...) |
| `GameData/navmesh/` | one `NAVIMESH_*.bin` per map (monster pathing, ground height) |

Neither folder is ever committed (`.gitignore`) or packaged. The server downloads them itself from the official content
CDN, the same place your client patches from. It needs two things from you.

### What you need

1. **Your installed, up-to-date client.** `setup` reads the client version, the official bootstrap URL, the folder of
   its downloaded content and its executable from it.
2. **The pak key of your client**: the AES-256 key of its content paks, 64 hex characters. It is not part of this
   project and never will be. Put it in a text file outside the repository, for example `~/mistgate-pak.key`, holding
   only the key (`0x` in front is fine).

### Get the data (one command)

From the server folder (section 2):

```sh
dotnet run -- setup --client "<client install folder>" --pak-key-file ~/mistgate-pak.key
```

Add `--host <address>` and `--point-client` to do section 4 and 5 in the same run. `setup`:

- reads the client version and writes it to `appsettings.local.json` (`ClientVersions`);
- reads the official bootstrap URL from the client (`ServerInfoURL`) and takes the bootstrap field prefix from that
  document (`BootstrapFieldPrefix`);
- turns the built-in updater on (`Updater:Enabled`, `EnvUrl`, `PakAesKeyFile`, `NavMesh`, `LocalPaksDir`,
  `ClientExePath`), so the server follows the live game at every start from now on;
- downloads the data tables and builds the navmesh of every map. Expect about 50 MB and well under a minute on a fast
  connection;
- prints the startup checklist.

Output of a successful run ends with:

```
updater: navmesh: 226 file(s) rebuilt
updater: installed tables, navmesh, update-state.json; ...
readiness: ready, ...
```

A map or two without navigation data in the content is normal.

**If your client already points at a server** (you changed `ServerInfoURL` yourself, without `setup --point-client`),
the client no longer knows the official URL and `setup` stops with a message. Pass it with
`--env-url <official bootstrap URL>`: the original `ServerInfoURL` value of a freshly installed client.

### Later

- The server checks the live game at every start and installs new data on its own (DEPLOY.md section 10). A new client
  version is installed only when its protocol is unchanged. Otherwise the server keeps the current one and logs why.
- `dotnet run -- harvest` runs the same download once, in the foreground, with the settings `setup` wrote. It also
  rebuilds navmesh files that are missing on disk. Use it after deleting `GameData` or after a `dotnet clean`.
- With `dotnet run`, the data lands in `GameData/` next to the built binaries (`Mistgate.Server/bin/...`). With a
  release zip, in `GameData/` next to `Mistgate.Server`. In Docker, in `MISTGATE_GAMEDATA_DIR` (section 8).

Updater details, the Docker setup and every updater setting:
[DEPLOY.md section 10](../DEPLOY.md#10-following-the-live-game-updater).

### Without the updater

You can also export the data tables of your installed client as CSV into `GameData/tables/` and the navigation data of
its maps into `GameData/navmesh/`, with tools of your choice.
[Mistgate.Server/GameData/README.md](../Mistgate.Server/GameData/README.md) lists the expected files. The tables must
match the client version you accept (`ClientVersions`). `check` (section 6) tells you what is still missing.

## 4. Settings

`Mistgate.Server/appsettings.json` holds the defaults (ports, database). Your own values go in **`appsettings.local.json`**
in the server folder. Git ignores it. Start from the example:

```sh
cp appsettings.local.example.json appsettings.local.json      # in the server folder
```

Any value in angle brackets (`<...>`) is a placeholder. The server treats it as not set.

The quickest way to fill in the client-specific values is the `setup` command. Give it your client's install folder:

```sh
dotnet run -- setup --client "<client install folder>" --pak-key-file <key file> --host <address players connect to> --point-client
```

It does the following:

- finds the client's build settings file (`Content/additional/buildversion.ini`) anywhere below the folder you give,
  and reads the client version;
- creates `appsettings.local.json`, or merges into it and keeps every other value: it sets `ClientVersions`,
  `BootstrapFieldPrefix` (read from the official bootstrap document) and, with `--host`, `PublicHost`;
- with `--pak-key-file` (or `--pak-key <hex>`), turns the updater on and downloads the game data (section 3);
- with `--point-client`, points the client at this server (section 5);
- prints what is still missing.

You can run it again at any time, for example after a client update.

| Setting (`Mistgate:...`) | What it is | Where it comes from |
|---|---|---|
| `PublicHost` | The address clients are told to connect to | `127.0.0.1` for this machine only; otherwise the server's LAN or public IP or DNS name. `setup --host` sets it |
| `ClientVersions` | Client versions the bootstrap document accepts (`Major.Minor.Patch`) | Your client's version. `setup` reads it from the client's build settings file |
| `BootstrapFieldPrefix` | Prefix of the service field names in the bootstrap document | `setup` reads it from the official bootstrap document. By hand: open that document (`Updater:EnvUrl`) in a browser; the field names end in `ServiceLogin`, `ServiceUrl` and `ServiceVersion`, and the prefix is the part in front of them |
| `PatchRootUrl` | Root of the content CDN clients patch from | What your client's live version check reports. The updater fills it in. Clients download from that CDN directly: the server never relays game content |
| `PatchSubPath` | Path of the current content patch on that CDN | Same as `PatchRootUrl` |
| `Updater:Enabled`, `Updater:EnvUrl`, `Updater:PakAesKey` / `PakAesKeyFile` | The built-in updater | Section 3. `setup --pak-key-file` sets them |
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
      fix: run "Mistgate.Server setup --client <client install folder>" (it reads the prefix from the official bootstrap document), ...
  [notice] navmesh missing: .../GameData/navmesh holds no .bin files (monsters walk in straight lines, ground height is guessed)
      fix: run "Mistgate.Server setup --client <client install folder> --pak-key-file <file>" (or "harvest" once set up); ...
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
The server looks for the tables in `GameData/tables` next to its binaries; the message shows the full path. Get them with
`setup --pak-key-file` or, once set up, `harvest` (section 3). In Docker, check `MISTGATE_GAMEDATA_DIR` and the folder
permissions.

**`game data tables incomplete: ... missing`** (fatal)
The listed tables are needed to start: character creation, the maps, and the strings that hold the packet key. Run
`harvest` again, or export the complete table set of your client again.

**`navmesh missing`** (notice)
The server runs, but monsters walk in straight lines and the ground height is guessed. Run `harvest` (section 3): it
builds every navmesh file that is missing.

**`Mistgate:ClientVersions is empty`** (error)
No client is accepted. Run `setup --client <client install folder>`, or add your client's version to
`appsettings.local.json`. A client whose version is not listed stops at the version check.

**`Mistgate:BootstrapFieldPrefix is not set`** (error)
The client reads its version check address from fields that start with this prefix. Without it, the client stops right
after loading the bootstrap document. `setup --client` reads it from the official bootstrap document; when it cannot
(no network, or the client already points at a server: pass `--env-url`), see the table in section 4.

**`Mistgate:PatchRootUrl / PatchSubPath not set`** (error)
The client cannot check its content patches. Run `setup --pak-key-file` (section 3): the updater fills both in.

**`Mistgate:PublicHost is not set`** (error) / **`Mistgate:PublicHost is 127.0.0.1`** (notice)
Clients connect to the address in `PublicHost`. The default `127.0.0.1` only works for a client on the server machine. A
leftover `<...>` placeholder from the example file counts as not set.

**`updater enabled but Mistgate:Updater:EnvUrl is not set`** (error)
Set `EnvUrl` to the official bootstrap document URL your client is configured with (section 3), or turn the updater off.

**`updater enabled but no pak key is set`**, **`... the pak key is not 64 hex characters`**, **`... the pak key file ... does not exist`** (error)
Set `Updater:PakAesKey` to the 64 hex characters of your client's pak key, or `Updater:PakAesKeyFile` to a file holding
them. A leading `0x` is allowed.

**`harvest: ...`** (from `setup` or `harvest`)
The download stopped; the game data stays as it was. The line says why: a missing pak key or `EnvUrl`, a wrong key (the
paks cannot be opened), or no connection to the content CDN. Fix it and run `harvest` again.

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
