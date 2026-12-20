# Result codes

Most replies carry a `result` / `error_code` / `error_id` field: 0 means success, anything else is a `PacketError` value
(`Mistgate.Protocol/proto/info_error.proto`). The game reacts to a non-zero code according to its error table. A refusal of
an everyday request must therefore use a code that the player sees as a message. A **critical** code ends the player's
game.

## The error table

`GameData/tables/STRING_ERROR.csv` has one row per code (1630 rows):

| Column | Meaning |
|---|---|
| `ErrorId` | the `PacketError` value |
| `ErrorType` | the class that decides how the game reacts (below) |
| `LinkStringId` | the `STRING_MESSAGE_*` row shown to the player |
| `ErrorTypeDev` / `LinkStringDev` | the same pair for development builds (Korean developer text) |

The table does not name its `ErrorType` values. The meaning of each class below comes from the English texts
(`STRING_MESSAGE_ENG`) of the rows in that class.

| ErrorType | Rows | What the texts say | Reaction |
|---|---|---|---|
| **99** | 53 | "A critical error occurred. Exiting the game. (Code:N)" for codes 1-8, 101, 201, 203, 204, 301, 302, 401-406, 501, 502, 601-604, 701-703, 802, 903 and 9000-9004, 9008, 9009, 9021 (9015-9017 and 100031 with similar texts); also "The character does not exist." (9005), "It is not the event period." (9019), "Connection to the server is lost." (9025), "You have signed in on another device and will be signed out from this device." (9007), "An unauthorized program has been detected." (9026), "A synchronization error occurred, and the connection was terminated." (9028), "Character transfer is in progress. The server is inaccessible…" (1300027/28), "Character creation is restricted. Go to the Sign-in page…" (9018), "The verification process has failed. Please reconnect." (1300118) | **critical**: the game ends (exit / back to the sign-in) |
| 31 | 62 | the sign-in codes `AUTH_*` 100000-100035 ("Authentication not processed.", "Server under maintenance.", "Going back to the Sign-in page…"), `COMMON_LOGIN_ALREADY_IN_PROGRESS`, `COMMON_CAN_NOT_USE_CONTENTS` ("Unavailable contents."), Valley of Life and Death "…Returning to the home server.", gacha / equip slot notices | popup message the player confirms; at sign-in these are the refusals that keep the player on the sign-in page |
| 13 | 858 | everyday refusals ("Not enough items.", "You have not completed it yet.", "The quest is not in progress.") | notice |
| 21 | 604 | everyday refusals ("Not enough materials.", "Cannot be used right now. Please try again later.") | notice |
| 0 | 31 | mostly empty texts | silent: no message |
| 11, 22, 23 | 2, 1, 19 | clan command mark, duel in a safe zone / on a mount, clan alliance and research | notices of one screen |

A further 340 `PacketError` members have no row. The table gives them no class. For refusals, codes that have a row are
preferred.

`ErrorTypeDev` is a second classification on the same scale, where most class-99 codes are 31. Replies are judged by
`ErrorType`.

## Rules for replies

- Refusals use a class 13 / 21 code that matches the case, chosen by its English text (or a class 31 code at sign-in).
  They never use `1` and never use a class-99 member.
- Class-99 codes are kept only where the session really ends:
  - `COMMON_NOT_EXISTS_CHARACTER` (9005) answers a request on a connection that has no character, or whose character
    is gone. A well-behaved client never sends one.
  - `SERVER_EXPEDITION_NOT_EXIST_AUTH_KEY` answers a failed transit key.
  - `COMMON_KICK_USER`, `COMMON_DUPLICATE_UID` and the other entries of `SESSION_ERRORS` in the quality gate.
- `python tools/quality/quality_gate.py` (check `results`) fails on these patterns in `Mistgate.Server/Handlers` and
  `Mistgate.Game`:
  - a literal `Result` / `ErrorCode` / `ErrorId` / `Error` of 1, or `? 0 : 1`
  - a `*Fail*` / `*Err*` constant of 1
  - a class-99 `PacketError` member outside `SESSION_ERRORS`
- `ErrorTableTests` checks against the table that the item-growth error constants and the refusal codes listed there are
  notices.

## Replies changed from a critical code

