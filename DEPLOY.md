# Deploying the Mistgate server with Docker

The image runs `Mistgate.Server` against PostgreSQL. Without Docker, the server keeps its default
single-file SQLite database (`Mistgate:DatabaseProvider` = `Sqlite`, `mistgate.db`). Docker is optional.

| File | Purpose |
|---|---|
| `Dockerfile` | Multi-stage build: the .NET 10 SDK publishes `Mistgate.Server`, and the `aspnet:10.0` runtime runs it as the non-root user `app`. |
| `docker-compose.yml` | Production setup: `server` and `postgres:16`, a named volume `pgdata`, a healthcheck, `restart: unless-stopped`, and ports 8080/7000/7100. |
| `docker-compose.dev.yml` | Development override: PostgreSQL on `localhost:5432`, GM chat commands on, debug logging, and pgAdmin. |
| `docker-compose.cluster.yml` | Cluster example: two server nodes, Redis and PostgreSQL (see "Running several nodes"). |
| `docker-compose.updater.yml` | Override that enables the client data updater with a writable `GameData` mount (see "Following the live game"). |
| `.env.example` | Non-secret settings. Copy it to `.env`. |
| `secrets/` | Database password and `auth.secret`. You create this folder; it is git-ignored and never copied into the image. |

## 1. Prerequisites

- Docker Engine 24+ with the Compose v2 plugin (`docker compose version` ≥ 2.17).
- This repository, checked out (for example to `/opt/mistgate/server`).
- The client game data, which is not in git: `tables/` and `navmesh/`. They are mounted read-only at run time (see step 2).
  (The protocol descriptors are in the repo, under `Mistgate.Protocol/proto`.)
- Open the ports 8080 (HTTP: bootstrap, auth), 7000 (Front) and 7100 (Gateway) on the firewall.
  Clients are told `PublicHost:port`, so the host ports must stay equal to the container ports. If you change one, change the matching `Mistgate:HttpPort` / `FrontPort` / `GatewayPort` too.

Folder layout used by the defaults:

```
/opt/mistgate/
  server/                     this repo
    .env                      from .env.example
    appsettings.local.json    from Mistgate.Server/appsettings.local.example.json
    secrets/db_password
    secrets/auth.secret
    Mistgate.Server/GameData/tables/    *.csv
    Mistgate.Server/GameData/navmesh/   NAVIMESH_*.bin
```

## 2. Game data

Populate `tables/` and `navmesh/` from the client, as described in `Mistgate.Server/GameData/README.md`.
They can live anywhere on the host: set `MISTGATE_GAMEDATA_DIR` in `.env` to the folder that contains both subfolders.
The container mounts them read-only at `/app/GameData/tables` and `/app/GameData/navmesh`.
`login_sequence.json` is versioned and baked into the image.

The container runs as UID 1654. The files must be readable by it (`chmod -R a+rX <dir>`).

## 3. Settings and secrets

```sh
cp .env.example .env          # set MISTGATE_PUBLIC_HOST to the address players connect to
mkdir -p secrets && chmod 700 secrets
openssl rand -base64 32 | tr -d '\n' > secrets/db_password   # PostgreSQL password
head -c 32 /dev/urandom > secrets/auth.secret                 # 32 raw bytes: signs login / reconnect tickets
chmod 644 secrets/db_password secrets/auth.secret             # readable by postgres (999) and the server (1654) inside the containers
```

- **`db_password`** is read by PostgreSQL (`POSTGRES_PASSWORD_FILE`) when it creates the database on the first start of the `pgdata` volume. The server reads it through `Mistgate:DatabasePasswordFile`.
  Changing this file later does not change the password inside an existing database. To change it, run `ALTER USER mistgate PASSWORD '...'` and then update the file.
- **`auth.secret`** must hold exactly 32 bytes (`Mistgate:AuthSecretPath`). The server refuses to start if it does not.
  To keep the tickets of an existing install valid, copy its `Mistgate.Server/auth.secret` here instead.
