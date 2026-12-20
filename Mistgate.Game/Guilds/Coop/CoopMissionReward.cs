namespace Mistgate.Game.Guilds.Coop;

/// <summary>
/// One MissionRewardTypeN/IdN/CountN slot of a cooperative mission: type 1 money, 2 item, 3 coop points for the guild.
/// </summary>
public sealed record CoopMissionReward(int Type, int Id, long Count)
{
    public const int TypeCoopPoint = 3;

    public bool IsCoopPoint => Type == TypeCoopPoint;
}
