namespace Mistgate.Game.Quests;

/// <summary>
/// An active MoveTo/ArrivePos* mission of a character: arrive within <see cref="Radius"/> cm of (X, Y).
/// </summary>
public sealed record QuestArrivalTarget(int QuestIndex, int StageId, float X, float Y, float Radius);
