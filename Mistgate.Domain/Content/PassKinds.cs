namespace Mistgate.Domain.Content;

/// <summary>ContentProgress kinds used by one pass family (battle pass or event pass).</summary>
public sealed record PassKinds(string Pass, string Mission, string Reward)
{
    public static readonly PassKinds Battle = new(
        ContentKinds.BattlePass,
        ContentKinds.BattlePassMission,
        ContentKinds.BattlePassReward);

    public static readonly PassKinds Event = new(
        ContentKinds.EventPass,
        ContentKinds.EventPassMission,
        ContentKinds.EventPassReward);
}
