# Play data counters

Play-data counters (PLAYDATA) are per-character statistics. Achievements (ACHIEVEMENT.PlayDataId), fame quests
(FAME_QUEST.PlayDataId), the magic orb collection (PLAYDATA_COLLECTION) and the play-data quest objectives read them.
Every counter an event matches changes: a condition value of 0 counts any key, another value only its own key. Counts
made inside a game action apply only once that action is saved (an action that fails counts nothing), each as one
atomic database update, and a failed count never affects the action itself.
Reach counters (level, power, growth stages, building levels, highest totals) keep the highest value reached; the
others add up. The player receives the changed counters in one play-data sync; achievements, titles and fame quests
read the counters whenever they are asked, so they see each change immediately.

Referenced by: A = achievements, F = fame quests, C = magic orb collection, Q = quest objectives.

| Id | Meaning | Referenced by | Counted on |
|---:|---|---|---|
| 102 | Time played in the world, in seconds |  | a player leaving its zone (zone change or logout) |
| 153 | Days played (first presence of each day) | A | the daily reset applied when the player enters the world |
| 201 | Highest character level reached | A | level up |
| 401 | Deaths | A | any death |
| 801 | Copper gained |  | currency credited (any source, quest rewards included) |
| 803 | Gold gained |  | currency credited (any source, quest rewards included) |
| 805 | Energy gained | A | currency credited (any source, quest rewards included) |
| 806 | Darksteel gained |  | currency credited (any source, quest rewards included) |
| 1101 | Copper spent | A | currency debited (any payment) |
| 1103 | Gold spent |  | currency debited (any payment) |
| 1105 | Energy spent |  | currency debited (any payment) |
| 1106 | Darksteel spent | A | currency debited (any payment) |
| 1304 | Items of type 6 used (potions) | A | an effect item used |
| 1305 | Items of type 6/4 used (potions) | A | an effect item used |
| 1306 | Items of type 6/5 used (potions) | A | an effect item used |
| 1402 | Items of type 2 obtained |  | item added to the bag (not storage withdrawals); quest reward items |
| 1403 | Items of type 3 obtained |  | item added to the bag (not storage withdrawals); quest reward items |
| 1404 | Items of type 4 obtained |  | item added to the bag (not storage withdrawals); quest reward items |
| 1406 | Items of type 5/12 obtained |  | item added to the bag (not storage withdrawals); quest reward items |
| 1701 | Enhancement attempts | AQ | enhancement (smelting) attempt |
| 1702 | Enhancements reaching the maximum level | A | successful enhancement reaching the maximum |
| 1710 | Successful enhancements | A | enhancement success |
| 1711 | Failed enhancements | A | enhancement failure |
| 10100 | Ads watched | A | ad view finished |
| 10200 | see reason |  | skipped: which item use the row counts cannot be told (no referring row) |
| 10301 | Summons of gacha type 9 | A | gacha pull |
| 10302 | Summons of gacha type 10 | A | gacha pull |
| 10303 | Summons of gacha type 11 | A | gacha pull |
| 10304 | Summons of gacha type 12 | A | gacha pull |
| 17821 | Items of type 2 enhanced to +10 |  | successful enhancement reaching that level |
| 17831 | Items of type 3 enhanced to +10 |  | successful enhancement reaching that level |
| 2302 | Crafting attempts | AF | crafting (NPC exchanges excluded) |
| 2401 | Objects gathered | AF | gathering finished (death drops excluded) |
| 2901 | Party joins | A | joining a party |
| 3601 | Players killed (duels excluded) | F | player killed by the player |
| 4150 | Deaths to a player (duels excluded) |  | killed by a player |
| 4207 | Clears of stages of type 101 | A | instance dungeon clear |
| 4208 | Clears of stages of type 102 | AF | instance dungeon clear |
| 4209 | Clears of stages of type 51 | F | instance dungeon clear / world boss defeat (contributors) |
| 42201 | Clears of stage 200251010 |  | instance dungeon clear |
| 42202 | Clears of stage 200251020 |  | instance dungeon clear |
| 42203 | Clears of stage 200251030 |  | instance dungeon clear |
| 42204 | Clears of stage 200601010 |  | instance dungeon clear |
| 4301 | Monsters killed | A | monster kill (killer) |
| 4302 | Monsters of grade 1 killed | A | monster kill (killer) |
| 4303 | Monsters of grade 2 killed | A | monster kill (killer) |
| 4304 | Monsters of grade 3 killed | A | monster kill (killer) |
| 4305 | Monsters of grade 4 killed | A | monster kill (killer) |
| 43002 | Monster 110030002 killed | A | monster kill (killer) |
| 43101 | Monster 1000202 killed | A | monster kill (killer) |
| 43102 | Monster 1000203 killed | A | monster kill (killer) |
| 43103 | Monster 1000204 killed | A | monster kill (killer) |
| 43104 | Monster 1000205 killed | A | monster kill (killer) |
| 43105 | Monster 110033005 killed | A | monster kill (killer) |
| 43106 | Monster 110033201 killed | A | monster kill (killer) |
| 43107 | Monster 110032201 killed | A | monster kill (killer) |
| 43108 | Monster 110034005 killed | A | monster kill (killer) |
| 43111 | Monster 202005201 killed | A | monster kill (killer) |
| 43112 | Monster 202005191 killed | A | monster kill (killer) |
| 43113 | Monster 201541104 killed | A | monster kill (killer) |
| 43114 | Monster 201541105 killed | A | monster kill (killer) |
| 43115 | Monster 202006201 killed | A | monster kill (killer) |
| 43116 | Monster 202006191 killed | A | monster kill (killer) |
| 43117 | Monster 201551104 killed | A | monster kill (killer) |
| 43118 | Monster 201551105 killed | A | monster kill (killer) |
| 43119 | Clears of stage 200501940 | A | instance dungeon clear |
| 43120 | Clears of stage 200501950 | A | instance dungeon clear |
| 43121 | Clears of stage 200610002 | A | instance dungeon clear |
| 43122 | Clears of stage 200610001 | A | instance dungeon clear |
| 43123 | Clears of stage 200601020 | A | instance dungeon clear |
| 43124 | Clears of stage 200501960 | A | instance dungeon clear |
| 43125 | Clears of stage 200610004 | A | instance dungeon clear |
| 43126 | Clears of stage 200501970 | A | instance dungeon clear |
| 43127 | Clears of stage 200251670 | A | instance dungeon clear |
| 43128 | Clears of stage 200501980 | A | instance dungeon clear |
| 43129 | Clears of stage 200601170 | A | instance dungeon clear |
| 43130 | Clears of stage 200251680 | A | instance dungeon clear |
| 43131 | Clears of stage 200502000 | A | instance dungeon clear |
| 43132 | Clears of stage 200502010 | A | instance dungeon clear |
| 43133 | Clears of stage 200251690 | A | instance dungeon clear |
| 43134 | Grade 3 monsters killed in stage 201004040 | A | monster kill (killer) |
| 43135 | Grade 3 monsters killed in stage 201004041 | A | monster kill (killer) |
| 43136 | Grade 3 monsters killed in stage 201004042 | A | monster kill (killer) |
| 43137 | Grade 3 monsters killed in stage 201004043 | A | monster kill (killer) |
| 4401 | Quests of type 1 completed | A | quest completion |
| 4402 | Quests of type 2 completed | AF | quest completion |
| 4403 | Request quests completed ("Request Complete") | AF | request quest completion (see docs/request-quests.md) |
| 4405 | Quests of type 5 completed | AF | quest completion |
| 44000 | Quest 4220600 (type 6) completed | A | request quest completion (see docs/request-quests.md) |
| 44001 | Quest 4220100 (type 6) completed | A | request quest completion (see docs/request-quests.md) |
| 44002 | Quest 4220700 (type 6) completed | A | request quest completion (see docs/request-quests.md) |
| 44003 | Quest 4220800 (type 6) completed | A | request quest completion (see docs/request-quests.md) |
| 44004 | Quest 4220200 (type 6) completed | A | request quest completion (see docs/request-quests.md) |
| 44005 | Quest 4220300 (type 6) completed | A | request quest completion (see docs/request-quests.md) |
| 44006 | Quest 4220900 (type 6) completed | A | request quest completion (see docs/request-quests.md) |
| 44007 | Quest 4220400 (type 6) completed | A | request quest completion (see docs/request-quests.md) |
| 44008 | Quest 4237400 (type 6) completed | A | request quest completion (see docs/request-quests.md) |
| 44009 | Quest 4236800 (type 6) completed | A | request quest completion (see docs/request-quests.md) |
| 44010 | Quest 4231600 (type 6) completed | A | request quest completion (see docs/request-quests.md) |
| 44011 | Quest 4238600 (type 6) completed | A | request quest completion (see docs/request-quests.md) |
| 44012 | Quest 4221800 (type 6) completed | A | request quest completion (see docs/request-quests.md) |
| 44132 | Quests of type 2 completed in stage 10010 | Q | quest completion |
| 44501 | Ginkgo Valley Request | A | request quest completion, by the stage it was accepted in |
| 44503 | Bicheon Castle Request | A | request quest completion, by the stage it was accepted in |
| 44504 | Bicheon Town Request | A | request quest completion, by the stage it was accepted in |
| 44506 | Snake Pit Request | A | request quest completion, by the stage it was accepted in |
| 44507 | Sinner's Shire Request | A | request quest completion, by the stage it was accepted in |
| 44508 | Seocheon Trading Post Request | A | request quest completion, by the stage it was accepted in |
| 44509 | Phantom Woods Request | A | request quest completion, by the stage it was accepted in |
| 44510 | Spiritual Center Request | A | request quest completion, by the stage it was accepted in |
| 44511 | Heaven's Way Peak Lower Level Request | A | request quest completion, by the stage it was accepted in |
| 44512 | Redmoon Mountain Request | A | request quest completion, by the stage it was accepted in |
| 44513 | Phantasia Desert Request | A | request quest completion, by the stage it was accepted in |
| 44514 | Desert Road Request | A | request quest completion, by the stage it was accepted in |
| 44515 | Sabuk Town Request | A | request quest completion, by the stage it was accepted in |
| 44516 | Sabuk Castle Request | A | request quest completion, by the stage it was accepted in |
| 44517 | Gorge Cliff Path Request | A | request quest completion, by the stage it was accepted in |
| 44518 | Nine Dragon Ice Field Requests | A | request quest completion, by the stage it was accepted in |
| 44519 | Mirage Ship Deck Request | A | request quest completion, by the stage it was accepted in |
| 44520 | Mirage Ship Inner Cabins Request | A | request quest completion, by the stage it was accepted in |
| 44521 | [Domination Server] Sabuk Castle Request | A | request quest completion, by the stage it was accepted in |
| 44522 | [Domination Server] Sabuk Town Request | A | request quest completion, by the stage it was accepted in |
| 44523 | [World 2] Seocheon Trading Post Request | A | request quest completion, by the stage it was accepted in |
| 44524 | [World 2] Redmoon Mountain Request | A | request quest completion, by the stage it was accepted in |
| 44525 | [World 5] Nine Dragon Ice Field Request | A | request quest completion, by the stage it was accepted in |
| 4501 | Entries into stages of type 11 |  | loading a stage other than the last one entered |
| 4502 | Entries into stages of type 12 |  | loading a stage other than the last one entered |
| 4503 | Entries into stages of type 103 | AQ | loading a stage other than the last one entered |
| 4504 | Entries into stages of type 105 |  | loading a stage other than the last one entered |
| 4505 | Entries into stages of type 13 |  | loading a stage other than the last one entered |
| 4506 | Entries into stages of type 21 | F | loading a stage other than the last one entered |
| 4510 | Entries into stages of type 104 | A | loading a stage other than the last one entered |
| 4511 | Entries into stages of type 52 |  | loading a stage other than the last one entered |
| 4512 | Entries into stages of type 101 |  | loading a stage other than the last one entered |
| 14241 | Items of grade 2 obtained | A | item added to the bag |
| 14242 | Items of grade 3 obtained | A | item added to the bag |
| 14243 | Items of grade 4 obtained | A | item added to the bag |
| 14244 | Items of grade 5 obtained | A | item added to the bag |
| 14245 | Items of grade 6 obtained |  | item added to the bag |
| 14246 | Items of grade 7 obtained |  | item added to the bag |
| 49311 | Inner Force panels opened | A | Inner Force panel learned |
| 49312 | Inner Force panel 1001 opened |  | Inner Force panel learned |
| 49313 | Inner Force panel 1002 opened | Q | Inner Force panel learned |
| 49314 | Inner Force panel 1003 opened | Q | Inner Force panel learned |
| 50311 | Inner Force blood levels gained | AQ | blood slot training success |
| 50312 | Inner Force panel 1001 blood levels gained |  | blood slot training success |
| 50313 | Inner Force panel 1002 blood levels gained |  | blood slot training success |
| 50314 | Inner Force panel 1003 blood levels gained |  | blood slot training success |
| 51311 | Inner Force panel level-ups | A | panel level up |
| 51312 | Inner Force panel 1001 level-ups | A | panel level up (instant or finished training) |
| 51313 | Inner Force panel 1002 level-ups | A | panel level up (instant or finished training) |
| 51314 | Inner Force panel 1003 level-ups | A | panel level up (instant or finished training) |
| 2501 | Skill level-ups | AQ | skill level up |
| 3203 | Constitution promotions | A | Constitution grade up |
| 3310 | Constitution improve attempts | AQ | Constitution level-up attempt |
| 5501 | Guilds created | A | guild creation |
| 5601 | Guilds joined | A | guild join |
| 42301 | Clears of stage 200255010 |  | instance dungeon clear |
| 42302 | Clears of stage 200255020 |  | instance dungeon clear |
| 42303 | Clears of stage 200255030 |  | instance dungeon clear |
| 42401 | Clears of stage 200251650 | A | instance dungeon clear |
| 42402 | Clears of stage 200251660 |  | instance dungeon clear |
| 7801 | Level reached by building 1000000 | Q | building upgrade finished |
| 7802 | Level reached by building 2000000 |  | building upgrade finished |
| 7803 | Level reached by building 3000000 |  | building upgrade finished |
| 7804 | Level reached by building 4000000 |  | building upgrade finished |
| 7805 | Level reached by building 5000000 |  | building upgrade finished |
| 7806 | Level reached by building 6000000 |  | building upgrade finished |
| 7807 | Level reached by building 7000000 |  | building upgrade finished |
| 7808 | Level reached by building 8000000 |  | building upgrade finished |
| 7809 | Level reached by building 9000000 |  | building upgrade finished |
| 7903 | Total of all Inner Force panel levels |  | panel level up |
| 25207 | see reason |  | skipped: which equipment set and level the condition means cannot be told from its row (no referring row) |
| 60411 | Uncommon equipment of tier 1 crafted |  | crafting |
| 61411 | Uncommon weapons of tier 1 crafted |  | crafting |
| 61412 | Uncommon weapons of tier 2 crafted |  | crafting |
| 62411 | Uncommon armor of tier 1 crafted |  | crafting |
| 62412 | Uncommon armor of tier 1 (part 1) crafted |  | crafting |
| 63411 | Uncommon accessories of tier 1 crafted |  | crafting |
| 9201 | Castle sieges fought |  | siege settled (fighters) |
| 9202 | Castle sieges won |  | siege settled (winning fighters) |
| 9203 | Highest castle siege ranking score |  | siege settled (fighter score) |
| 9204 | Castle sieges won as the winning guild master | A | siege settled (winner master) |
| 10401 | Sabuk clash won as the winning guild master | A | Sabuk castle round settled |
| 9401 | Valley conquests fought |  | strong point war settled (fighters) |
| 9402 | Valley conquests won | A | strong point war settled (winning fighters) |
| 100014 | Spirits of tier 5 unlocked |  | spirit unlock |
| 100033 | Compositions of type 17/1 materials (spirit stones) | A | material composition |
| 100040 | Unsealed items collected | A | unsealing collection |
| 100050 | Mystery episode 1001 finished | A | Mystery episode reward claimed |
| 100051 | Mystery episode 1002 finished | A | Mystery episode reward claimed |
| 100052 | Mystery episode 1003 finished | A | Mystery episode reward claimed |
| 100053 | Mystery episode 1004 finished | A | Mystery episode reward claimed |
| 100054 | Mystery episode 1005 finished | A | Mystery episode reward claimed |
| 100055 | Mystery episode 1006 finished | A | Mystery episode reward claimed |
| 100056 | Mystery episode 1007 finished | A | Mystery episode reward claimed |
| 100057 | Mystery episode 1008 finished | A | Mystery episode reward claimed |
| 100058 | Mystery episode 1009 finished | A | Mystery episode reward claimed |
| 100059 | Mystery episode 1010 finished | A | Mystery episode reward claimed |
| 100060 | Mystery episode 1011 finished | A | Mystery episode reward claimed |
| 100070 | Codex collections completed | A | codex registration completing a collection |
| 100080 | Clan support given | A | clan support donation |
| 100090 | Clan development donations | A | clan development donation |
| 100100 | Objects of gather type 5 gathered (yielding currency 12) | A | gathering finished |
| 100101 | Objects of gather type 1 gathered | A | gathering finished |
| 100102 | Objects of gather type 2 gathered | A | gathering finished |
| 100103 | Objects of gather type 4 gathered | A | gathering finished |
| 100110 | Items of type 17/1 obtained | A | item added to the bag (not storage withdrawals); quest reward items |
| 100120 | Constitution promotions |  | Constitution grade up |
| 100140 | Clears of stages of type 102 |  | instance dungeon clear |
| 100141 | Clears of stages of type 101 |  | instance dungeon clear |
| 100142 | Clears of stages of type 52 |  | instance dungeon clear |
| 100161 | Inner Force panel 1001 level-ups |  | panel level up (instant or finished training) |
| 100162 | Inner Force panel 1002 level-ups |  | panel level up (instant or finished training) |
| 100163 | Inner Force panel 1003 level-ups |  | panel level up (instant or finished training) |
| 100164 | Inner Force panel 1004 level-ups | A | panel level up (instant or finished training) |
| 100165 | Inner Force panel 1005 level-ups | A | panel level up (instant or finished training) |
| 100166 | Inner Force panel 1006 level-ups | A | panel level up (instant or finished training) |
| 100190 | Highest character level reached |  | level up |
| 100210 | Guilds created or joined | A | guild creation / join |
| 100220 | Spirit transcend attempts |  | spirit grade-up attempt |
| 100231 | Magic stone transcend attempts |  | magic stone trance |
| 100232 | Magic stone transcends succeeded |  | magic stone trance |
| 100233 | Magic stone transcends failed (great failures included) |  | magic stone trance |
| 100241 | Closed training attempts |  | closed training attempt |
| 100242 | Closed training successes |  | closed training attempt raising the level |
| 100243 | Closed training failures |  | closed training attempt not raising the level |
| 100250 | Highest total closed training level | A | closed training attempt |
| 100261 | Spirit treasure special enhancement attempts |  | spirit treasure special enhancement attempt |
| 100262 | Spirit treasure special enhancements succeeded |  | spirit treasure special enhancement attempt |
| 100263 | Spirit treasure special enhancements failed (great failures included) |  | spirit treasure special enhancement attempt |
| 100301 | Mystique stage reached (phase group 1) | A | Mystique grade up |
| 100302 | Mystique stage reached (phase group 2) | A | Mystique grade up |
| 100303 | Mystique stage reached (phase group 3) | A | Mystique grade up |
| 100304 | Mystique stage reached (phase group 4) | A | Mystique grade up |
| 100305 | Mystique stage reached (phase group 5) | A | Mystique grade up |
| 550012 | First-time missions of mission group 10101 completed | A | mission completion |
| 550014 | First-time missions of mission group 10108 completed | A | mission completion |
| 550016 | First-time missions of mission group 10112 completed | A | mission completion |
| 550021 | First-time missions of mission group 10201 completed | A | mission completion |
| 550022 | First-time missions of mission group 10203 completed | A | mission completion |
| 550025 | First-time missions of mission group 10303 completed | A | mission completion |
| 550026 | First-time missions of mission group 10308 completed | A | mission completion |
| 550033 | First-time missions of mission group 10404 completed | A | mission completion |
| 550035 | First-time missions of mission group 10408 completed | A | mission completion |
| 550038 | First-time missions of mission group 10411 completed | A | mission completion |
| 550039 | First-time missions of mission group 10501 completed | A | mission completion |
| 550040 | First-time missions of mission group 10504 completed | A | mission completion |
| 550041 | First-time missions of mission group 10601 completed | A | mission completion |
| 550051 | First-time missions of mission group 10305 completed | A | mission completion |
| 550061 | First-time missions of mission group 10702 completed | A | mission completion |
| 550062 | First-time missions of mission group 10701 completed | A | mission completion |
| 550063 | First-time missions of mission group 10704 completed | A | mission completion |
| 550064 | First-time missions of mission group 10703 completed | A | mission completion |
| 550065 | First-time missions of mission group 10811 completed | A | mission completion |
| 550066 | First-time missions of mission group 10812 completed | A | mission completion |
| 550067 | First-time missions of mission group 10813 completed | A | mission completion |
| 550068 | First-time missions of mission group 10831 completed | A | mission completion |
| 550069 | First-time missions of mission group 10930 completed | A | mission completion |
| 550070 | First-time missions of mission group 10940 completed | A | mission completion |
| 550071 | First-time missions of mission group 10961 completed | A | mission completion |
| 550072 | First-time missions of mission group 10010 completed | A | mission completion |
| 550073 | First-time missions of mission group 10020 completed | A | mission completion |
| 550074 | First-time missions of mission group 10030 completed | A | mission completion |
| 550075 | First-time missions of mission group 11511 completed | A | mission completion |
| 550076 | First-time missions of mission group 11514 completed | A | mission completion |
| 550077 | First-time missions of mission group 11512 completed | A | mission completion |
| 550078 | First-time missions of mission group 11519 completed | A | mission completion |
| 550079 | First-time missions of mission group 11525 completed | A | mission completion |
| 550080 | First-time missions of mission group 11526 completed | A | mission completion |
| 550081 | First-time missions of mission group 11527 completed | A | mission completion |
| 550082 | First-time missions of mission group 11530 completed | A | mission completion |
| 550083 | First-time missions of mission group 11531 completed | A | mission completion |
| 550084 | First-time missions of mission group 11532 completed | A | mission completion |
| 550085 | First-time missions of mission group 11559 completed | A | mission completion |
| 550086 | First-time missions of mission group 11560 completed | A | mission completion |
| 550087 | First-time missions of mission group 11563 completed | A | mission completion |
| 550088 | First-time missions of mission group 11565 completed | A | mission completion |
| 550089 | First-time missions of mission group 11558 completed | A | mission completion |
| 550090 | First-time missions of mission group 11564 completed | A | mission completion |
| 551002 | First-time missions of mission group 10116 completed | A | mission completion |
| 551003 | First-time missions of mission group 10117 completed | A | mission completion |
| 551006 | First-time missions of mission group 10207 completed | A | mission completion |
| 551008 | First-time missions of mission group 10209 completed | A | mission completion |
| 551009 | First-time missions of mission group 10312 completed | A | mission completion |
| 551010 | First-time missions of mission group 10313 completed | A | mission completion |
| 551011 | First-time missions of mission group 10412 completed | A | mission completion |
| 551013 | First-time missions of mission group 10414 completed | A | mission completion |
| 551014 | First-time missions of mission group 10415 completed | A | mission completion |
| 551015 | First-time missions of mission group 10416 completed | A | mission completion |
| 551016 | First-time missions of mission group 10611 completed | A | mission completion |
| 551019 | First-time missions of mission group 10508 completed | A | mission completion |
| 551020 | First-time missions of mission group 10306 completed | A | mission completion |
| 551021 | First-time missions of mission group 10502 completed | A | mission completion |
| 551022 | First-time missions of mission group 10602 completed | A | mission completion |
| 551023 | First-time missions of mission group 10711 completed | A | mission completion |
| 551024 | First-time missions of mission group 10712 completed | A | mission completion |
| 551025 | First-time missions of mission group 10713 completed | A | mission completion |
| 551026 | First-time missions of mission group 10714 completed | A | mission completion |
| 551027 | First-time missions of mission group 10821 completed | A | mission completion |
| 551028 | First-time missions of mission group 10822 completed | A | mission completion |
| 551029 | First-time missions of mission group 10823 completed | A | mission completion |
| 551030 | First-time missions of mission group 10841 completed | A | mission completion |
| 551031 | First-time missions of mission group 10842 completed | A | mission completion |
| 551032 | First-time missions of mission group 10950 completed | A | mission completion |
| 551033 | First-time missions of mission group 10971 completed | A | mission completion |
| 551034 | First-time missions of mission group 10972 completed | A | mission completion |
| 551035 | First-time missions of mission group 10973 completed | A | mission completion |
| 551036 | First-time missions of mission group 10050 completed | A | mission completion |
| 551037 | First-time missions of mission group 10051 completed | A | mission completion |
| 551038 | First-time missions of mission group 10052 completed | A | mission completion |
| 551039 | First-time missions of mission group 10040 completed | A | mission completion |
| 552001 | First-time missions of mission group 10124 completed | A | mission completion |
| 552002 | First-time missions of mission group 10125 completed | A | mission completion |
| 552003 | First-time missions of mission group 10126 completed | A | mission completion |
| 552004 | First-time missions of mission group 10210 completed | A | mission completion |
| 552005 | First-time missions of mission group 10211 completed | A | mission completion |
| 552006 | First-time missions of mission group 10212 completed | A | mission completion |
| 552007 | First-time missions of mission group 10318 completed | A | mission completion |
| 552008 | First-time missions of mission group 10319 completed | A | mission completion |
| 552009 | First-time missions of mission group 10320 completed | A | mission completion |
| 552010 | First-time missions of mission group 10417 completed | A | mission completion |
| 552011 | First-time missions of mission group 10418 completed | A | mission completion |
| 552012 | First-time missions of mission group 10419 completed | A | mission completion |
| 552013 | First-time missions of mission group 10509 completed | A | mission completion |
| 552014 | First-time missions of mission group 10510 completed | A | mission completion |
| 552015 | First-time missions of mission group 10511 completed | A | mission completion |
| 552016 | First-time missions of mission group 10731 completed | A | mission completion |
| 552017 | First-time missions of mission group 10732 completed | A | mission completion |
| 552018 | First-time missions of mission group 10733 completed | A | mission completion |
| 552019 | First-time missions of mission group 10734 completed | A | mission completion |
| 552020 | First-time missions of mission group 10851 completed | A | mission completion |
| 552021 | First-time missions of mission group 10852 completed | A | mission completion |
| 552022 | First-time missions of mission group 10853 completed | A | mission completion |
| 552023 | First-time missions of mission group 10854 completed | A | mission completion |
| 552024 | First-time missions of mission group 10921 completed | A | mission completion |
| 552025 | First-time missions of mission group 10922 completed | A | mission completion |
| 552026 | First-time missions of mission group 10923 completed | A | mission completion |
| 552027 | First-time missions of mission group 10924 completed | A | mission completion |
| 552028 | First-time missions of mission group 10060 completed | A | mission completion |
| 552029 | First-time missions of mission group 10061 completed | A | mission completion |
| 552030 | First-time missions of mission group 10062 completed | A | mission completion |
| 552031 | First-time missions of mission group 10063 completed | A | mission completion |
| 553001 | First-time missions of mission group 10120 completed | A | mission completion |
| 553002 | First-time missions of mission group 10121 completed | A | mission completion |
| 553004 | First-time missions of mission group 10123 completed | A | mission completion |
| 553005 | First-time missions of mission group 10314 completed | A | mission completion |
| 553006 | First-time missions of mission group 10315 completed | A | mission completion |
| 553007 | First-time missions of mission group 10316 completed | A | mission completion |
| 553008 | First-time missions of mission group 10317 completed | A | mission completion |
| 553009 | First-time missions of mission group 10614 completed | A | mission completion |
| 553010 | First-time missions of mission group 10615 completed | A | mission completion |
| 553011 | First-time missions of mission group 10616 completed | A | mission completion |
| 553012 | First-time missions of mission group 10617 completed | A | mission completion |
| 553013 | First-time missions of mission group 10113 completed | A | mission completion |
| 553015 | First-time missions of mission group 10524 completed | A | mission completion |
| 553016 | First-time missions of mission group 10861 completed | A | mission completion |
| 553017 | First-time missions of mission group 10862 completed | A | mission completion |
| 553018 | First-time missions of mission group 10863 completed | A | mission completion |
| 553019 | First-time missions of mission group 10864 completed | A | mission completion |
| 553020 | First-time missions of mission group 10070 completed | A | mission completion |
| 553021 | First-time missions of mission group 10071 completed | A | mission completion |
| 553022 | First-time missions of mission group 10072 completed | A | mission completion |
| 553023 | First-time missions of mission group 10073 completed | A | mission completion |
| 1712 | Failed enhancements of item 240100001 aiming at +4 | A | enhancement failure |
| 1713 | Failed enhancements of item 240100001 aiming at +5 | A | enhancement failure |
| 1714 | Failed enhancements of item 240100001 aiming at +6 | A | enhancement failure |
| 1715 | Failed enhancements of item 240100001 aiming at +7 | A | enhancement failure |
| 1716 | Failed enhancements of item 240100001 aiming at +8 | A | enhancement failure |
| 1717 | Failed enhancements of item 240100001 aiming at +9 | A | enhancement failure |
| 1718 | Failed enhancements of item 240100001 aiming at +10 | A | enhancement failure |
| 1719 | Failed enhancements of item 240100001 aiming at +11 | A | enhancement failure |
| 1720 | Failed enhancements of item 240200001 aiming at +4 | A | enhancement failure |
| 1721 | Failed enhancements of item 240200001 aiming at +5 | A | enhancement failure |
| 1722 | Failed enhancements of item 240200001 aiming at +6 | A | enhancement failure |
| 1723 | Failed enhancements of item 240200001 aiming at +7 | A | enhancement failure |
| 1724 | Failed enhancements of item 240200001 aiming at +8 | A | enhancement failure |
| 1725 | Failed enhancements of item 240200001 aiming at +9 | A | enhancement failure |
| 1726 | Failed enhancements of item 240200001 aiming at +10 | A | enhancement failure |
| 1727 | Failed enhancements of item 240200001 aiming at +11 | A | enhancement failure |
| 1728 | Failed enhancements of item 240300001 aiming at +4 | A | enhancement failure |
| 1729 | Failed enhancements of item 240300001 aiming at +5 | A | enhancement failure |
| 1730 | Failed enhancements of item 240300001 aiming at +6 | A | enhancement failure |
| 1731 | Failed enhancements of item 240300001 aiming at +7 | A | enhancement failure |
| 1732 | Failed enhancements of item 240300001 aiming at +8 | A | enhancement failure |
| 1733 | Failed enhancements of item 240300001 aiming at +9 | A | enhancement failure |
| 1734 | Failed enhancements of item 240300001 aiming at +10 | A | enhancement failure |
| 1735 | Failed enhancements of item 240300001 aiming at +11 | A | enhancement failure |
| 1736 | Failed enhancements of item 240400001 aiming at +4 | A | enhancement failure |
| 1737 | Failed enhancements of item 240400001 aiming at +5 | A | enhancement failure |
| 1738 | Failed enhancements of item 240400001 aiming at +6 | A | enhancement failure |
| 1739 | Failed enhancements of item 240400001 aiming at +7 | A | enhancement failure |
| 1740 | Failed enhancements of item 240400001 aiming at +8 | A | enhancement failure |
| 1741 | Failed enhancements of item 240400001 aiming at +9 | A | enhancement failure |
| 1742 | Failed enhancements of item 240400001 aiming at +10 | A | enhancement failure |
| 1743 | Failed enhancements of item 240400001 aiming at +11 | A | enhancement failure |
| 1744 | Failed enhancements of item 240500001 aiming at +4 | A | enhancement failure |
| 1745 | Failed enhancements of item 240500001 aiming at +5 | A | enhancement failure |
| 1746 | Failed enhancements of item 240500001 aiming at +6 | A | enhancement failure |
| 1747 | Failed enhancements of item 240500001 aiming at +7 | A | enhancement failure |
| 1748 | Failed enhancements of item 240500001 aiming at +8 | A | enhancement failure |
| 1749 | Failed enhancements of item 240500001 aiming at +9 | A | enhancement failure |
| 1750 | Failed enhancements of item 240500001 aiming at +10 | A | enhancement failure |
| 1751 | Failed enhancements of item 240500001 aiming at +11 | A | enhancement failure |
| 1752 | Failed enhancements of item 240600001 aiming at +4 | A | enhancement failure |
| 1753 | Failed enhancements of item 240600001 aiming at +5 | A | enhancement failure |
| 1754 | Failed enhancements of item 240600001 aiming at +6 | A | enhancement failure |
| 1755 | Failed enhancements of item 240600001 aiming at +7 | A | enhancement failure |
| 1756 | Failed enhancements of item 240600001 aiming at +8 | A | enhancement failure |
| 1757 | Failed enhancements of item 240600001 aiming at +9 | A | enhancement failure |
| 1758 | Failed enhancements of item 240600001 aiming at +10 | A | enhancement failure |
| 1759 | Failed enhancements of item 240600001 aiming at +11 | A | enhancement failure |
| 1760 | Failed enhancements of item 240700001 aiming at +4 | A | enhancement failure |
| 1761 | Failed enhancements of item 240700001 aiming at +5 | A | enhancement failure |
| 1762 | Failed enhancements of item 240700001 aiming at +6 | A | enhancement failure |
| 1763 | Failed enhancements of item 240700001 aiming at +7 | A | enhancement failure |
| 1764 | Failed enhancements of item 240700001 aiming at +8 | A | enhancement failure |
| 1765 | Failed enhancements of item 240700001 aiming at +9 | A | enhancement failure |
| 1766 | Failed enhancements of item 240700001 aiming at +10 | A | enhancement failure |
| 1767 | Failed enhancements of item 240700001 aiming at +11 | A | enhancement failure |
| 1768 | Failed enhancements of item 240800001 aiming at +4 | A | enhancement failure |
| 1769 | Failed enhancements of item 240800001 aiming at +5 | A | enhancement failure |
| 1770 | Failed enhancements of item 240800001 aiming at +6 | A | enhancement failure |
| 1771 | Failed enhancements of item 240800001 aiming at +7 | A | enhancement failure |
| 1772 | Failed enhancements of item 240800001 aiming at +8 | A | enhancement failure |
| 1773 | Failed enhancements of item 240800001 aiming at +9 | A | enhancement failure |
| 1774 | Failed enhancements of item 240800001 aiming at +10 | A | enhancement failure |
| 1775 | Failed enhancements of item 240800001 aiming at +11 | A | enhancement failure |
| 1776 | Failed enhancements of item 240900001 aiming at +4 | A | enhancement failure |
| 1777 | Failed enhancements of item 240900001 aiming at +5 | A | enhancement failure |
| 1778 | Failed enhancements of item 240900001 aiming at +6 | A | enhancement failure |
| 1779 | Failed enhancements of item 240900001 aiming at +7 | A | enhancement failure |
| 1780 | Failed enhancements of item 240900001 aiming at +8 | A | enhancement failure |
| 1781 | Failed enhancements of item 240900001 aiming at +9 | A | enhancement failure |
| 1782 | Failed enhancements of item 240900001 aiming at +10 | A | enhancement failure |
| 1783 | Failed enhancements of item 240900001 aiming at +11 | A | enhancement failure |
| 1784 | Failed enhancements of item 241000001 aiming at +4 | A | enhancement failure |
| 1785 | Failed enhancements of item 241000001 aiming at +5 | A | enhancement failure |
| 1786 | Failed enhancements of item 241000001 aiming at +6 | A | enhancement failure |
| 1787 | Failed enhancements of item 241000001 aiming at +7 | A | enhancement failure |
| 1788 | Failed enhancements of item 241000001 aiming at +8 | A | enhancement failure |
| 1789 | Failed enhancements of item 241000001 aiming at +9 | A | enhancement failure |
| 1790 | Failed enhancements of item 241000001 aiming at +10 | A | enhancement failure |
| 1791 | Failed enhancements of item 241000001 aiming at +11 | A | enhancement failure |
| 2000 | Dragon Forge attempts |  | equipment refine |
| 2001 | Dragon Forge successes |  | equipment refine |
| 2002 | Dragon Forge failures | A | equipment refine |
| 8000 | Valley of Life and Death battles finished | A | battle finished |
| 8001 | Valley of Life and Death MVPs | A | battle finished as MVP |
| 10001 | Item 230120001 obtained | C | item added to the bag |
| 10002 | Item 230120002 obtained | C | item added to the bag |
| 10003 | Item 230120003 obtained | C | item added to the bag |
| 10004 | Item 230120004 obtained | C | item added to the bag |
| 10005 | Item 230120005 obtained | C | item added to the bag |
| 10006 | Item 230120006 obtained | C | item added to the bag |
| 10007 | Item 230120007 obtained | C | item added to the bag |
| 10008 | Item 230120008 obtained | C | item added to the bag |
| 10009 | Item 230120009 obtained | C | item added to the bag |
| 10010 | Item 230120010 obtained | C | item added to the bag |
| 10011 | Item 230120011 obtained | C | item added to the bag |
| 10012 | Item 230120012 obtained | C | item added to the bag |
| 10013 | Item 230120013 obtained | C | item added to the bag |
| 10014 | Item 230120014 obtained | C | item added to the bag |
| 10015 | Item 230120015 obtained | C | item added to the bag |
| 10016 | Item 230120016 obtained | C | item added to the bag |
| 10017 | Item 230120017 obtained | C | item added to the bag |
| 10018 | Item 230120018 obtained | C | item added to the bag |
| 10019 | Item 230120019 obtained | C | item added to the bag |
| 10020 | Item 230120020 obtained | C | item added to the bag |
| 10021 | Item 230120021 obtained | C | item added to the bag |
| 10022 | Item 230120022 obtained | C | item added to the bag |
| 10023 | Item 230120023 obtained | C | item added to the bag |
| 10024 | Item 230120024 obtained | C | item added to the bag |
| 10025 | Item 230120025 obtained | C | item added to the bag |
| 10026 | Item 230120026 obtained | C | item added to the bag |
| 10027 | Item 230120027 obtained | C | item added to the bag |
| 10028 | Item 230120101 obtained | C | item added to the bag |
| 10029 | Item 230120102 obtained | C | item added to the bag |
| 10030 | Item 230120103 obtained | C | item added to the bag |
| 10031 | Item 230120104 obtained | C | item added to the bag |
| 10032 | Item 230120105 obtained | C | item added to the bag |
| 10033 | Item 230120106 obtained | C | item added to the bag |
| 10034 | Item 230120107 obtained | C | item added to the bag |
| 10035 | Item 230120108 obtained | C | item added to the bag |
| 10036 | Item 230120109 obtained | C | item added to the bag |
| 10037 | Item 230120110 obtained | C | item added to the bag |
| 10038 | Item 230120111 obtained | C | item added to the bag |
| 10039 | Item 230120112 obtained | C | item added to the bag |
| 10040 | Item 230120113 obtained | C | item added to the bag |
| 10041 | Item 230120114 obtained | C | item added to the bag |
| 10042 | Item 230120115 obtained | C | item added to the bag |
| 10043 | Item 230120116 obtained | C | item added to the bag |
| 10044 | Item 230120117 obtained | C | item added to the bag |
| 10045 | Item 230120118 obtained | C | item added to the bag |
| 10046 | Item 230120119 obtained | C | item added to the bag |
| 10047 | Item 230120120 obtained | C | item added to the bag |
| 10048 | Item 230120121 obtained | C | item added to the bag |
| 10049 | Item 230120122 obtained | C | item added to the bag |
| 10050 | Item 230120123 obtained | C | item added to the bag |
| 10051 | Item 230120124 obtained | C | item added to the bag |
| 10052 | Item 230120125 obtained | C | item added to the bag |
| 10053 | Item 230120126 obtained | C | item added to the bag |
| 10054 | Item 230120127 obtained | C | item added to the bag |
| 10055 | Item 230120128 obtained | C | item added to the bag |
| 10056 | Item 230120129 obtained | C | item added to the bag |
| 10057 | Item 230120130 obtained | C | item added to the bag |
| 10058 | Item 230120131 obtained | C | item added to the bag |
| 10059 | Item 230120132 obtained | C | item added to the bag |
| 11001 | Closed training total level 168 reached | A | closed training attempt |
| 11301 | Dragon artifacts of grade 3 inherited | A | dragon artifact hole opened |
| 11302 | Dragon artifacts of grade 4 inherited | A | dragon artifact hole opened |
| 11303 | Dragon artifacts of grade 5 inherited | A | dragon artifact hole opened |
| 11401 | Dragon artifact enhance attempts (grade 3) | A | dragon artifact option change |
| 11402 | Dragon artifact enhance attempts (grade 4) | A | dragon artifact option change |
| 11403 | Dragon artifact enhance attempts (grade 5) | A | dragon artifact option change |
| 11501 | Disenchants of grade 2 items | A | item dismantle |
| 11502 | Disenchants of grade 3 items | A | item dismantle |
| 11503 | Disenchants of grade 4 items | A | item dismantle |
| 11504 | Disenchants of grade 5 items |  | item dismantle |
| 11505 | Disenchant uses |  | item dismantle |
| 50001 | see reason |  | skipped: which slot opening the row checks cannot be told (no referring row) |
| 50002 | see reason |  | skipped: which slot opening the row checks cannot be told (no referring row) |
| 50003 | see reason |  | skipped: which slot opening the row checks cannot be told (no referring row) |
| 50004 | see reason |  | skipped: which slot opening the row checks cannot be told (no referring row) |
| 44526 | Complete a Bicheon Castle Taphouse request 7 times | A | request quest completion, by the stage it was accepted in |
| 44527 | Complete an Arcadia Spirit Village request 10 times | A | request quest completion, by the stage it was accepted in |
| 44528 | Complete a Bullface Forest request 10 times | A | request quest completion, by the stage it was accepted in |
| 44529 | Complete a Recluse Valley request 4 times | A | request quest completion, by the stage it was accepted in |
| 44530 | Complete a Viperbeast Plain request 10 times | A | request quest completion, by the stage it was accepted in |
| 44531 | Complete a Sanctuary of Hydra request 10 times | A | request quest completion, by the stage it was accepted in |
| 44532 | Complete a Heaven's Way Peak Mid Level request 5 times | A | request quest completion, by the stage it was accepted in |
| 44533 | Complete a Heaven's Way Peak Upper Level request 4 times | A | request quest completion, by the stage it was accepted in |
| 44534 | Complete a [World 7] Redmoon Gorge 1F request 10 times | A | request quest completion, by the stage it was accepted in |
| 44535 | Complete a [World 7] Redmoon Gorge 2F request 11 times | A | request quest completion, by the stage it was accepted in |
| 44536 | Complete a [World 3] Nefariox Necropolis request 10 times | A | request quest completion, by the stage it was accepted in |
| 44537 | Complete a [World 4] Sabuk Town request 10 times | A | request quest completion, by the stage it was accepted in |
| 44538 | Complete a [World 3] Viperbeast Plain request 10 times | A | request quest completion, by the stage it was accepted in |
| 44539 | Complete a [World 6] Bicheon Town request 10 times | A | request quest completion, by the stage it was accepted in |
| 44540 | Complete a [World 6] Phantom Woods request 10 times | A | request quest completion, by the stage it was accepted in |
| 44541 | Complete a [Layer 1 World 1] Unseo Town request 4 times | A | request quest completion, by the stage it was accepted in |
| 44542 | Complete a [Layer 1 World 1] Seven Valleys Mountain request 9 times | A | request quest completion, by the stage it was accepted in |
| 44543 | Requests accepted in stage 110509030 completed |  | request quest completion, by the stage it was accepted in |
| 44544 | Requests accepted in stage 110509040 completed |  | request quest completion, by the stage it was accepted in |
| 44545 | Complete a [Layer 1 World 2] Nine Dragon Ice Field request 14 times | A | request quest completion, by the stage it was accepted in |
| 44546 | Requests accepted in stage 110510020 completed |  | request quest completion, by the stage it was accepted in |
| 44547 | Requests accepted in stage 110510030 completed |  | request quest completion, by the stage it was accepted in |
| 44548 | Requests accepted in stage 110510040 completed |  | request quest completion, by the stage it was accepted in |
| 44549 | Requests accepted in stage 110510050 completed |  | request quest completion, by the stage it was accepted in |
| 44553 | [Layer 1 World 3] Complete Unhae Village Requests 5 Times | A | request quest completion, by the stage it was accepted in |
| 44554 | [Layer 1 World 3] Complete Frozen Gorge 5 Times | A | request quest completion, by the stage it was accepted in |
| 20001 | Prayers at prayer 11 |  | NPC prayer |
| 20002 | Prayers at prayer 21 |  | NPC prayer |
| 20101 | Awakened items of type 2/1 |  | equipment awakening |
| 20102 | Awakened items of type 2/2 |  | equipment awakening |
| 20103 | Awakened items of type 2/3 |  | equipment awakening |
| 20104 | Awakened items of type 2/4 |  | equipment awakening |
| 20105 | Awakened items of type 2/5 |  | equipment awakening |
| 20106 | Awakened items of type 2/6 |  | equipment awakening |
| 20107 | Awakened items of type 3/1 |  | equipment awakening |
| 20108 | Awakened items of type 3/2 |  | equipment awakening |
| 20109 | Awakened items of type 3/3 |  | equipment awakening |
| 20110 | Awakened items of type 3/4 |  | equipment awakening |
| 20111 | Awakened items of type 4/1 |  | equipment awakening |
| 20112 | Awakened items of type 4/2 |  | equipment awakening |
| 20113 | Awakened items of type 4/3 |  | equipment awakening |
| 20114 | Awakened items of type 4/4 |  | equipment awakening |
| 20115 | Awakened items of type 20/1 |  | equipment awakening |
| 100316 | Clears of stages of type 140 |  | instance dungeon clear |
| 100317 | Missions (first-time and repeatable) completed in stage group 10070 | A | quest completion |
| 100318 | Missions (first-time and repeatable) completed in stage group 201004040 | A | quest completion |
| 100319 | Missions (first-time and repeatable) completed in stage group 110002010 | A | quest completion |
| 100320 | Missions (first-time and repeatable) completed in stage group 301031010 | A | quest completion |
| 100321 | Missions (first-time and repeatable) completed in stage group 110503060 | A | quest completion |
| 100322 | Missions completed in stage 12003 | A | quest completion |
| 100323 | Missions (first-time and repeatable) completed in stage group 110509000 | A | quest completion |
| 100324 | Missions (first-time and repeatable) completed in stage group 110510000 | A | quest completion |
| 100325 | Missions (first-time and repeatable) completed in stage group 110511000 | A | quest completion |
| 20116 | Awakened items of type 2/7 |  | equipment awakening |
| 30007 | Daily tasks completed |  | daily task turn-in |
| 30001 | Altar of Sublimation attempts, recipe 1 |  | Altar of Sublimation attempt |
| 30002 | Altar of Sublimation attempts, recipe 10 |  | Altar of Sublimation attempt |
| 30003 | Altar of Sublimation attempts, recipe 100 |  | Altar of Sublimation attempt |
| 30004 | Altar of Sublimation attempts, recipe 110 |  | Altar of Sublimation attempt |
| 30005 | Altar of Sublimation attempts, recipe 200 |  | Altar of Sublimation attempt |
| 30006 | Altar of Sublimation attempts, recipe 210 |  | Altar of Sublimation attempt |
| 6001 | Arena matches won | A | an Arena match decided, for the winners who played to the end |
| 6002 | Arena matches lost |  | an Arena match decided, for the losers who played to the end |
| 6003 | Arena matches played to the end |  | an Arena match over (win, loss or draw), for every fighter still in it |
| 12401 | Competitive Raids played | A | a Competitive Raid result, for every raider inside |
| 12402 | Competitive Raids won |  | a Competitive Raid result, for the winning team |
| 12403 | Durcas Subjugation raids played |  | a Competitive Raid result (raid 110010), for every raider inside |
| 12404 | Durcas Subjugation raids won | A | a Competitive Raid result (raid 110010), for the winning team |
| 12405 | Magic Square Suppression Operation raids played |  | a Competitive Raid result (raid 110020), for every raider inside |
| 12406 | Magic Square Suppression Operation raids won | A | a Competitive Raid result (raid 110020), for the winning team |
| 12407 | Objects of gather type 3 gathered in stages of type 150 |  | gathering finished |
| 301 | Highest power score reached | A | stat refresh |
| 1901 | Divine Chart pieces restored (piece group 1) | A | piece restore success |
| 1902 | Divine Chart pieces restored (piece group 2) |  | piece restore success |
| 20117 | Awakened items of type 2/8 |  | equipment awakening |
| 600001 | Grade 3 monsters killed in stage 201004043 | A | monster kill (killer) |
| 600002 | Grade 3 monsters killed in stage 10093 | A | monster kill (killer) |
| 600003 | Objects of gather type 5 gathered (yielding currency 12) | A | gathering finished |
| 600004 | Objects of gather type 1 gathered | A | gathering finished |
| 600005 | Objects of gather type 2 gathered | A | gathering finished |
| 600006 | Objects of gather type 4 gathered | A | gathering finished |

