using Mistgate.Game.World;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Minion;

/// <summary>
/// CLIENT_GAME_ATTACK_MINION: an attack by the player's minion (summon). The client has no reply id for minion attacks
/// (GAME_CLIENT_ATTACK_MINION is not received), so it is shown to observers as a regular attack by the owner.
/// </summary>
[Packet(PacketType.ClientGameAttackMinion)]
public sealed class AttackMinionHandler(WorldService world) : PacketHandler<_packet_c_attack_minion>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_attack_minion req)
    {
        if (ctx.Session.CharacterId is not { } characterId || world.Find(characterId) is not { } owner) return;

        var attack = new _packet_s_attack
        {
            Uid = (ulong)characterId,
            State = req.State,
            Skill = req.Skill,
            AttackId = req.AttackId,
            LocStart = req.LocStart,
            LocEnd = req.LocEnd,
            CurSkillStep = req.CurSkillStep,
        };
        attack.Targets.AddRange(req.Targets);

        await world.BroadcastAsync(owner, PacketType.GameClientAttack, attack);
    }
}