- **`appsettings.local.json`** (next to `.env`, or `MISTGATE_LOCAL_SETTINGS`) holds the client-specific settings
  (`ClientVersions`, `BootstrapFieldPrefix`, `PatchRootUrl`, `PatchSubPath`, updater). It is mounted read-only into the
  container, and compose refuses to start without it. Create it from `Mistgate.Server/appsettings.local.example.json`
  ([docs/setup.md](docs/setup.md), section 4) and make it readable by UID 1654 (`chmod 644`).
- Other server settings are environment variables of the `server` service: `Mistgate__<Key>`, for example `Mistgate__LevelCap: "120"`.
  Gameplay values (rates, level cap, schedules, PK and boss timings...) can instead be changed live from the admin panel
  (section 12); the full list, with what needs a restart, is in [docs/settings.md](docs/settings.md).
  Lists use an index: `Mistgate__Worlds__0__Id`, and so on.
  For many settings, mount a file: `./appsettings.Production.json:/app/appsettings.Production.json:ro`.

Never put passwords in `.env`, in the compose files or in the image.

## 4. Start

```sh
docker compose up -d --build
docker compose run --rm --no-deps server check    # the startup checklist; exit code 0 = ready
docker compose logs -f server     # expect "database: Postgres", "readiness: ...", "warm-up: ..." and "http: N endpoint classes"
```

On every start the server applies its PostgreSQL migrations (`Mistgate.Persistence.Postgres/Migrations`).
An empty database gets the full schema.

## 5. Development stack

```sh
docker compose -f docker-compose.yml -f docker-compose.dev.yml up -d --build
```

This adds:
- PostgreSQL on `127.0.0.1:5432` (user/database from `.env`, password from `secrets/db_password`);
- `Mistgate__Developer__GamemasterCommands=true` (GM chat: /money, /mail, /level, ...);
- debug logging;
- pgAdmin on <http://127.0.0.1:5050>, logging in with `PGADMIN_EMAIL` / `PGADMIN_PASSWORD` from `.env`. Register the server there with host `postgres` and port `5432`.

Never expose the dev stack publicly.

## 6. Updating to a new version

```sh
docker compose exec -T postgres pg_dump -U mistgate -d mistgate -Fc > backups/mistgate-$(date +%Y%m%d-%H%M).dump   # backup first
git pull
# optional: keep the old image for a rollback by bumping MISTGATE_VERSION in .env
docker compose up -d --build      # rebuilds the image and restarts the server; the new migrations apply on start
```

If the client version changes, refresh `tables/` / `navmesh/` (and `Mistgate.Protocol/proto` if the protocol changed) before rebuilding.
With the updater enabled (section 10), new data revisions, and new client versions with an unchanged protocol, are installed on boot.

## 7. Backups

The database lives in the `pgdata` volume (`mistgate_pgdata`).

```sh
mkdir -p backups
docker compose exec -T postgres pg_dump -U mistgate -d mistgate -Fc > backups/mistgate-$(date +%Y%m%d-%H%M).dump
```

Also back up `secrets/` and `.env`. Example nightly cron line: `0 4 * * * cd /opt/mistgate/server && docker compose exec -T postgres pg_dump -U mistgate -d mistgate -Fc > backups/mistgate-$(date +\%F).dump`.

Restore into the stopped server's database:

```sh
docker compose stop server
docker compose exec -T postgres pg_restore -U mistgate -d mistgate --clean --if-exists < backups/mistgate-YYYYMMDD-HHMM.dump
docker compose start server
```

## 8. Moving an existing SQLite save (mistgate.db) to PostgreSQL

The server includes a one-shot command for this: `copy-sqlite-to-postgres <mistgate.db>`. It works as follows:

