# Inferred game data

Some features need data the operator's normal data import does not bring in: the import installs the CSV tables
(`GameData/tables`) and the navmeshes (`GameData/navmesh`), while a few per-map data files the tables point at
(`SAFE_AREA_*.json`, `GENDATA_*.json` ...) are not part of it. This page records what the server derives instead from the
tables that are there, the evidence behind it, and what could not be derived. Everything here is derived from the game
tables; nothing is hand-placed.

## World / event boss positions

`Mistgate.Game/Bosses/BossScheduleRegistry.cs`, `Mistgate.Game/Bosses/BossSpotRegistry.cs`

An EVENT_TIMELINE boss row names its stage (`SpawnBossStage`) and a spawn position number (`SpawnBossPosID`). The number
keys into the stage's spawn data file (STAGE.`Gendata` = `GENDATA_<stage>.json`), which is not in the tables. The boss
is placed at, in order:

1. the stage's map marker named after it (WAYPOINT_&lt;stage&gt; type 2, `WayPointName` = the boss's `NameSid`);
2. where the stage's regular spawn data puts that monster;
3. where the tables send the player to that monster **on that stage**:
   - ITEM_GETWAY_INFO rows with `LinkType` 2 (a monster link): `StageId`, `LinkId` = monster, `Location`;
   - QUEST_MISSION (`MissionTarget`, `MissionStageId`, `MissionCoordinate`) and QUEST_REQUEST (`MissionTarget`,
     `RequestStageId`, `RequestCoordinate`);
4. the spot another boss row of the **same map** (STAGE.`GraphicLevel`) with the **same `SpawnBossPosID`** resolved to
   by 1-3 (most common spot);
5. the spot the same boss has on another stage of the same map.

Evidence:

- Step 3: the Leader's Chamber rows of the Magic Square map (e.g. timeline 50100, boss 202001191 on 201300122) have no
  markers, but their item links point at `(-880, 6110, -1670)` on exactly those stages, next to the chamber's entry
  warps (WARP_LOCATION 1101122.. at Y 7700-8730, Z -1660). Transformed Hong Yeom (timeline 1050805100) is the mission
  target of QUEST_MISSION 2127011 and QUEST_REQUEST 4441200 at `(7282, -2156, 2819)` on 110508050, which is also where
  the stage's own monster marker stands.
- Step 4: all Secret Peak floors (201400001-201400012) and the Novice Secret Peak draw the same map (`Secret_02`).
  Every row with position 35 that has a marker stands at `(25349, -21810, 3386)` and every row with position 36 at
  `(-19925, 22570, 3420)`, on every floor; the floors without a marker for their boss get the same spot. The Magic
  Square rows with position 1 all resolve to the Leader's Chamber spot above.
- Step 5: the Novice Secret Peak row 55104 (position 13719) carries Thousand Blood Nefariox, which stands at position 35
  on Secret Peak 1F; the Novice map's own marker with that name stands at the same spot.
- A mission or link only counts on the stage it names: several missions name a boss on a neighbouring stage
  (Krukan's / Utukan's Specter on 11002 / 11001, Krog on 110511020, Talasa on 110511030), which is not where its
  timeline row puts it.

Not derivable (the boss stays unplaced and is logged once): timeline 8001 (monster 109100002, no name, no link, no
mission), 20100 Krukan's Specter on 11001, 20200 Utukan's Specter on 11002, 1051101100 Krog on 110511010, 1051102100
Talasa on 110511020: no table points at these monsters on these stages. Of the 29 rows that had no place, 24 are now
placed.

## PK safe areas

`Mistgate.Game/PlayerKill/SafeAreaRegistry.cs`, used by `PvpRulesService` (hits), `PvpKillService` (kill consequences) and
the duel request / agree handlers.

STAGE.`SafetyArea` names a `SAFE_AREA_<id>.json` file for the stages that have safe areas (465 stages: towns and fields,
labyrinths, valleys, Secret Peak, Clan Match, arenas, ...). Those files are not in the import, and no table holds
their shapes:

- no WAYPOINT type marks a safe zone. Types seen: 1 teleport / area entrance, 2 monster, 3 gathering / mining site,
  4 NPC, 6 boss spawn point, 8 and 13 guild war objectives ("Sanctuary" there is the guild sanctum altar, not a safe
  zone), 9 plunder objectives, 12 labyrinth markers, 14 the Dead Valley Lucky Box spots, 0 two quest areas;
