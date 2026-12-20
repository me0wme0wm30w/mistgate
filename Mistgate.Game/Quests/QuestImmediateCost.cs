namespace Mistgate.Game.Quests;

/// <summary>
/// What instantly completing one quest costs: <see cref="CostCount"/> items of ITEM.UseId <see cref="CostUseId"/>
/// (ImmediatelyCompleteCostType 2, the only cost type the tables use), counted on the daily limit of its quest type.
/// </summary>
public sealed record QuestImmediateCost(int QuestType, int CostUseId, int CostCount);
