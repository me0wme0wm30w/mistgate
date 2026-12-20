using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.Buffs;

/// <summary>
/// Wire views of active buffs (_buff_info, GAME_CLIENT_BUFF_LIST; also carried by APPEAR_USER / APPEAR_NPC).
/// </summary>
public sealed class BuffViewRegistry(BuffStateRegistry state)
{
    public static _buff_info View(ActiveBuff buff, DateTime now)
    {
        var view = new _buff_info
        {
            BuffId = buff.Id,
            BuffLevel = buff.Level,
            StackCount = buff.Stacks,
            BuffLeftTime = buff.LeftSeconds(now),
            BuffOwnerType = buff.OwnerType,
            BuffOwnerUid = buff.OwnerUid,
            IsInfinite = buff.Infinite,
            AttachSkillAttackId = buff.AttackId,
        };

        foreach (var effect in buff.Def.Effects)
        {
            AddEffect(view, buff, effect);
        }

        return view;
    }

    public IReadOnlyList<_buff_info> Views(AoiKey key)
    {
        var now = DateTime.UtcNow;

        return state.List(key)
            .Where(buff => buff.Infinite || buff.EndsAt > now)
            .Select(buff => View(buff, now))
            .ToList();
    }

    public _packet_s_buff_list ListPacket(AoiKey key)
    {
        var buffList = new _packet_s_buff_list { Type = key.EntityType, Uid = key.Uid };
        buffList.BuffList.AddRange(Views(key));

        return buffList;
    }

    private static void AddEffect(_buff_info view, ActiveBuff buff, BuffEffect effect)
    {
        var value = (int)Math.Clamp(buff.ValueOf(effect), int.MinValue, int.MaxValue);

        switch (effect.Type)
        {
            case BuffIndexType.Status:
                view.BuffStatInfo.Add(new _stat_info { AttributeType = effect.Index, AttributeValue = value });
                break;

            case BuffIndexType.Effect:
                view.BuffEffectInfo.Add(new _buff_effect_info { BuffEffectType = effect.Index, BuffEffectValue = value });
                break;

            default:
                view.BuffSpecialEffectInfo.Add(new _buff_special_effect_info
                {
                    BuffSpecialEffectType = effect.Index,
                    BuffIndex = buff.Id,
                    BuffSpecialEffectValue = value,
                    BuffSpecialEffectValueEx = (int)effect.ValueEx,
                });
                break;
        }
    }
}
