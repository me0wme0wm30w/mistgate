
namespace Mistgate.Game.Combat.Monsters;

/// <summary>
/// Monster state sent in APPEAR_NPC / SYNCNPC.state: the client's <c>EFSM_TYPE</c> (all 32 names resolved from the client
/// UEnum; not <c>E_ACTION_STATE</c>, which the NPC sync path never uses). The client's NpcSetState handles 1 Init, 2 Idle
/// (walks to dest_pos when far), 3 Walk / 4 Move / 7 Trace (navigate to dest_pos), 6 Die, 16 Stun, 22 Sleep, 23 Awake,
/// 25 ComeBack and 31 Fear; every other value (5 Attack included, attacks come through ATTACK_NPC) is ignored.
/// APPEAR_NPC maps a wire 0 to Init (or Sleep for sleeping monster data).
/// </summary>
public enum MonsterActionState
{
    None = 0,
    Init = 1,
    Idle = 2,
    Walk = 3,
    Move = 4,
    Attack = 5,
    Die = 6,
    Trace = 7,
    RunAway = 8,
    Roll = 9,
    Ride = 10,
    NormalAttack = 11,
    Skill = 12,
    AirWalk = 13,
    Gather = 14,
    Hit = 15,
    Stun = 16,
    Taunt = 17,
    Lapidification = 18,
    PushPull = 19,
    CliffMove = 20,
    Turn = 21,
    Sleep = 22,
    Awake = 23,
    Warp = 24,
    ComeBack = 25,
    AutoAirWalk = 26,
    CcSleep = 27,
    AutoMove = 28,
    ChangePos = 29,
    Emote = 30,
    Fear = 31,
}
