# Passive casting conditions

`SKILL_PASSIVE.CastingCondition` decides when a triggered passive fires. The values with an English tooltip
(`PassiveExplain` -> `STRING_TEMPLATE_ENG`) are named from it. Most skill passives have no tooltip of their own; their
meaning comes from the skill-level tooltip (`SKILL.SpecialToolTip` at the level range of the
`SKILL_SPECIAL_ABILITY` row that lists the passive), read against the passive's `ConditionValue01/02`, abilities and
linked buffs. The server enum is `Mistgate.Game.Stats.PassiveCondition`; each member's doc comment carries its evidence.

Recurring value sets:

- **Crowd control type**: `SKILL_ATTACK` / `BUFF_ATTACK.CrowdControlType` (2 stun, 4 freeze, 6 knock-down, 11 terrify).
- **Buff category**: `BUFF.BuffArmorType` (2 debilitation, 3 silence / curse, 4 blind, 5 shield, 6 immortal).
- **Monster grade**: `MONSTER.MonGrade`.

## Inferred conditions

| Value | Meaning | Evidence |
|------:|---------|----------|
| 13 | Hit on the attack's `CV1`-th target | One passive per index 1..7. 2303 "more targets mean less power" (ability 38 falls from 10000 to 2500 with the index); 6105 "recovers HP by 1 % per target (hits up to 7 targets)" (a 1 % heal per index). |
| 25 | Attack from behind the target | Only row 641053 (4110 lv 12): "upon attacking from the target's behind, All ATK DMG Boost +20 %" next to 641052 (27, "upon attacking characters"). |
| 26 | Target held by crowd control type `CV1` | `CV1` 2 / 4 = "when Stunned" (1601, 1403, 4109), 6 = "upon attacking the target that is Knocked Down" (1401), 11 = "upon attacking a Terrified target" (6104); the same numbers as `CrowdControlType`. |
| 28 | Monster of grade `CV1` or more | 36 of 36 tooltips with this row say "upon attacking bosses" (`CV1` 4); the one `CV1` 1 row has the tooltip "upon attacking monsters". Fixes the earlier "any monster" reading. |
| 29 | Monster of grade `CV1` or less | `CV1` is always 3; 2301 lists it as "upon attacking monsters" next to the grade-4 boss row; 1302 uses it for "Stun the monster". |
| 30 | Target carries a buff of category `CV1` | Tooltips: 204030 "a blinded enemy" (4), 204032 "a silenced enemy" (3), 209005 "an enemy with a Shield" (5), 209006 "an enemy in the Immortal state" (6); 1501 "upon having Debilitation effects" (2). The values match `BuffArmorType`. |
| 31 | Target carries buff `CV1` or `CV2` (bash) | "When Confused or Chilled, Bash occurs" (3104, 7200: 10020 / 20020), "When Weakened or Quelled" (7120: 70010 / 30010); ability 57 = bash damage. |
| 32 | Target carries both `CV1` and `CV2` | 3101 / 3201 "if inflicted with both Damaged Weapon and Damaged Armor" (30514 / 30515); 3203 "when inflicted with both Confuse and Chill". |
| 33 | Target carries buff `CV1` with at least `CV2` stacks | 2301 "when Chilled, Skill ATK DMG +0 % / +10 % / +15 % (depending on Chill stacks)" with `CV2` 2: nothing at one stack. |
| 35 | Target carries buff `CV1` with exactly `CV2` stacks | One row per tier 1 / 2 / 3 with the same buff: 2501 "when in Darkness, -8 % / -12 % / -16 %", 2201 "36 % / 45 % / 54 % DoT (depending on Burn stacks)". |
| 36 | Character target carrying buff `CV1` with exactly `CV2` stacks | 134 of 134 tooltips speak of "the character"; 2111 "when the character is Chilled, 10 % / 20 % / 30 % chance" with `ConditionPer` 10 / 20 / 30 per tier. |
| 37 | Owner carries a buff of category `CV1` | 1101 lv 10 "if used while Silenced to attack the target, additional All ATK DMG / CRIT / CRIT DMG" (`CV1` 3, the silence category). |
| 40 | Owner carries buff `CV1` with exactly `CV2` stacks | 6110 "+15 % per hit taken, max 10 stacks": ten rows, ability 38 = 1500 x tier. |
| 131 | On casting the skill | "[Effect on use]" lines: 1101 Rampant self buffs, 6105 / 1403 "upon casting, recovers HP"; ability 39 = HP heal share, ability 5 = 10000 "This skill always hits". |
| 134 | On casting: the party member with the lowest HP | Only 630737: 3501 lv 10 "party member with the lowest HP's All DMG Reduction +30 %". |
| 135 | On casting, to the side `BuffTargetType` names | 3501 / 3404 "Party's ..." (`BuffTargetType` 4), 3503 / 3303 "party members ... (except yourself)" (3), self heals (2); Class 7 totems (`SpecialAbilityType` 4). |
| 137 | On casting while held by crowd control type `CV1` | 1502 "can be used while Stunned ... when Stunned, additional EVA +250" (`CV1` 2 and 4). |
| 139 | On casting while carrying buff `CV1` | 6112 "when used while in Full Blood" (60030), 7190 "when used while in Fighting Soul of Transcendence" (70030); 60020 / 70020 = the stack buffs the skill consumes. |
| 221 | Every damaging hit | 5304 "recovers 100 % / 250 % / 500 % / 800 % of DMG dealt as HP" (ability 29 = 10000 / 25000 / 50000 / 80000). |
| 224 | Hit that inflicts crowd control type `CV1` | Tooltip "upon knocking down an enemy" (`CV1` 6 on all 91 rows). |
| 226 | Defeating a character | 5304 / 4113 / 7220 "upon defeating a character, recovers HP / Vitality / resets the cooldown". |