- It copies the SQLite file (and its `-wal`) to a temp file, upgrades that copy to the current schema, and reads from the copy. The original is never written.
- It migrates the PostgreSQL database and refuses to run unless the database holds no game rows yet.
- It copies every table of the current model, keeping all ids, in a single transaction. Then it moves the id sequences past the copied ids. On any error, nothing is committed.

Steps:

1. Stop the old server, so that `mistgate.db` is complete. Put `mistgate.db` (plus `mistgate.db-wal` if present) in a folder, for example `/opt/mistgate/import/`, readable by UID 1654.
2. Start only the database: `docker compose up -d postgres`.
3. Run the copy:
   ```sh
   docker compose run --rm -v /opt/mistgate/import:/import:ro server copy-sqlite-to-postgres /import/mistgate.db
   ```
   It logs one line per table (`import: characters 12 rows`) and finishes with `import: N tables, M rows copied`.
4. Copy the old `auth.secret` to `secrets/auth.secret` (optional; it only keeps outstanding reconnect tickets valid).
5. Start everything: `docker compose up -d`.

The same command works outside Docker, from a published server folder:

```sh
dotnet Mistgate.Server.dll copy-sqlite-to-postgres path/to/mistgate.db \
  --Mistgate:DatabaseProvider=Postgres "--Mistgate:ConnectionString=Host=...;Database=mistgate;Username=mistgate;Password=..."
```

Differences from SQLite to know about:

- Text columns with a maximum length (for example character names, 24) are enforced by PostgreSQL. SQLite never enforced them, so the copy stops on an over-long value and names the column.
- Character names stay case-insensitive (unique and equal ignoring case). On PostgreSQL this uses an ICU collation called `NOCASE`, created by the migrations. The `postgres:16` image includes ICU.
- Dates are stored as `timestamp without time zone`, holding UTC, exactly like the SQLite text dates.

## 9. Running several nodes (cluster)

By default one server process serves everything: every world, the Domination server, the HTTP front, Front and Gateway.
That stays the default (`Mistgate:Cluster:Mode` = `Single`); nothing below applies to it.

With `Mistgate:Cluster:Mode` = `Redis`, several server processes ("nodes"), on one or several machines, serve one cluster:

- every node runs the HTTP front, the Front and the Gateway, and lists every world in the server list (with the online counts of all nodes);
- each world is hosted by exactly one node: its players, and players visiting it (expedition), connect to that node's Gateway,
  which is the world's `Host`/`Port` in `Mistgate:Worlds`;
- one node hosts the cross-server stages (the Domination server) and runs the guild war clock; the others send Domination players
  to `Mistgate:Cluster:ConquerHost`/`ConquerPort`;
- the nodes share one PostgreSQL database, one `auth.secret`, and a Redis server for the cluster state (who is online where,
  login / reconnect tickets, pending world moves, leases) and the message bus between nodes.

### Example: two nodes on one host

`docker-compose.cluster.yml` runs `node-a` (world 1 + Domination, ports 8080/7000/7100) and `node-b` (world 2, ports 8081/7001/7101)
with Redis and PostgreSQL. Prepare `.env`, `secrets/` and the game data exactly as in steps 1 to 3, then:

```sh
docker compose -f docker-compose.cluster.yml up -d --build
docker compose -f docker-compose.cluster.yml logs -f node-a node-b    # expect "cluster: node node-a joined, hosting world:1, cross-server"
```

Open 8080/7000/7100 and 8081/7001/7101 on the firewall. Redis is not published: only the nodes reach it on the compose network.
Never expose Redis publicly; if it runs elsewhere, protect it with a password and TLS in the connection string.

On separate machines, run one node per machine with the default ports, give each world the address of the machine that hosts it
(`Mistgate__Worlds__N__Host`), point every node at the same PostgreSQL and Redis, and copy the same `secrets/auth.secret` to each.

### Cluster settings

