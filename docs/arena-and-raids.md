# Arena and Competitive Raids

Two team contests played by one party split into two teams, each match in a private instance of its own
(`Mistgate.Game/Arena`, `Mistgate.Game/CompetitiveRaids`). Both are party contents of the Domination server: the party finder
lists them by stage type, the party's slots form the two teams, and the leader starts the match.

## What the game data defines

| Content | Tables | Packets |
|---|---|---|
| Arena | `BATTLE_FIELD_INFO` (fields), `INSTANCE_DUNGEON_SETTING` (phase timers), `DUNGEON_TICKET` 10 (entries), `PLAYDATA` 6001-6003 | `CLIENT_SERVER_CHANGE_BATTLE_TEAM` / `TARGET_CHANGE_BATTLE_TEAM`, `CLIENT_GAME_PARTY_INSTANCE_DUNGEON_ENTER`, `GAME_CLIENT_NTF_BATTLE_USER_ALIVE_COUNT`, `GAME_CLIENT_NTF_BATTLE_FIELD_ROUND_RESULT`, `GAME_CLIENT_START_TIMER` |
| Competitive Raid | `COMPETE_DUNGEON_INFO` (raids, schedule, rewards, entry spots), `INSTANCE_DUNGEON_SETTING`, `DUNGEON_TICKET` 11, `DROP_ITEM`, `DROP_REWARD_BOX_*`, `MONSTER_AI`, `PLAYDATA` 12401-12406 | `CLIENT_GAME_PARTY_INSTANCE_DUNGEON_ENTER`, `GAME_CLIENT_NTF_COMPETE_DUNGEON_CLEAR` / `_FAIL`, `GAME_CLIENT_NTF_COMPETE_FEVER_FINISH`, `CLIENT_GAME_REQ_COMPETE_RESULT_INFO`, `CLIENT_GAME_COMPETE_DUNGEON_OUT_WAIT` |

There is no rating, tier, matchmaking, ranking category or season for either content in the tables or the protocol:
`RANKING_CATEGORY` has no Arena or Competitive Raid category, `SEASON_SCHEDULER` only schedules the Valley of Life and
Death, and no packet carries an Arena rating, rank or season. The opponents are the other team of the same party,
gathered by the players through the party finder, not a matchmaker. The messages about a "Solo Battle Arena", an
"Arena Shop" and arena ranking rewards (mail strings 10001-11004, `ARENAPVP*` message range) belong to a mode that has
no table, packet or menu in the game data; it is not part of the game and is not implemented. Neither content has a
per-match reward column besides the Competitive Raid's own; the Arena gives none.

What the server keeps for each character instead is a record (`ContentKinds.Arena`, `ContentKinds.CompeteRaid`):
results counted and the latest 30 matches / raids, readable through `ArenaRecordService.TotalsAsync` / `HistoryAsync`
and the content-progress rows.

## Parties and teams

- An Arena party (`party_stage_type` 32, BattleField) holds 10 members ("5 vs 5", `BATTLE_FIELD_INFO.RecommendedPerson`),
  a Competitive Raid party (stage type 150, the `COMPETE_DUNGEON_INFO` stages' `STAGE.StageType`) 30 ("15 VS 15",
  `PositionLocationA1..15` / `B1..15`). Other parties keep 5 (`PartyCapacity`).
- The first half of the slots is team 1 (Team A), the second half team 2 (Team B). A member moves to the other team
  with `CLIENT_SERVER_CHANGE_BATTLE_TEAM`; the leader swaps two slots with `CLIENT_SERVER_TARGET_CHANGE_BATTLE_TEAM`.
- While its match runs the party is closed (`PARTY_ENTER_FAIL_START_DUNGEON`, "The Arena match has already begun") and
  its teams are fixed (`PARTY_CHANGE_TEAM_FAIL_BATTLE_START`).

## Starting a match

