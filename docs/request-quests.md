# Request quests

Request quests ("Requests") are one-time side quests given by NPCs of each region. Every row of `QUEST_REQUEST` is one
request, keyed by `RequestId`. The server implements them in `Mistgate.Game/Quests/Requests`.

## Lifecycle

| Step | Client packet | Server answer |
|---|---|---|
| A request becomes known | - | `GAME_CLIENT_ADD_QUEST_REQUEST {index, state 0, seq}` during play; listed in the quest list at login |
| Accept at its client NPC | `CLIENT_GAME_ACCEPT_SUBQUEST {index, quest_type}` | `GAME_CLIENT_ADD_QUEST_REQUEST {index, state 1, seq}`; a request already in progress is abandoned first (`GAME_CLIENT_CANCEL_SUBQUEST`) |
| Progress | (kills, gathers, positions...) | `GAME_CLIENT_CHANGE_QUEST_COUNTER`, then `GAME_CLIENT_COMPLETE_QUEST` (quest type 6) when the objective is done |
| Hand in | `CLIENT_GAME_COMPLETE_QUEST` or `CLIENT_GAME_COMMIT_SUBQUEST` | `GAME_CLIENT_ENDQUEST_REQUEST` with the rewards (result `QUESTDAILY_NOT_CLEAR`, "You have not completed it yet.", when the objective is not done) |
| Abandon | `CLIENT_GAME_CANCEL_SUBQUEST {index}` | `GAME_CLIENT_CANCEL_SUBQUEST`; the request stays known and can be accepted again |
| Instant completion | `CLIENT_GAME_IMMEDIATELY_COMPLETE_QUEST {index}` | `GAME_CLIENT_IMMEDIATELY_COMPLETE_QUEST` (items used, today's count), then `GAME_CLIENT_ENDQUEST_REQUEST` |
| Quest list | `CLIENT_GAME_CHARACTER_SUB_QUEST` | `request_quest_infos` (known and taken requests with their state), `end_reqquest_indexs` (finished), the open ones in `active_questinfos`, and today's instant completions in `immediately_complete_infos` |

States on the wire: 0 known (not accepted), 1 in progress, 2 objective done (waiting for the hand-in), 3 finished.

- **Mission and rewards.** A request has one mission (`MissionType`, `MissionTarget`, `Parameter1`, counted on
  `RequestStageId` / `RequestCoordinate`), progressed by the same objectives as every quest. The rewards are `RewardEXP`,
  `RewardGOLD`, `RewardGoodsType` / `RewardGoodsCount` and the per-class items `RewardItemId01/02` (one id per class, in
  class id order) with their counts.
- **One at a time.** Only one request can be in progress; accepting another abandons it. A request whose objective is
  done is no longer in progress: it waits for its reward ("Claim the request reward.") and is kept when another request
  is accepted, so a finished objective never loses its reward.
- **Hand-in needs the objective done.** Whatever turn-in packet is sent (quest end, quest complete, side-quest commit),
  a request, mission, side quest or Mystery quest is handed in only once its objective is done; only the instant
  completion finishes an unfinished one. Main story quests are completed on the client's turn-in, as their rows are
  driven by the client.
- **One time.** A finished request is done for good: the table has no repeat, refresh or reset column, so there is no
  daily request board, reroll cost or daily request limit.
- **Instant completion.** See "Instant completion" below; requests and missions share it.
- **Login repair.** A request whose objective is done is not handed in automatically at login: it waits for the player.

## Instant completion (missions and requests)

`CLIENT_GAME_IMMEDIATELY_COMPLETE_QUEST {index}` completes a taken mission (`QUEST_MISSION`) or request whose row has
`IsImmediatelyComplete` = 1. It costs `ImmediatelyCompleteCount` items of `ITEM.UseId` `ImmediatelyCompleteCostId`
(cost type 2, the "[R] Proxy Order", the only cost the tables use). Each quest type has its own daily limit:
`SYSTEM_DATA.MissionImmediatelyCompleteCount` (10) for missions, `RequestImmediatelyCompleteCount` (10) for requests,
counted since the server's last daily reset. The quest list (`immediately_complete_infos`) carries today's count for
both quest types (2 and 6).

The reply `GAME_CLIENT_IMMEDIATELY_COMPLETE_QUEST` carries the stacks used and today's count; the quest then ends with
its rewards like a hand-in (`GAME_CLIENT_ENDQUEST_REQUEST` for a request, `GAME_CLIENT_COMMIT_SUBQUEST` for a mission).
A refusal changes nothing and names its reason:

| Reason | Result |
|---|---|
| The quest has no instant completion (main story, Mystery, side quests, rows without the flag) | `COMMON_CAN_NOT_USE_CONTENTS` ("Unavailable contents.") |
| The quest is not taken | `WARP_NOT_DOING_QUEST` ("The quest is not in progress.") |
| The quest is already finished | `ALREADY_COMPLETE_MISSIONQUEST` |
| The daily limit is reached | `QUESTDAILY_ALL_CLEAR_REPEAT_COUNT` ("... reached the daily repeat count limit.") |
| Not enough Proxy Orders | `ITEM_NOT_ENOUGH_COUNT` ("Not enough items.") |

The protocol has no error dedicated to instant completion; these are the closest messages the client shows as a notice.
Result 1 and the other codes the client treats as critical errors (it exits the game) are never used for a refusal.

## Open conditions

`RequestOpenCondition` / `RequestOpenConditionValue` (the same values as `QUESTOPEN_CONDITION`):

| Value | Condition |
|---:|---|
| 1 | character level at least the value |
| 3 | main story quest (QuestId) finished |
| 4 | mission (MissionId) finished |
| 5 | the player is in the stage (STAGE id) |
| 6 | Mystery step finished: RelationId + RelationQuestStep |
| 9 | request finished: RequestId + RequestIndex |
| 91 | the item of that `ITEM.UseId` read (used) |
| 92 | the world object (OBJECT id) gathered |
| 93 | the monster (MONSTER id) killed |

A request that became known stays known (stored per character), so a stage, item, gather or kill condition does not
need to hold again. The conditions are checked when the quest list is loaded and after a quest or Mystery step is
finished, a level is gained, a stage is entered, or one of the items, objects or monsters a request waits for is used,
gathered or killed.

## Play-data counters

A finished request counts on:

- the per-region counters (PLAYDATA type 74, condition 45, value = `RequestGetStageId`, the stage it was accepted in):
  44501-44554;
- the counters naming one request (type 44, condition 56, values quest type 6 and the RequestId): 44000-44012;
- the fame counter 4403 ("Request Complete").

## Mystery quests

A Mystery quest whose first step has open condition 2 (`OpenConditionId` = RequestId + RequestIndex) can be taken once
that request is finished.

## Inferences

These points are not stated by a table column and were inferred:

- **Quest type 6.** The quest type of a request on the wire and in the play-data keys is 6: the "designated quest
  complete" counters 44000-44012 name request ids together with quest type 6.
- **Counter 4403.** Its row counts quests of type 3, its achievement text speaks of repeatable missions, but the fame
  quest that reads it is "Request Complete". No quest of type 3 exists on this server, so each finished request counts
  on 4403 directly.
- **RequestId + RequestIndex.** Other rows name a request by RequestId + RequestIndex (every value of open conditions 9
  and Mystery condition 2 is a RequestId plus 1, and `RequestIndex` is always 1). The protocol pairs the request index
  with a `seq`, sent as the RequestIndex.
- **One request at a time.** The in-game guide says "Unlike missions, you can carry out only one request at a time", the
  accept dialogue says "When changing requests, the existing one will automatically be abandoned", and no table row
  raises the "Number of requests simultaneously in progress" stat (STATUS 158).
- **Known state 0.** A known request that was not accepted is sent with state 0 (no quest state yet).
- **A done request is not abandoned.** The accept prompt speaks of abandoning the request "in progress"; a request
  waiting for its reward is kept rather than refused, so a new request can still be taken.
- **Hand-in packets.** The quest-complete packet carries the quest type and is answered per type (main story, Mystery,
  request); the side-quest commit is accepted as well.
- **Instant completion needs the quest taken.** The Proxy Order completes a mission or request in progress; the
  daily limits count uses since the last daily reset. The refusal codes are the closest existing messages.
- **The request's own open condition.** `QUESTOPEN_CONDITION` lists the same conditions; for two requests it names the
  next Mystery step instead, and the request's own row is used.
- **Item condition 91.** The two items it names are "[Request]" books whose description says reading them reveals
  information; using one makes the request known and consumes the book.

## Not done

- `ServerType` (1 normal, 2 Domination server, 4 world-layer stages) is not checked: those requests are accepted in
  stages of that server kind anyway.
- `SYSTEM_DATA.Mail_Alarm_Quest_Request` (mail 24002 "Request Complete") is not sent: when it is sent is not known.