| Setting | Default | Meaning |
|---|---|---|
| `Mistgate:Cluster:Mode` | `Single` | `Single` (one process, in-memory state) or `Redis` |
| `Mistgate:Cluster:NodeId` | machine name + process id | Unique node name. Set it explicitly: a restarted node with the same id takes its worlds back at once |
| `Mistgate:Cluster:RedisConnectionString` | (empty) | StackExchange.Redis configuration, e.g. `redis:6379` or `redis:6379,password=...,ssl=true`. Redis 6.2 or newer |
| `Mistgate:Cluster:KeyPrefix` | `mistgate:` | Prefix of every Redis key and channel (several clusters can share one Redis) |
| `Mistgate:Cluster:HostedWorlds` | (empty = all) | Ids of the worlds this node hosts |
| `Mistgate:Cluster:HostsCrossServer` | `true` | This node hosts the Domination server and the cross-server stages, and runs the guild war clock |
| `Mistgate:Cluster:ConquerHost` / `ConquerPort` | this node | Gateway of the node hosting the Domination server |
| `Mistgate:Cluster:HeartbeatSeconds` | `10` | Heartbeat period. Presence, sessions and leases expire after three missed beats |

The server refuses to start in cluster mode when the database is SQLite, `Mistgate:AuthSecretPath` is empty (each node would generate its
own secret), Redis is not configured, a hosted world is not in `Mistgate:Worlds`, a world hosted elsewhere has no `Host`, or the Domination
server is hosted elsewhere without `ConquerHost`. On startup each node claims its worlds (and the Domination server) in Redis: if another
live node already holds one, the node waits for three heartbeats (a node that just died) and then stops with an error naming the holder.

### What is shared and what stays on a node