The leader sends `CLIENT_GAME_PARTY_INSTANCE_DUNGEON_ENTER` (or `CLIENT_WORLD_INSTANCE_DUNGEON_ENTER`) with the id of
the Arena field (`BattleFieldId`) or of the raid (`DungeonId`); the ids do not overlap with `INSTANCE_DUNGEON_INFO`.
Every online member must meet the requirements or nobody goes (the messages name a single member: "Insufficient Power
Score to enter the Arena", "The target character does not have enough Competitive Raid entries"):

| Check | Arena | Competitive Raid | Error |
|---|---|---|---|
| leader of a party of the right type, not playing | yes | yes | `PARTY_NOT_PARTY_LEADER`, `PARTY_ENTER_FAIL_NOT_BATTLE_FIELD`, `PARTY_WRONG_STAGE_TYPE`, `PARTY_ENTER_FAIL_START_DUNGEON` |
| schedule open | - | `ScheduleLoopWeek` / `ScheduleLoopStart` / `ScheduleActiveDay` | `PARTY_NOT_OPEN_DUNGEON_TIME` |
| level | `EnterLevel` 80 | `EnterLevel` 120 | `PARTY_NOT_ENOUGH_LEVEL` |
| Power Score | `ConditionReqCombatPoint` 100,000 | 20,000 | `PARTY_NOT_ENOUGH_COMBAT_POINT` |
| not inside another instance | yes | yes | `PARTY_FAIL_DUNGEON_ENTER` |
| entries | 1 of `DUNGEON_TICKET` 10 (10 a day) | 1 of `DUNGEON_TICKET` 11 (1 a day, rechargeable) | `PARTY_FAIL_DUNGEON_ENTER_NOT_ENOUGH_COST` |
| players | a member on each team | `MinPerson` (20) and a member on each team | `PARTY_ENTER_FAIL_NOT_ENOUGH_MEMBER_COUNT` |

Offline members stay out. Each member pays its entry (a ticket, or the ticket item when it has no ticket left), is
assigned to the new instance and warped to its spot: the Arena team's waiting spot (`TeamLocation1/2`), the raid
team's n-th entry spot (`PositionLocationA/Bn`, in slot order).

## Arena match

Phases, from the stage's `INSTANCE_DUNGEON_SETTING` (all four fields share 30 s / 300 s / 30 s):

1. **Wait** (`Timer1Time`, "Wait Time", `START_TIMER` index 1): everyone on its team's waiting spot, no PvP.
2. **Fight** (`Timer2Time`, "Combat Time", index 2): everyone moved to its team's start spot (`StartTeamLocation1/2`).
   Only standing fighters of opposite teams can hit each other; hits cost no alignment; the PK mode is forced to
   Match (`PK_NOT_CHANGE_PK_MODE` on a change: `BATTLE_PARTY_ERROR_PK_MODE_NOT_CHANGE` has no entry in the error
   table).
3. A fighter who falls stays down for the round: its revival request and a teammate's rebirth of it are
   refused (`COMMON_TRY_AGAIN_IN_A_FEW_MINUTES`, "Cannot be used right now");
   its killer's defeat count grows. `GAME_CLIENT_NTF_BATTLE_USER_ALIVE_COUNT` follows every change.
4. The round ends when a team has nobody standing, or when the combat time is over. A fighter who left the match or is
   not inside does not stand. `GAME_CLIENT_NTF_BATTLE_FIELD_ROUND_RESULT` gives the round winner (0 = drawn), the round
   wins of both teams and every fighter's defeats.
5. **Rounds**: `BattleTime` is a whole number of rounds (wait + fight): 330 s = Single Match (1 round), 990 s = Best of
   3. A team with a majority of the rounds (1 of 1, 2 of 3) takes the match; after the last round the team with more
   round wins does, equal wins are a draw. Between rounds the next round's wait is the break ("The next battle will
   automatically continue after {1} sec"): everyone is back on its feet with full HP on its waiting spot.
6. **Closing** (`Timer4Time`, index 4, "You will automatically move to your previous location after {1} sec"): the
   instance sends everyone back when it is over.

Result: a fighter who left lost. The record counts wins, losses and draws; the fighters who played to the end count
6003 (matches played to the end) and 6001 (win) or 6002 (loss).

## Competitive Raid

Durcas Subjugation (110010, "Clash Type") and the Magic Square Suppression Operation (110020, "Tactical Type"); the two
open in turn, one week each (`ScheduleLoopWeek` 2, `ScheduleActiveDay` 7, starts 2025-09-08 / 2025-09-01), on the
content clock (`ContentClockUtcOffsetHours`).

1. **Wait** (`Timer1Time` 20 s, "Wait Time", index 1): no PvP.
2. **Fight** (`Timer2Time` 600 s, "Time Left", index 2): the boss appears. Raiders of opposite teams fight each other
   (Match PK mode, no alignment cost; `COMPETE_DUNGEON_ERROR_PK_MODE_NOT_CHANGE` on a change); a defeated enemy counts
   as a PvP defeat for the killer. The fallen revive as usual (the stage's `REVIVAL` row has one spot per team).
3. **Victory condition: Last Hit.** The team of the raider who lands the last hit on the boss wins. Everyone gets
   `GAME_CLIENT_NTF_COMPETE_DUNGEON_CLEAR {is_win}`, the boss drops the raid's reward boxes, the rewards are granted.
4. **Reward time** (`Timer3Time` 300 s, "Reward Time", index 3): the boxes can be opened (ordinary gathering; PvP
   still on). At its end `GAME_CLIENT_NTF_COMPETE_FEVER_FINISH` carries each raider's result.
5. Time over before the boss falls: nobody wins, the boss leaves, everyone gets the defeat rewards and
   `GAME_CLIENT_NTF_COMPETE_DUNGEON_FAIL` with its result.
6. **Closing** (`Timer4Time` 300 s, index 4): "Leave Raid" (`CLIENT_GAME_COMPETE_DUNGEON_OUT_WAIT`) leaves at once;
   the instance sends everyone back when it is over.

Rewards (raiders inside at the result; a raider who left gets and counts nothing): `RewardExp` and `RewardCost01/02`
for everyone, one roll of each `WinDropID01/02` for the winning team, `LoseDropID01/02` for the other team (both teams
when nobody won). The result (`_compete_result_common_info`, also answered to `CLIENT_GAME_REQ_COMPETE_RESULT_INFO`)
lists the common rewards, the raider's own PvP defeats and win, the MVP, and every rewarded raider with its PvP
defeats and drops, most defeats first. The record counts raids won and played per raid; the play-data counters count
12401 / 12402 (any raid played / won) and 12403-12406 (Durcas / Magic Square played / won).

## Inferred rules

Rules the data implies without spelling out; the code says where each applies.

- **Arena rounds are fought to the last one standing** (no revival inside a round). Evidence: the round result and the
  "alive count" packets count standing fighters per team, the UI strings speak of rounds ("(Match {1})", "Wins: {1}
  Losses: {2}", "The next battle will automatically continue after {1} sec"), and `BattleTime` is exactly 1 or 3
  times the wait plus the fight.
- **Time over in an Arena round**: the team with more fighters standing takes it; equal counts draw the round, and a
  match whose round wins are equal after the last round is a draw. The data has no tiebreak column; this is the closest
  rule the alive count supports.
- **Waiting spot and start spot**: `TeamLocation1/2` lie on raised platforms behind the arena floor (Z 300 against 92)
  and `StartTeamLocation1/2` on the floor; the server places the teams on the former for the wait and on the latter
  when the fight begins.
- **Every round starts at full HP**: the fallen are revived and the standing healed at each round's wait, as the round
  result screen leads straight into the next battle.
- **The Competitive Raid boss** has no column in `COMPETE_DUNGEON_INFO`. It is the monster whose `MONSTER_AI`
  drop-reward-box action names the raid's `DROP_REWARD_BOX_TYPE_PIE` group (keyed by the raid's `DungeonId`): Durcas
  (610100501, "Durcas, the Avatar of Destruction") for 110010 and Adon (610211501) for 110020. It appears at the centre
  of the group's `DROP_REWARD_BOX_POSITION` spots, where its boxes fall. The stages have no spawn data in the client
  tables, so the raid's other monsters (the Magic Square chambers' trash) are not placed.
- **A boss killed without a raider's last hit** (a damage-over-time effect whose owner is gone) goes to the team that
  dealt it more damage.
- **MVP**: the member of the winning team (of everyone when nobody won) with the most PvP defeats, then the most damage
  to the boss. The result screen shows "MVP" next to the "PvP Defeats" column.
- **Rewards by result**: `RewardExp` and `RewardCost01/02` are single columns, so they go to every raider; only the
  drops are split by `Win*` / `Lose*`. A raid nobody won rewards everyone as a defeat ("[Defeat] Your team failed to
  complete ...").
- **PvP during the reward time** stays on: the boxes are open to both teams.
- **Box opening costs** (`box_cost_info`) and the items found in boxes (`box_reward_info`) have no table; the result
  leaves them empty and boxes are opened by the ordinary gathering.

## Kills inside a team fight

A kill between the fighters of a team fight is no player kill. The rule is the one that already keeps such kills free
of alignment consequences (`PvpArenaRegistry`): duels, Dead Valley, guild war battlefields during their battle, Arena
matches and Competitive Raids. Such a kill pays no wanted bounty, writes no PK history, adds nothing to the daily kill /
death counts and counts on none of the player-kill play-data counters (players killed, sinners / bounties killed,
deaths to a player); otherwise a wanted player could hand his own bounty to a friend on the other team. The contest's
own scoring keeps counting it (Dead Valley points, Arena defeats, Competitive Raid PvP defeats). The data gives these
stages no player-kill rule of their own: they all allow PvP outright (`PkOnOff` 1, `PKGuardOff` 1) and carry no
alignment (`PKtendency` 0) and no PK penalty (`PkPenalty`, `PkDeathPanalty`, `PkSteal` 0), so they are treated alike.

## Parties changing type

A party whose match runs keeps its settings (`COMMON_TRY_AGAIN_IN_A_FEW_MINUTES`), and no party may switch to a stage
type that holds fewer members than it has (`PARTY_WRONG_STAGE_TYPE`, "You cannot use the Raid Party content here").
Ordinary dungeons also admit at most their `INSTANCE_DUNGEON_INFO.RecommendedPerson` (5 solo, 15 party and raid): the
caller first, then the members in slot order.

## Restart

Both contests are runtime snapshots (`arena.matches`, `competeraid.raids`, restored after the instances they run in):
a match comes back with its round, phase clock, round wins and fighters; a raid with its phase clock, result and
raiders (a boss still to be fought appears again).
