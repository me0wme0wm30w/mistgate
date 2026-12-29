# GameData

The server reads the game's static data live from the client, so it always matches the client version it serves.
These folders are not in the repository; populate them from the client before running the server
([docs/setup.md](../../docs/setup.md), section 3).

| Folder | Contents | Source |
|---|---|---|
| `tables/` | `*.csv` data tables (items, quests, monsters, stages, strings...) | exported from the client's DataTables |
| `navmesh/` | `NAVIMESH_*.bin` per stage (monster pathing, ground height) | extracted from the client's navigation data |

`login_sequence.json` is server-owned and versioned.

The server also reads the client→server packet cipher key from `tables/STRING_BUILTIN.csv` at startup, so that table
must be present for the stock client to connect.

In Docker the folders are mounted from the host (see `docker-compose.yml`).

With the client data updater enabled (`Mistgate:Updater`, DEPLOY.md section 10), the server keeps `tables/` and `navmesh/` in
step with the live game. It records what is installed in `update-state.json` and works in `.update/`; neither is versioned.
