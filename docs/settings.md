# Server settings

Every setting of the server falls into one of three classes:

| Class | Where it lives | When it applies |
|---|---|---|
| **Boot** | `appsettings.json`, `appsettings.local.json` (not versioned) or environment variables `Mistgate__<Key>` | At start; a change needs a restart |
| **Game** | Defaults in the configuration files; operator values stored in the database from the admin panel (`/admin`, API `PUT /admin/api/settings/{key}`) | Live where marked, otherwise at the next start |
| **Developer** | Section `Mistgate:Developer`, also editable from the admin panel (owners) | Same as game settings; all off by default |

Game and developer settings are *overrides*: the configuration files keep providing a value (the "file value"), the admin panel
stores the operator's value on top of it, and resetting a setting in the panel returns to the file value. The default of every
game setting is the official game behaviour; where the official value is server-side and not published, the table says so and the
best-known value is kept.

In a cluster the stored values are shared through the database: a change made on one node is applied by every node at once
(live settings) or at its next start (restart settings).

## Game settings

"Live" settings apply to the next action that reads them (the next kill, the next chat line, the next login...). "Restart"
settings are stored at once and take effect at the next start; the panel shows them as pending until then.

| Key | Group | Default | Range | Applies | Meaning | Official |
|---|---|---|---|---|---|---|
| `ExpRatePercent` | Rates | `100` | 0-100000 % | Live | Monster kill EXP in percent of the official amount (before party split, hunt EXP stat, level-gap penalty, boosters) | official = 100 |
| `DropRatePercent` | Rates | `100` | 0-100000 % | Live | Chance of each monster item drop slot in percent of the table chance | official = 100 |
| `MoneyDropRatePercent` | Rates | `100` | 0-100000 % | Live | Currency amounts dropped by monsters in percent of the table amount | official = 100 |
| `LevelCap` | Progression | `0` | 0-1000 | Live | Highest character level; `0` = the class maximum of the tables | the official cap is raised by the operator over time |
| `MailOnFullBag` | Progression | `true` | on/off | Live | Rewards that do not fit in a full bag are sent by mail instead of growing the bag | official |
| `DailyResetHourUtc` | Daily reset and clock | `0` | 0-23 | Restart | Hour (UTC) of the daily reset; the weekly reset is at the same hour on the table's settlement weekday | official servers reset at their region's local time; `0` keeps the reset aligned with the UTC day checks of the content |
| `ContentClockUtcOffsetHours` | Daily reset and clock | `0` | -12-14 | Restart | UTC offset of the clock the schedules (bosses, guild wars, expedition, Domination) are written in | official servers use their region's local time |
| `BuffAlignRounding` | Daily reset and clock | `Before` | Before/After | Live | Mission Tag buffs end at the daily reset before or after their nominal end | server-side, unknown |
| `PartyShareRange` | Combat and PvP | `0` | 0-100000 cm | Live | Distance within which party members share a kill's EXP and loot; `0` = in view | server-side, unknown |
| `PkAggressorSeconds` | Combat and PvP | `60` | 1-86400 s | Live | How long an attacker of an innocent player stays marked as aggressor | server-side, unknown |
| `SafeAreaRadius` | Combat and PvP | `1500` | 0-100000 cm | Live | Radius of the safe areas (no PvP) around the safety revival spots of stages that have safe areas; `0` = none (see docs/inferred-data.md) | server-side map data, inferred |
| `DuelSeconds` | Combat and PvP | `180` | 10-3600 s | Live (next duel) | How long a duel lasts before it ends without a winner | official = 180 (3 minutes) |
| `CombatConstantOverrides` | Combat and PvP | empty | map | Live | Combat constants by SYSTEM_DATA column name; empty = the table values | official = empty |
| `BossDropRanks` | Bosses | `1` | 0-1000 | Live | How many top contribution ranks (a party counts once) each roll the world boss drop | server-side, unknown |
| `BossContributionListSize` | Bosses | `50` | 1-1000 | Live | How many contribution ranks the boss ranking lists | server-side, unknown |
| `BossResultMinutes` | Bosses | `10` | 0-1440 min | Live | How long the final ranking of a killed boss stays viewable | server-side, unknown |
| `GuildCoopBossMinutes` | Bosses | `30` | 1-1440 min | Live | How long a summoned clan boss stays when it is not killed | server-side, unknown |
| `DeadValleyStoneMix` | Dead Valley | `1440001:50, 1440002:30, 1440003:15, 1440004:5` | MONSTER id: weight | Live | Which Cintamani Stone stands on a Dead Valley stone spot ([UC] / [R] / [E] / [L]), re-rolled every time one appears | server-side, unknown |
| `DeadValleyStoneRespawnSeconds` | Dead Valley | `60` | 1-3600 s | Live | Seconds after a Cintamani Stone is destroyed until a new one stands on its spot | server-side, unknown |
| `GuildTournamentMinGuilds` | Guild wars | `0` | 0-1000 | Live | Clans needed for a tournament / sabuk cycle; `0` = the table minimum | official = 0 |
| `GuildWarSealedSites` | Guild wars | empty | `Kind:siteId` list | Live | Strong points, dark altars and plunders that do not take place | official = empty |
| `SiegeCaptureLocation` | Guild wars | main-hall courtyard | `(X=..,Y=..,Z=..)` | Live (next siege) | Where the siege capture point stands | server-side spawn data, best-known spot |
| `SiegeCountAuctionExtension` | Guild wars | `true` | on/off | Restart | The siege calendar counts the auction extension window (battle Sunday 22:00) | inferred from the tables |
| `SiegeReadyMinutes` | Guild wars | `10` | 0-1440 min | Restart | Length of the siege ready phase | inferred |
| `SabukResultHoldSeconds` | Guild wars | `86400` | 0-604800 s | Restart | How long the sabuk result is shown before the site goes idle | server-side, unknown |
| `TournamentResultHoldSeconds` | Guild wars | `86400` | 0-604800 s | Restart | How long the tournament final result is shown | server-side, unknown |
| `ConquerRounds` | World travel | empty | `HH:mm-HH:mm` list | Live | Domination server opening rounds (content clock); empty = open all day | server-side, unknown |
| `ExpeditionAnyWorldOfRegion` | World travel | `true` | on/off | Live | Expeditions may target every other open world of the region | official pairing is per season and server-side |
| `GuestLoginAllowed` | Access and maintenance | `true` | on/off | Live | Offer the client's guest login | operator choice |
| `ContentLocks` | Access and maintenance | empty | `type:value` list | Live (players see it at their next login) | Contents greyed out in the client | official = empty |
| `RuntimeState.DrainNotice` | Access and maintenance | maintenance text | text | Live | Notice shown to everyone online when a graceful stop begins; empty = none | operator text |