| Where | Case | Old | New |
|---|---|---|---|
| `ItemOpsService.ErrFailed` (crafting, smelting, decks, pets, mounts, costumes, unsealing, ... ~170 call sites) | generic refusal | 1 | `COMMON_TRY_AGAIN_IN_A_FEW_MINUTES` 10006 |
| `ItemOpsService.ErrNotFound` | item / row not found | 2 | `ITEM_NOT_EXIST_ITEM` 12000027 |
| `ItemOpsService.ErrMaterial` | not enough materials | 3 | `ITEM_SMALL_MATERIAL_COUNT` 12000013 |
| `ItemOpsService.ErrCost` | not enough currency | 4 | `ITEM_SMALL_COST_VALUE` 12000002 |
| `ItemOpsService.ErrLocked` | locked item | 5 | `ITEM_LOCK_ITEM` 12000050 |
| `ItemOpsService.ErrMax` | max level / grade | 6 | `ITEM_MAX_LEVEL` 12000006 |
| `ItemOpsService.ErrState` | wrong item state | 7 | `ITEM_MATCH_MAINTYPE` 12000007 |
| `CancelSubquestHandler` | quest not in progress | 1 | `WARP_NOT_DOING_QUEST` 26000002 |
| `CommitSubquestHandler` | side quest not done | 1 | `QUESTDAILY_NOT_CLEAR` 35000005 |
| `QuestEndReplies` (END_QUEST / ENDQUEST_RELATION) | turn-in not finished | 1 | `QUESTDAILY_NOT_CLEAR` |
| `EndquestRelationPlusrewardHandler` | unknown episode | 1 | `WARP_NOT_DOING_QUEST` |
| `RelationRewardService` | episode already claimed / not finished | 604 / 603 | `EVENT_PASS_ALREADY_REWARD` 1110001 / `QUESTDAILY_NOT_CLEAR` |
| `RewardDailyhomeworkPlusrewardHandler` | no bonus row | 1 | `QUESTDAILY_NOT_PLUS_REWARD` 35000009 |
| `GuildCoopQuestService` | accept limit / mission not open / count not reached | 602 / 601 / 603 | `NOT_MATCH_GUILD_COOP_MISSION_ID` 54020002 / `WARP_NOT_DOING_QUEST` / `QUESTDAILY_NOT_CLEAR` |
| `UpgradeAccelerationHandler`, `UpgradeGreatBuildingTreasureHandler`, `PaintingGuildTradeRegHandler`, `PaintingGuildTradeExchangeHandler` | item missing / short | 403 | `ITEM_NOT_ENOUGH_COUNT` 12000029 |
| `HolyPuzzleService` | unknown page | 9009 | `ITEM_NOT_EXIST_ITEM` |
| `ScripturehallService` | unknown collection / item not registrable | 9009 / 401 | `COLLECTION_NOT_RESISTER_SLOT` 62150003 / `COLLECTION_NOT_RESISTER_ITEM` 62150000 |
| `PremiumPassBook` | buff not in the pass | 9003 | `BATTLE_PASSP_REMIUM_ERROR_INVALID_BUFF_ID` 66400005 |
| `PlayerKillService.RecoverAsync` | unknown recovery type | 9003 | `DEATH_PENALTY_NOT_EXIST_DATA` 63600000 |
| `NameChangeHandler` | empty name / name in use | 9015 / 2 | `CHARACTER_CUSTOM_TITLE_CHANGE_TOO_LONG_STRING` 3801002 ("A character name must be between 2 to 12 characters.") / `LOGIN_EXITS_NICK` 13000004 |
| `QuickslotUpdateHandler` | slot outside the bar | 9003 | `USER_WRONG_QUICK_SLOT_INDEX` 24100012 |
| `CustomizeChangeHandler` / `CharacterChangeCustomizeHandler` (lobby) | empty customization | 9003 | `USER_CUSTOMIZE_ELEMENT_VLAUE` 24000003 / `LOGIN_CUSTOMIZE_ELEMENT_VLAUE` 13000011 |
| `OneUserRebirthHandler` | target not dead | 9003 | `ONE_USER_REBIRTH_NOT_DEAD_TARGET` 24100004 |
| `SelectWorldHandler` | not signed in / unknown world / closed world | 1 | `AUTH_UNAUTHORIZED` 100000 / `AUTH_ERROR_NOT_EXIST_SELECT_WORLD` 100021 / `AUTH_ERROR_SERVER_CHECKING` 100026 |
| `GameAuthHandler` | key does not authenticate | 1 | `AUTH_UNAUTHORIZED`, the same sign-in class as the existing refusals (server stopping, banned account) |
| `AuthCustomTokenHandler` | no custom id | 9003 | `AUTH_ERROR_CUSTOM_TOKEN` 100006 |
| `MatchingReqHandler` | session without a character | literal 1 | `COMMON_NOT_EXISTS_CHARACTER`: named, still session-ending |