- **Shared through Redis:** who is online where (friend lists, whisper delivery, the "online" flag of searches, server list counts,
  expedition / Domination visitor caps); login and reconnect tickets (Front on one node, Gateway on another); pending world moves
  (expedition, Domination, return, server transfer) and the visit itself, handed to the node of the target world; the exchange lock;
  "already logged in" (a new login closes the account's older connection on whichever node holds it).
- **Delivered to every node:** whispers, mail arrival, friend and guild notices, clan and alliance chat (and its backlog), party / squad
  chat to members on another node, guild war and other server-wide announcements.
- **Node-local by design:** everything inside a zone (movement, combat, buffs, monsters, casting, duels, loot), instances and dungeons,
  parties, hunting squads and dungeon matching. These only involve players of the same server (or the same zone), and every player of a
  world, visitors included, is on the node hosting it, so nothing is lost. World chat is keyed by the world played on, which also lives
  on one node. (A party member who leaves on an expedition to a world hosted elsewhere still gets party chat, through the bus.)
- **One node only:** the guild war clock (phases, battlefields, results) runs on the cross-server node; operator `/war` commands must be
  given there. Its status pushes reach every node. Per-player clocks (daily / weekly resets, regeneration, EXP boosters, expedition
  windows) run on the node the player is on.
- **Migrations:** nodes starting together apply the PostgreSQL migrations one at a time (a lock in Redis).

If Redis goes away, players already in the game keep playing on their node, but logins and world moves (their tickets and transits live
in Redis), cross-node messages and presence stop until it is back.

## 10. Following the live game (updater)

The server can keep its client data in step with the official live game by itself, without anyone launching the client.
It is off by default (`Mistgate:Updater:Enabled` = `false`). Then the server serves exactly the data on disk and the configured versions.

### What it does on boot

Before anything loads `GameData`, the updater runs once:

1. It finishes the rollback of a swap a crash interrupted, if there is one.
2. It reads `GameData/update-state.json`: the installed client version, patch path, data revision and the md5 of every table.
   On the first run it records these from the config (`ClientVersions`, `PatchSubPath`) and the files on disk.
3. It asks the live game what it serves: `env.json`, then the version check, then `datainfo.json` and `PatchInfo.json`.
   The version check is sent for the configured store first, then Google Play and the App Store; they share one patch path.
4. It decides what to do with the result:
   - **Same client version, new data revision or patch path:** it applies the update.
   - **New client version:** it applies the update only when the protocol of that client is verified unchanged. This needs
     `ClientExePath`: the executable of an installed client already updated to that version. When there is no such client, or its
     protocol differs, it keeps serving the installed version. It also writes `GameData/.update/pending-<version>.md`, which says
     what differs and that `tools/update` and a rebuild are needed.
5. It applies an update like this:
   - It downloads `TA_<revision>.pak` (resumable).
   - It extracts the tables into `GameData/.update/staging/` and checks every csv against `datainfo.json`.
   - With `NavMesh` on, it rebuilds the navmesh files whose maps changed. It reads only those map files from the CDN, with ranged
     requests, never whole paks.
   - It swaps the new set into place with folder renames. The replaced set stays in `GameData/.update/previous/`.
6. The server announces the installed version (first in `ClientVersions`) and patch path (`PatchSubPath`).
   These values come from the state file, so they persist across restarts without any change to the config.

Any failure is logged, and the server boots on the data it has: an unreachable service, a failed check, the time limit, or a crash.
The server never loads a half-written set.

**Rollback by hand:** stop the server, then move `GameData/.update/previous/*` back over `GameData/`.
To stay on that set, turn the updater off.

### Settings

| Setting | Default | Meaning |
|---|---|---|
| `Mistgate:Updater:Enabled` | `false` | Run the updater on boot |
| `Mistgate:Updater:EnvUrl` | empty | URL of the official bootstrap document (set it to enable updates) |
| `Mistgate:Updater:StoreType` | `XSOLLA` | Store sent first in the version check |
| `Mistgate:Updater:ClientExePath` | (empty) | Executable of an installed, updated client; needed to follow a new client version |
| `Mistgate:Updater:PakAesKey` | (empty) | AES-256 key of the content paks, 64 hex characters. Required |
| `Mistgate:Updater:PakAesKeyFile` | (empty) | File holding the key, e.g. a Docker secret; wins over `PakAesKey` |
| `Mistgate:Updater:NavMesh` | `false` | Also rebuild navmesh files whose maps changed |
| `Mistgate:Updater:LocalPaksDir` | (empty) | Folder of already downloaded paks (e.g. a client's `Patches`), used read-only when one matches the manifest |
| `Mistgate:Updater:TimeoutMinutes` | `30` | Limit for the whole run; on expiry the server boots on the data it has |
| `Mistgate:Updater:RequestTimeoutSeconds` | `60` | Per request: time to the headers, and the longest pause while a body streams |
| `Mistgate:Updater:Attempts` | `3` | Attempts per request (at least 2); an interrupted download resumes where it stopped |
| `Mistgate:Updater:MaxParallelRequests` | `4` | Concurrent requests while reading map files (navmesh only) |

The updater needs a **writable** `GameData` folder, because it renames `tables/` and `navmesh/` inside it.
Outside Docker that is the `GameData` folder next to `Mistgate.Server.dll`.

### In Docker

The default compose files mount `tables/` and `navmesh/` read-only, so the updater cannot run there and stays off.
To enable it, use the override file. It mounts the whole `MISTGATE_GAMEDATA_DIR` folder writable at `/app/GameData`.
That folder must therefore also hold `login_sequence.json`; the repository's `Mistgate.Server/GameData` does.

```sh
printf '%s' '<64 hex characters>' > secrets/pak_key && chmod 644 secrets/pak_key
sudo chown -R 1654 "${MISTGATE_GAMEDATA_DIR:-./Mistgate.Server/GameData}"     # the container user must be able to write it
docker compose -f docker-compose.yml -f docker-compose.updater.yml up -d     # Docker Compose 2.24.4+ (!override)
docker compose logs server | grep updater
```

Set `MISTGATE_UPDATER_NAVMESH=true` in `.env` to rebuild navmesh files too.
To follow new client versions in Docker, also mount an updated client read-only and set `Mistgate__Updater__ClientExePath`.

Do not enable the updater on nodes that share one `GameData` folder (`docker-compose.cluster.yml`).
A node that swaps the folder would change it under the other nodes.

## 11. Restarting or moving the server

The database holds every character, item and guild. The rest of the live game is saved as snapshots in the same database
(table `runtime_state`) and put back at the next boot: world bosses (a boss killed in its appearance stays gone, a living one comes
back with its health and contributions), boss results, Dead Valley battles, guild war battle scores and operator overrides, coop
bosses, dungeon instances with their timers, death drops on the ground and pickup counts, aggressor marks, the "received in this
area" lists, item cooldowns and the clan chat backlog. The running exp booster pool is written to the character at every checkpoint.
Parties, duels, matching queues, casts and everything else bound to a connection end as on a normal disconnect; monsters and gather
objects spawn fresh, and Dead Valley stat beads on the ground and the bead stat buffs are not kept. Dead Valley season ranking
rewards are recorded per character in the database when mailed, so a season is paid exactly once, even if the server stops while
paying it; a season that ended while the server was down is paid at the next boot.

**A graceful stop** (`docker compose stop`, `docker compose up -d` with a new image, SIGTERM or Ctrl+C) drains the server first:

1. new logins (Front and Gateway) are refused with "server checking", and so are new dungeon, Dead Valley and battlefield entries;
2. everyone online gets the notice `Mistgate:RuntimeState:DrainNotice`;
3. the server waits up to `Mistgate:RuntimeState:DrainGraceSeconds` for players to leave;
4. the runtime state is saved, then every player still online is saved as on a logout and disconnected;
5. the ports close and, in a cluster, the node releases its world leases so another node can take them at once.

The compose files give the container 120 s to stop (`stop_grace_period`). Keep it above the grace period plus about 60 s, or Docker
kills the process before the last save.

**A crash** loses at most `Mistgate:RuntimeState:CheckpointSeconds` of runtime state (the database itself is always current).

**At boot** a snapshot older than `Mistgate:RuntimeState:SnapshotMaxAgeMinutes` is ignored, and every time-based state is checked against
the clock: what ended while the server was down (a boss window, a coop boss's time, a drop's lifetime, an aggressor mark) is not
restored. Bounties on the wanted list are kept in the database: one that ran out while the server was down ends, and its prize goes
back to its registrant, within a minute of the start.

To restart: `docker compose restart server` (or `up -d` after an update, section 6).

Without Docker, a script on the same machine stops the server gracefully through its local stop path: `POST
/admin/api/maintenance/stop` from `127.0.0.1` with the header `X-Mistgate-Stop-Token` set to the content of `admin.stop-token` (written
at boot next to `auth.secret`), then waits for the process to exit (at most `DrainGraceSeconds` + 60 s) before forcing it. This
works whether or not the admin panel is enabled; see [docs/admin-api.md](docs/admin-api.md).

To move to a new machine or instance:

1. stop the old server (`docker compose stop server`) and wait for "drain: ... players saved and disconnected" in its log;
2. back up the database (section 7), `secrets/` and `.env`, and restore them on the new machine (or point the new server at the
   same PostgreSQL);
3. start the new server within `SnapshotMaxAgeMinutes`; it logs "runtime state: N of M states restored".

In a cluster each node keeps its own snapshots, keyed by `Mistgate:Cluster:NodeId`: set the id explicitly, and start the replacement of a
node with the same id. A node started under another id starts without the old node's runtime state (the database is shared as usual).

| Setting | Default | Meaning |
|---|---|---|
| `Mistgate:RuntimeState:SnapshotMaxAgeMinutes` | `30` | Snapshots older than this are ignored at boot |
| `Mistgate:RuntimeState:CheckpointSeconds` | `60` | Seconds between periodic snapshots (what a crash can lose); `0` = only on a graceful stop |
| `Mistgate:RuntimeState:DrainGraceSeconds` | `30` | How long a graceful stop waits for players to leave before it saves and disconnects them |
| `Mistgate:RuntimeState:DrainNotice` | maintenance text | Notice sent to everyone online when the drain begins; empty = none (also editable live in the admin panel) |
| `Mistgate:RuntimeState:RestoredInstanceGraceSeconds` | `600` | How long a restored dungeon instance waits for its members to come back |

## 12. Admin panel

The operator panel (web UI under `/admin`, JSON API under `/admin/api`, [docs/admin-api.md](docs/admin-api.md)) is served by the
HTTP port and is off by default.

1. Set `Mistgate:Admin:Enabled=true` (`Mistgate__Admin__Enabled: "true"`) and start the server.
2. The log shows `admin: no admin account yet; first-run setup token: ...` (or set `Mistgate:Admin:SetupToken` yourself). Use it once
   in the panel's setup page or `POST /admin/api/auth/setup` to create the first owner; then create gamemaster / viewer accounts.
3. Settings changed in the panel are stored in the database and override the configuration files; live ones apply at once on every
   node, the others at the next start ([docs/settings.md](docs/settings.md)). Every action is in the audit log.

The panel answers loopback clients only. To reach it from elsewhere, set `Mistgate:Admin:AllowRemote=true` and put a TLS reverse proxy
(with its own access control) in front of `/admin`. In Docker, requests from the host come from the bridge network, not loopback:
use `AllowRemote` there and publish the panel only through such a proxy. Sign-in is rate limited (`Mistgate:Admin:LoginAttemptsPerMinute`)
and sessions expire after `Mistgate:Admin:SessionHours` without activity.

| Setting | Default | Meaning |
|---|---|---|
| `Mistgate:Admin:Enabled` | `false` | Serve the panel and its API |
| `Mistgate:Admin:AllowRemote` | `false` | Also answer non-loopback clients |
| `Mistgate:Admin:SetupToken` | empty | One-time token for the first owner; empty = generated and logged at boot |
| `Mistgate:Admin:StopTokenPath` | empty | Local stop token file; empty = `admin.stop-token` next to `auth.secret` |
| `Mistgate:Admin:SessionHours` | `12` | Session lifetime without activity |
| `Mistgate:Admin:LoginAttemptsPerMinute` | `5` | Sign-in attempts per client address per minute |

## Database settings reference

| Setting | Default | Meaning |
|---|---|---|
| `Mistgate:DatabaseProvider` | `Sqlite` | `Sqlite` or `Postgres` |
| `Mistgate:ConnectionString` | `Data Source=mistgate.db` | Connection string for the provider. For PostgreSQL: `Host=...;Port=5432;Database=...;Username=...` |
| `Mistgate:DatabasePasswordFile` | (empty) | PostgreSQL only: file with the password (overrides `Password=` in the connection string) |
| `Mistgate:AuthSecretPath` | (empty) | 32-byte ticket secret. Empty means `auth.secret` next to the SQLite file (created on first start), or in the working directory for PostgreSQL |

For developers: each provider has its own migrations. SQLite migrations are in `Mistgate.Persistence/Migrations`, and PostgreSQL migrations in `Mistgate.Persistence.Postgres/Migrations`.
A model change needs a migration in both sets, which `tools/deploy.sh` adds. The test `MigrationsInSyncTests` fails when either set is missing one.

```sh
cd Mistgate.Server && dotnet tool run dotnet-ef migrations add <Name> --project ../Mistgate.Persistence --startup-project .
cd .. && dotnet tool run dotnet-ef migrations add <Name> --project Mistgate.Persistence.Postgres --startup-project Mistgate.Persistence.Postgres
```
