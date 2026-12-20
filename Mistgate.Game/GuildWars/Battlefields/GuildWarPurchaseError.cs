namespace Mistgate.Game.GuildWars.Battlefields;

/// <summary>Why a war monster purchase (siege weapon, plunder trap) failed; each war maps it to its own PacketError.</summary>
public enum GuildWarPurchaseError
{
    None = 0,
    InvalidRequest,
    AlreadyExists,
    Processing,
    Cooldown,
    BattleEnding,
    NotEnoughMoney,
}