Counters the fame quests use that the play-data table does not list:

| Id | Meaning | Referenced by | Counted on |
|---:|---|---|---|
| 3801 | Players killed while chaotic (sinners) | F | player killed by the player while the victim carried a chaotic PK grade |
| 3603 | Wanted players killed (bounty targets) | F | player killed by the player while the victim was on the wanted list |
| 4404 | Daily tasks completed (quest type 4) | F | daily task turn-in |
| 2305 | NPC item exchanges | F | NPC item exchange |
| 4509 | Unused fame quest | F | skipped: the fame quest is marked unused |

## Mystery (relation) quests

The Mystery counters (quests of type 5 completed, 4405; episodes finished, 100050-100060) are fed by the Mystery
quests themselves:

- Every QUEST_RELATION RelationId is one quest; its rows, in RelationQuestStep order, are its steps. The quest is taken,
  tracked, listed (relation quest data) and finished under the RelationId. The protocol only names "an index"; the
  RelationId is used because the episode rewards (QUEST_RELATION_REWARD.RelationIDGroup) and the open conditions name
  relation quests by it, while the per-row Name values only number the steps.
- A relation quest is taken with the side-quest accept (quest type 5), answered with GAME_CLIENT_ADD_RELATION_QUEST,
  progressed by the same mission objectives as any quest, turned in step by step, and ended with
  GAME_CLIENT_ENDQUEST_RELATION carrying its rewards (per-class reward items give the character its class entry).
- It can be taken once its first step's open condition holds: none (0), another relation quest finished (1) or a mission
  finished (3) or a request quest finished (2, named RequestId + RequestIndex; see docs/request-quests.md).
- An episode reward (QUEST_RELATION_REWARD) is paid once, after every relation quest of the episode is finished; the
  claim is stored per reward, counted once on the episode's counter, and the claimed episodes are listed with the
  relation quest data.
