using Google.Protobuf;
using Mistgate.Game.Combat;
using Mistgate.Protocol;

namespace Mistgate.Game.World;

/// <summary>Which entity a zone broadcast is about (so it only goes to the players that can see it).</summary>
public static class AoiMessages
{
    /// <summary>Subject of a known entity packet; null = not entity-bound (sent zone-wide).</summary>
    public static AoiKey? SubjectOf(IMessage message) => message switch
    {
        _packet_s_appearNpc appear => new AoiKey(appear.Type == 0 ? EntityTypes.Monster : appear.Type, appear.Uid),
        _packet_s_syncNpc sync => new AoiKey(sync.Type == 0 ? EntityTypes.Monster : sync.Type, sync.NpcUid),
        _packet_s_attackNpc attack => new AoiKey(EntityTypes.Monster, attack.NpcUid),
        _packet_s_disappear_entity disappear => new AoiKey(disappear.EntityType, disappear.Uid),
        _packet_s_struck struck => new AoiKey(struck.Type, struck.Uid),
        _packet_s_appearUser appearUser => new AoiKey(EntityTypes.User, appearUser.Uid),
        _packet_s_appearUser_dead_valley valley => new AoiKey(EntityTypes.User, valley.PacketSAppearUser.Uid),
        _packet_s_syncUser syncUser => new AoiKey(EntityTypes.User, syncUser.Uid),
        _packet_s_attach_buff attach => new AoiKey(attach.Type, attach.Uid),
        _packet_s_detach_buff detach => new AoiKey(detach.Type, detach.Uid),
        _packet_s_change_info change when change.Type > 0 => new AoiKey(change.Type, change.Uid),
        GAME_CLIENT_BUFF_ATTACK_STRUCK buffStruck => new AoiKey(buffStruck.TargetType, buffStruck.TargetUid),
        _packet_s_pk_assault assault => new AoiKey(EntityTypes.User, assault.Uid),
        _packet_s_pk_grade_update grade => new AoiKey(EntityTypes.User, grade.Uid),
        _packet_s_appear_totem totem => new AoiKey(EntityTypes.Totem, totem.TotemUid),
        _packet_s_attack_totem totemAttack => new AoiKey(EntityTypes.Totem, totemAttack.TotemUid),
        _ => null,
    };
}