Also new: `BuffTargetType` 3 = the owner's nearby party members except the owner, 4 = the owner and them;
`PartyBuffLink` = the buff the owner's nearby party members get (tooltips "nearby party members", "the party's Drop Chance").

## Still unknown

| Value | What the data shows | Why it stays unhandled |
|------:|---------------------|------------------------|
| 108 | `PassiveType` 2, `CV1` 3, buff "Stallion's Counterattack" (400344, +2 % All ATK DMG) | No tooltip; `CV1` 3 fits the silence category, but the trigger cannot be told from "on hit". |
| 171 | `PassiveType` 8, `CV1` = a buff id; 1102 "upon obtaining Wind Wall, Spell DEF +100" | Meaning is clear (on gaining buff `CV1`), but nothing fires passives when a buff is gained yet. |
| 172 / 173 / 191 / 192 | Named from tooltips (on being silenced / blinded / knocked down / stunned) | Need a "crowd control received" event; not wired yet. |
| 174 | `PassiveType` 8, `CV1` = a heal buff, `CV2` = Sanguine Backflow (60519 / 60540) | Probably "on receiving heal `CV1` while carrying `CV2`"; no tooltip and no buff-gained event. |
| 175 | `PassiveType` 8, `CV1` = 400828 / 400969 (both a passive id and its own buff) | Cannot tell from 171 (gained) or a buff ending; cooldown 59 s against the 60 s of the linked passive. |
| 183 | `PassiveType` 9 (fatal family), `CV1` 4066, `CV2` 1000 | `CV1` looks like a buff state index; no tooltip. |
| 211 | `PassiveType` 12 (resurrection family), one row, no values | No tooltip; differs from 212 "upon resurrection" without a visible reason. |
| 213 | `PassiveType` 12, `CV1` 500602 / 500604, `CV2` 30604 | Linked to 3504 resurrection; the role of the two buffs is unclear. |
| 237 | `PassiveType` 14, `CV1` 5, ability 39 = 700 | 1301 "upon being Knocked Down, recovers HP (7 % per target, up to 35 %)": likely a per-target heal capped at `CV1` targets, but the trigger (owner knocked down vs. the hit) is ambiguous. |
| 241 | Fatal damage, death delayed: 3504 "delays death for 5 sec when killed (cooldown 120 sec)"; 131226 links Immortal 30603 (Undying 4014) | Meaning known, but the delayed death (the player dies when the delay ends) is not implemented; treating it as a plain fatal save would grant a second survival, so it does not fire. |
| 242 | `PassiveType` 15 (death family), buff "Twirling" (400414) | No tooltip. |

## Totems and ground effects (SpecialAbilityType 4)

`SpecialAbilityValue01/02` name `SKILL_ATTACK` rows whose `SkillTotem` is a `TOTEM` row. Read as:

- lifetime `SkillTotemTime` (else `TOTEM.Cleartime`), `SkillTotemCount` totems, placed at the opponent when
  `SkillTotemTarget` is 1 or the raise row aims at enemies (`TargetType` 1), else at the owner;
- the totem runs its chain (`TOTEM.SkillAttackID`, then `NextAttackLink`), each step at its `ImpactTime`, repeated every
  `TOTEM.AttackDelay` seconds while it stands (0 = one run: single blasts such as 400004 have no delay);
- a step with `TargetType` 1 catches enemies within `AttackDistanceMax` (at most `TargetValue`, 0 = all): with damage
  numbers it hits them with the owner's stats at the passive's level (`MulDamage` + `LevelUpMulDamage`, 210101
  "deal {1} % of PHYS ATK / Spell ATK"), players only where the PvP rules allow; without, it lays its `Buff` column;
- `TargetType` 2 lays its buffs on the owner, 3 on the owner and its nearby party, within range.

Totems raised by conditions that are not wired yet (171, 172, 175, 192) do not appear.
