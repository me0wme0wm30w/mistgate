namespace Mistgate.Game.Rewards;

/// <summary>One character's "received in this area" record as saved: its zone, currencies, items and EXP.</summary>
public sealed record SavedZoneLoot(
    long CharacterId,
    long ZoneUid,
    Dictionary<int, long> Costs,
    Dictionary<int, int> Items,
    long Exp);
