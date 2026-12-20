
namespace Mistgate.Game.Combat;

/// <summary>
/// Attacker / defender pair of a hit: picks the SYSTEM_DATA amplify clamp (Per_PvP_*, Per_UserToMonster_*, Per_UserToBoss_*,
/// Per_MonsterToUser_*, Per_BossToUser_*, Per_MonsterToMonster_*, Per_MonsterToBoss_* Min/MaxAmplify).
/// </summary>
public enum DamageContext
{
    PvP,
    UserToMonster,
    UserToBoss,
    MonsterToUser,
    BossToUser,
    MonsterToMonster,
    MonsterToBoss,
}
