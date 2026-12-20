using Mistgate.Domain.Quests;
using Mistgate.GameData.Quests;
using Mistgate.Protocol;

namespace Mistgate.Game.Quests;

/// <summary>
/// A completed quest step (QuestService.CompleteAsync): the finished quest, the character's level/exp after its
/// rewards, the currency and item changes to report, and the next step started (null when the chain ended).
/// </summary>
public sealed record QuestEndResult(
    QuestDef Quest,
    int Level,
    ulong Exp,
    List<_cost_info> Costs,
    List<_character_inven_item> RewardItems,
    CharacterQuest? Next);