- the navmeshes carry one extra polygon area id (2) spread over whole maps, unrelated to towns;
- AREANAME, MAPUI_*, SECTOR_GRADE_* and STAGE_SECTOR have names, minimap frames and reward grades, no safety flag.

What the tables do give is where a safe zone is: REVIVAL's safety revival ("Resurrect at a safe zone", strings
1070002 / 1070004) sends the player to its `SafetyWarpId01-05` / `ChangeSafetyWarpId01-05` WARP_LOCATION, scattered
over `SafetyWarpRadius`. So a stage with a safe area file gets a round safe area around every safety revival spot that
arrives on it, for example the Snake Pit village spot `(-3868, 8957)` (16 NPC markers within 40 m), the two entry
spots of every Secret Peak floor and the two team bases of the Clan Match. The size is not in the tables: the setting
`SafeAreaRadius` (default 1500 cm) sets it, and an area is never smaller than its revival scatter.

Inside an area (attacker or target standing in it, as in strings 1028045 / 1028046) a player hit on a player is
refused, a death carries no PK consequence (no alignment change, aggression or PK protection), and a duel can neither
be asked for nor accepted (`DUEL_SAFE_STAGE`, strings 1045030 / 1400481). The game itself shows the areas and switches
to Peaceful mode on entering one (string 1028043); the protocol has no enter / leave message, so the server sends none.

Not derivable: safe areas away from the revival spots (most fields revive the player in a town on another stage, so
their own safe areas are unknown), and the real shape and size of each area.

## Guild coop boss spawn position

`Mistgate.Game/Guilds/Coop/CoopBossDefs.cs`

GUILD_COOP_MISSION_GROUP.`PosID` equals the group's `CoopBossId` (4000001-4000010). No table is keyed by those values
(the only other rows holding them are unrelated ids in GACHA, GREAT_BUILDING, ITEM_GETWAY_INFO without a stage,
STRING_* ...): PosID names a point of the stage's spawn data file (`GENDATA_<stage>.json`), which is not in the import.

Each coop stage (10013, 10023, ... 10103) has exactly one WAYPOINT type 6 marker, named "[Spawn Point] <the group's
boss>" (strings 404011-404020 against the bosses' 404001-404010), and it stands exactly at the Location of the group's
`WayPoint` marker (type 12, sub-type 22, named after the boss), whose `WarpCoordinate` is the player's arrival spot a
few metres away. The boss therefore appears on that spawn point marker (the nearest type 6 marker to the group
marker), and the summon object keeps standing on the group marker; both are the same place on every current stage.

## Dead Valley Lucky Boxes and Cintamani Stones

`Mistgate.Game/DeadValley/DeadValleyWaveRulesRegistry.cs`

WAYPOINT_201600010 has 75 type 14 markers named 3706103 "Lucky Box", in five groups of fifteen around the centre of the
valley (about 46 m from the Sura Ghastly Soul markers). Strings 1290288 ("Lucky Boxes will appear soon") and 1290153
("Lucky Boxes have appeared. Obtain the rewards.") exist, as do the per-grade Cintamani Stone notices 1290149-1290152.

Searched for the Lucky Box itself and found nothing:

- no OBJECT, MONSTER or ITEM row is named "Lucky Box" in the valley sense (the only "Lucky Box" names are inventory
  items such as "[R] Noirsoul Herb Lucky Box");
- DEAD_VALLEY_SCORE lists every monster of the valley (Yaksha / Sura / Devilish Souls, Cintamani Stones 1440001-1440004,
  1440005-1440007, HP / MP orbs 1460001-1460002) and no box; DROP_REWARD_OBJECT_GROUP / DROP_REWARD_BOX_* hold the boss
  reward boxes of the open world only;
- DEAD_VALLEY_PROGRESS has the three monster moments (660 / 450 / 210 s left) and the two Great Lightning Circle moments
  (480 / 240 s) and no box moment; DEAD_VALLEY_SETTING has no box column; no table references strings 1290288 /
  1290153 / 1290149-1290152; ICON 910116 (`Mini_DeadValley_TreasureChest`) is referenced by no table.

The Cintamani Stones have no markers of their own and are box-shaped monsters (MONSTER_RESOURCE 503822-503852 =
`ObjMon_Bless_Box_02`-`_05`) that reward the player who breaks them (stat beads). The server therefore keeps them on the
Lucky Box spots, standing from the start and replaced after `DeadValleyStoneRespawnSeconds`, picked by
`DeadValleyStoneMix`; both settings stay marked as server-side, unknown.

Not derivable: a separate Lucky Box entity, its rewards, when it appears and when the two Lucky Box notices are sent.
