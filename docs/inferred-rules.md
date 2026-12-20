# Inferred rules

Rules the game data uses but does not spell out. Each entry gives the evidence, what the server does, and where.

## Reputation for defeating a bounty target (implemented)

**Data**

- `PK_GRADE.WantedFamePoint`: 0 / 10 / 20 / 30 / 40 for grades 1 (best alignment) to 5 (most chaotic).
- `PK_SYSTEM` is the bounty (wanted list) table: `WantedRegistCost*`, `WantedRewardCost*`, `RewardCommission`,
  `WantedAdTime`, `WantedMailId`, and `FameQuestId` = 20101.
- `FAME_QUEST` 20101 "Defeat users" (category 101 "PK"): play data 3601 x 5. Category 101 also lists 20103
  "Punish a Bounty Target", so bounty hunting is a source of reputation.

**Evidence for the rule**

- Message 1075108, in the bounty hunt message group (1075101-1075119): "You defeated the Bounty Target and earned
  reputation points."
- Every wanted-list entry (`_pk_wanted_info`) carries a reputation-point field (`fram_point`) next to the prize: the
  poster shows how much reputation the target is worth.
- The only per-target value in the data that is reputation is `WantedFamePoint`, and it is keyed by PK grade, the
  target's alignment.
- `PK_SYSTEM.FameQuestId` sits among the bounty columns and names a fame quest: the quest the bounty reputation is
  credited to.
- `GAME_CLIENT_FAME_DATA.add_score` carries a reputation gain for one fame category.

**What the server does**

- The wanted list shows, for each target, the `WantedFamePoint` of the target's current grade.
- The player who kills a target with a live bounty (outside a duel) receives the bounty by mail as before, and also
  `WantedFamePoint` of the victim's grade as reputation on fame quest `PK_SYSTEM.FameQuestId`. The points are stored
  per character and quest (`character_fame_score`) and added to the quest's play-data score in the reputation list.
  The hunter gets `GAME_CLIENT_FAME_DATA` (`add_score` and the quest's category) and message 1075108. A grade worth 0
  points (grade 1) gives nothing and sends no message.
- Code: `WantedRulesRegistry` (`FameQuestId`, `FamePoints`), `PkGradeRule.WantedFamePoints`,
  `WantedBountyService.OnKilledAsync`, `PlayerKillService.WantedAsync`, `FameService`.
- Tests: `Mistgate.Server.Tests/PlayerKill/WantedFameTests.cs`.

**Dependency**

The "Defeat users" quest's own score is play data 3601 x 5. The server does not count play data 3601 yet; once it
does, that score and the bounty reputation add up on the same quest with no further change.

## Level protection from player kills (not implemented: no such rule)

Searched for a rule that keeps low-level characters from being attacked or from attacking:

- `PK_MODE`, `PK_GRADE`, `PK_SYSTEM`, `PK_STEAL`, `PK_SCORE` and every table column whose name mentions PK, PvP,
  protection, newbie, beginner or novice: none carries a character level that gates attacks.
- `SYSTEM_DATA` level columns tied to PK: `PanaltyBuffReqLv` (`PK_GRADE`, 20), `DeathPenalty_Steal_ReqLv` (20),
  `DeathPenalty_GuideMailLv` (20), `REVIVAL_SafetyIncreaseReqLv` (20), `PkMonsterKillLevelValue` (a monster level
  gap). They gate death penalties, not attacks, and are already applied.
- `PacketError` (`info_error.proto`) and `STRING_ERROR`: the PK errors (`PK_*`, 37000000-37000103) cover modes,
  bounties and tracking; none is about level or protection.
- Strings in every language file: no message about a level below which a character cannot attack or be attacked.
  "PK Protection" (buffs 112051, 300101-300103) is the post-death protection of `PK_GRADE.BuffId`, already applied.
- `BUFF`: no newbie / beginner protection buff.
- `CONTENTS_OPEN` / `TOTAL_MENU`: no PK content gated by level.

What the data does show is that low-level play is protected by stage, not by character level: every field stage
below recommended level 20 (`STAGE.StageLevel` 0-16: Peach Blossom Valley, Ginkgo Valley, Bicheon Castle, Bicheon
Castle Backstreet, Blight Bug Cave, ...) has `PkOnOff` = 0, and PvP starts at Bicheon Town (`StageLevel` 20). The
same level 20 recurs in the death-penalty thresholds above. `PvpRulesService` already refuses every player attack on
a stage with `PkOnOff` = 0, and the penalty services apply the level thresholds, so there is nothing further to add
without inventing a rule the data does not hold.
