namespace Mistgate.Game.Party;

/// <summary>Per-character "notify me about new parties for this stage type" toggle (CLIENT_WORLD_SET_PARTY_ALARM).</summary>
public sealed class PartyAlarm
{
    public uint TargetStageType { get; init; }
    public bool IsGuild { get; init; }
    public bool IsOn { get; set; }
    public ulong LastPartyUid { get; set; }
    public bool IsNew { get; set; }
}
