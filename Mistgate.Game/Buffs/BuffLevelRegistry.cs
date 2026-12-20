using Mistgate.Game.Combat;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.Buffs;

/// <summary>
/// Buffs whose level is raised and lowered in place (content that grows a buff level by level, such as the Dead Valley
/// stat beads): the level is capped at the buff's BuffOverlap (when it has one), a level of 0 or less removes the buff,
/// and every change is shown with GAME_CLIENT_ATTACH_BUFF (GAME_CLIENT_DETACH_BUFF on removal) and refreshes the stats.
/// </summary>
public sealed class BuffLevelRegistry(
    BuffDataRegistry defs,
    BuffStateRegistry state,
    BuffAttachRegistry attach,
    BuffDetachRegistry detach,
    BuffBroadcastRegistry broadcast)
{
    /// <summary>Current level of the buff on the entity; 0 when it is not active.</summary>
    public int Level(AoiKey key, int buffId) => state.List(key).FirstOrDefault(buff => buff.Id == buffId)?.Level ?? 0;

    /// <summary>Highest level the buff can reach (its BuffOverlap; unlimited without one).</summary>
    public int MaxLevel(int buffId) => defs.Def(buffId) is { MaxStacks: > 0 } buffDef ? buffDef.MaxStacks : int.MaxValue;

    /// <summary>Set the buff to <paramref name="level"/> (capped); returns the level it now has (0 = removed).</summary>
    public async Task<int> SetLevelAsync(AoiKey key, int buffId, int level)
    {
        level = Math.Min(level, MaxLevel(buffId));
        if (level <= 0)
        {
            await detach.DetachAsync(key, buffId);
            return 0;
        }

        var holder = state.Holder(key);
        ActiveBuff? active;
        lock (holder)
        {
            active = holder.Buffs.GetValueOrDefault(buffId);
            if (active is not null)
            {
                active.Level = level;
            }
        }

        if (active is null)
        {
            var attached = await attach.AttachAsync(key, buffId, level, roll: false);
            return attached.Buff?.Level ?? 0;
        }

        await AnnounceAsync(key, holder, active);

        return level;
    }

    private async Task AnnounceAsync(AoiKey key, BuffHolder holder, ActiveBuff buff)
    {
        var view = new _packet_s_attach_buff
        {
            Type = key.EntityType,
            Uid = key.Uid,
            AttachBuffInfo = BuffViewRegistry.View(buff, DateTime.UtcNow),
        };
        await broadcast.SendAboutAsync(key, holder, PacketType.GameClientAttachBuff, view);

        if (key.EntityType == EntityTypes.User && buff.Def.HasStats)
        {
            state.MarkStatsDirty((long)key.Uid);
        }
    }
}
