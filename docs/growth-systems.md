# Growth systems: Altar of Sublimation and spirit treasure special enhancement

How the server runs two item growth systems, which table columns drive them, and which parts are inferred. Rates in
both systems are out of 100000, the unit every growth table uses. The random rolls go through `GrowthRollRegistry`
(`Mistgate.Game/Rolls`), so a test can fix every outcome.

## Altar of Sublimation

`Mistgate.Game/Items/Sublimation`, request `CLIENT_GAME_MAKE_LOFTY` (handler `MakeLoftyHandler`).

Three legendary magic stones, spectrumites or spirit treasures become one mythic item.

**Tables**

- `ITEM_LOFTY_MATERIAL` (one row per recipe, `LoftyId`): per slot `MaterialGrade/Tier/MainType/SubType` (the sub type
  is a list), the price `LoftyCostType/Id/Value` (type 1 = currency id + amount) and `LoftyItemUseId/Count`,
  `GreateSuccessProbability`, `XDracoProbability`, the reward group `LoftyRewardGroupId` and `PossibleStageId`.
- `ITEM_LOFTY_PROBABILITY`: the success rate one material adds (`IndividualSuccessProbability`) by its grade, tier,
  main/sub type and special enhancement step (`TranceStep` 0-7: 800 ... 28000).
- `ITEM_LOFTY_REWARD`: the rewards of a group with `NormalRewardProbability` (each group sums to 100000) and
  `SpecialRewardAddProbability`.
- `ITEM_LOFTY_MATCHING`: material use id -> the mythic use id it corresponds to.

**Rules**

1. The recipe must exist and the player must stand in one of its `PossibleStageId` stages
   (`ITEM_CANNOT_MAKE_LOFTY`, `ITEM_CANNOT_MAKE_LOFTY_STAGE`).
2. Exactly three distinct owned items (`ITEM_DIFF_MATERIAL_COUNT`). None may be worn, in a magic stone deck or worn by
   a spirit (`ITEM_EQUIP_NOT_USE_METERIAL`) or locked (`ITEM_LOCK_ITEM`). Material n must match slot n's grade, tier,
   main type and sub types (`ITEM_MATERIAL_GRADE_ERROR`, `_TIER_`, `_MAIN_TYPE_`, `_SUB_TYPE_ERROR`).
3. Every attempt pays the recipe's price and uses up the two side materials. A missing price changes nothing
   (`ITEM_SMALL_COST_VALUE` / `ITEM_SMALL_MATERIAL_COUNT`).
4. Success rate = the sum of the three materials' `IndividualSuccessProbability`.
5. Success: the center material is used up too and one reward of the group is drawn. Its weight is
   `NormalRewardProbability` plus `SpecialRewardAddProbability` for every material whose `ITEM_LOFTY_MATCHING` entry
   names it. `GreateSuccessProbability` turns the success into a great success; `XDracoProbability` makes the reward the
   tradable variant of the reward item, otherwise the non-tradable variant is given.
6. Failure: the center material stays exactly as it was (tradability, special enhancement step and all).
7. Every paid attempt counts on the recipe's play-data counter (PLAYDATA type 121, key = `LoftyId`: 30001-30006).

**Evidence**

- Help text 317 (Altar of Sublimation): legendary magic stones, spectrumites and spirit treasures become mythic ones;
  three items of the same type, grade and tier are registered; "the higher the special enhancement stage, the higher the
  success chance"; registering the same item raises the chance of the same mythic item, "applied separately from the
  success chance"; on a failure "the material registered in the center slot is returned with all its conditions".
- Confirmation text 1003021: the registered materials are lost on a failure, the center slot item is returned.
- Error texts 12000121-12000126 name the stage, condition, grade, tier and item checks.

**Inferred**

- The success rate adds up the three materials' rates: each row is per material ("individual"), and three step-0
  materials give 2.4 %, three step-7 materials 84 %.
- The center slot is the second material of the request.
- `lofty_result` values: 0 failure, 1 success, 2 great success (the order of the three outcome texts 1003026, 1003025,
  1003024).
- `XDracoProbability` is the tradable-reward chance (both it and `GreateSuccessProbability` are 0 in every row today,
  and the mythic rewards only exist as non-tradable items).
- A matching material adds the bonus once per material.

## Special enhancement (magic stones, mystical pieces, spirit treasures)

`Mistgate.Game/Items/Transcendence`, one service for three requests: `CLIENT_GAME_MAGICSTONE_TRANCE_ITEM`
(`MagicstoneTranceItemHandler`), `CLIENT_GAME_MYSTICAL_PIECE_TRANCE_ITEM` (`MysticalPieceTranceItemHandler`) and
`CLIENT_GAME_PET_ITEM_TRANCE` (`PetItemTranceHandler`, spirit treasures). The rules below are written for spirit
treasures; magic stones (ITEM_TYPE 8, groups 408/409/508/509/608/609 and their 2xxx tier-2 twins) and mystical pieces
(21, groups 421/521, epic and legendary only) follow the same steps, with their stats from `ITEM_MAGICSTONE_TRANCE` /
`ITEM_MYSTICALPIECE_TRANCE` and a destroyed item leaving its magic stone slot / deck or mystical piece deck. Another kind
of item is refused (`ITEM_NOT_MAGICSTONE_TRANCE_ITEM` for the magic stone request, `ITEM_NOT_EXISTS_TRANCE_ITEM`
otherwise). Magic stone attempts count on 100231-100233; no counter counts mystical piece attempts.