The same metadata (label, description, kind, range, unit, live / restart, official note) is served by `GET /admin/api/settings`.

## Developer settings (`Mistgate:Developer`)

Test and debugging switches. None of them is official behaviour; all are off by default.

| Key | Default | Applies | Meaning |
|---|---|---|---|
| `Developer.GamemasterCommands` | `false` | Live | GM slash commands in chat (/money, /mail, /level, /war ...) |
| `Developer.ExpeditionAlwaysOpen` | `false` | Live | The expedition is open all day instead of its table window |
| `Developer.GuildWarForceStart` | empty | Restart | Guild war runs opened when the war clock starts (`Kind[:site[:round[:battleMinutes[:readyMinutes]]]]`); at run time use the admin API (`/admin/api/guild-wars`) or `/war` |
| `Developer.MonsterDamageFloor` | `false` | Live | Monsters die in a few hits whatever the gear |
| `Developer.DebugRoutes` | `false` | Restart | Map the `/debug/*` HTTP routes (navmesh probe); they answer anyone who reaches the HTTP port |

## Boot settings

These stay in the configuration files / environment and need a restart.

| Key | Default | Meaning |
|---|---|---|
| `PublicHost` | `127.0.0.1` | Address handed to clients |
| `HttpPort` / `FrontPort` / `GatewayPort` | `8080` / `7000` / `7100` | Listening ports |
| `DatabaseProvider` | `Sqlite` | `Sqlite` or `Postgres` |
| `ConnectionString` | `Data Source=mistgate.db` | EF Core connection string |
| `DatabasePasswordFile` | empty | PostgreSQL password file (Docker secret) |
| `AuthSecretPath` | empty | Ticket signing secret; empty = `auth.secret` next to the database |
| `Worlds` | empty | Worlds of this process (see `WorldSettings`); empty = world 1 "Private" in the first region |
| `ConquerWorldId` / `ConquerWorldName` | `900` / `Domination` | The Domination server |
| `CrossServerStages` | empty | Extra stages shared by all worlds |
| `Regions` / `StatusRegions` | region lists | Region keys of the version check |
| `ClientVersions`, `UseOverrideSetting`, `ServiceLogin` | | Bootstrap document |
| `BootstrapFieldPrefix` | empty | Prefix of the service field names in the bootstrap document; must match what your client expects (required) |
| `PatchRootUrl`, `PatchSubPath` | empty | Content CDN announced to clients |
| `Cluster:*` | single node | Horizontal scaling (DEPLOY.md section 9) |
| `Updater:*` | off | Client data updater (DEPLOY.md section 10) |
| `RuntimeState:SnapshotMaxAgeMinutes`, `CheckpointSeconds`, `DrainGraceSeconds`, `RestoredInstanceGraceSeconds` | `30`, `60`, `30`, `600` | Restarts without loss (DEPLOY.md section 11) |
| `Admin:Enabled` | `false` | Serve the admin panel and API |
| `Admin:AllowRemote` | `false` | Accept admin requests from non-loopback addresses |
| `Admin:SetupToken` | empty | One-time token for the first owner; empty = generated and logged at boot |
| `Admin:StopTokenPath` | empty | Local stop token file; empty = `admin.stop-token` next to `auth.secret` |
| `Admin:SessionHours` | `12` | Admin session lifetime without activity |
| `Admin:LoginAttemptsPerMinute` | `5` | Sign-in attempts per client address per minute |

Per world (`Worlds:N:*`): `Id`, `Name`, `Region`, `RegionId`, `Open`, `Recommend`, `New`, `CharacterCreate`, `TransferTarget`,
`NonPlayerKill`, `Host`, `Port`.

## Removed

| Key | Why |
|---|---|
| `WorldName`, `WorldId` | Duplicated `Worlds`: the single-world fallback is now built in (world 1 "Private"); configure worlds with `Worlds` |
| `ServerGroupId` | Only used as the region of the single-world fallback and of worlds without a region; the first entry of `Regions` takes its place |

Moved: `GamemasterCommands`, `ExpeditionAlwaysOpen`, `GuildWarForceStart` and `MonsterDamageFloor` are now under
`Mistgate:Developer` (environment: `Mistgate__Developer__GamemasterCommands`).