The general request `CLIENT_GAME_TRANSCENDENCE_ITEM` (`TranscendenceItemHandler`) runs the same attempt, the kind taken
from the item. It has no booster flag, so it never uses the booster; its `material_itemuid` can only name the stone
stack. It answers `GAME_CLIENT_TRANSCENDENCE_ITEM` and pushes the used stacks and currencies.

When the client names a stone stack (`material_itemuid`), that stack is used first and any further stones come from the
other stacks of the stone.

## Enhancement transfer

`Mistgate.Game/Items/Enhancement/TransferService.cs`, request `CLIENT_GAME_TRANSFER_ITEM`. The material's smelting count,
special enhancement step and refine step move onto the target (each keeps the higher value) and the material is used
up. No table describes transfer, so the server only allows what keeps those values meaningful: two different unlocked
items of the same main type, sub type, grade, tier and trance group, the material neither worn nor slotted
(`ITEM_NOT_EXIST_ITEM`, `ITEM_LOCK_ITEM`, `ITEM_EQUIP_NOT_USE_METERIAL`, `ITEM_DIFF_MAINTYPE`, `ITEM_DIFF_GRADE`). It
answers `GAME_CLIENT_TRANSFER_ITEM`.

**Tables**

- `ITEM.TranceGroup` of a spirit treasure (17/2): 417 / 517 / 617 for tier 1 and 2417 / 2517 / 2617 for tier 2 (epic,
  legendary, mythic).
- `ITEM_TRANSCENDENCE_DEFINE` (one row per group and step 1-7): `ReqCostType/Value` 1-2, the special enhancement stone
  `ReqItemUseId` x `ReqItemValue`, the optional booster `ChooseItemUseId` x `ChooseItemValue` adding
  `ChooseItemAddRatioPer`, `TranceSuccessRatio`, `TranceDestroyRatio`, and four `TranceFailItem` entries (item, ratio,
  min, max), plus `TranceEffectValue`.
- `ITEM_SP_TREASURE_TRANCE` (by the treasure's use id and step): `TranceType` 1 = `StatusID` + `StatusValue`,
  `TranceType` 2 = the treasure's passive at level `PassiveLv`.

**Rules**

1. The item must be an owned spirit treasure with a trance group; with a spirit named, it must be the one that spirit
   wears in the named slot (`ITEM_NOT_EXISTS_TRANCE_ITEM`). Locked: `ITEM_LOCK_TRANCE_ITEM`. Past the group's last step:
   `ITEM_TRANCE_ITEM_MAX_LEVEL`. A named stone stack must be the step's stone (`ITEM_NOT_EXISTS_TRANCE_MATERIAL_ITEM`).
   The bag must have room for the items a great failure can leave (`ITEM_TRANCE_FAIL_FULL_INVEN`).
2. Every attempt pays the step's currencies and stone, and the booster when asked for. A missing price changes nothing.
3. One roll: below `TranceSuccessRatio` (+ `ChooseItemAddRatioPer` with the booster) the step rises; within the next
   `TranceDestroyRatio` the treasure is destroyed (it leaves its spirit's slot) and each `TranceFailItem` is granted
   with its ratio, min to max of them; otherwise nothing changes.
4. Stats: the treasure's step row of `ITEM_SP_TREASURE_TRANCE` counts while a deck spirit wears it, reported under stat
   source 17 (special enhancement), which the stat window adds to the "Treasure" row (7) with the treasure's own stats.
5. Every paid attempt counts on 100261 (attempts) and on 100262 (success) or 100263 (failure or great failure).

**Evidence**

- Help text 119 (special enhancement): magic stones, spectrumites, spirit treasures and mystical pieces; it may fail
  from step 1; it needs a dedicated enhancement stone and optionally an item raising the success chance; a failure keeps
  the item, a great failure destroys it and may leave treasure shards and other pieces.
- The booster's item text (502810001-502810004): "raises the success chance by a further 10 %" =
  `ChooseItemAddRatioPer` 10000.
- `TranceEffectValue` is the step's increase over the base value in 1/10000: treasure 1702100063 has status 93 = 1050
  and step 1 (effect 1500) adds 157 (15 %).
- The reply carries `break_item_uid` and `break_pieces_items`, the destroyed item and its pieces.
- STATUS_INFO groups stat sources (7, 17) as "Treasure" ("Award your Spirit a treasure").

**Inferred**

- `trance_result` values: 0 failure, 1 success, 2 great failure.
- `PassiveLv` is the passive's level itself (as the magic orb tables give theirs), not an amount added to level 1.
- With no spirit named (`pet_tid` 0) the treasure may be in the bag.
- One `ITEM_SP_TREASURE_TRANCE` row (2336) has `TranceType` 0 in the middle of a status series; it counts as a status
  row.
- Great failure pieces that are tradable are given as they are (a Boosting World server, where tradable items cannot be
  obtained, does not exist here).
