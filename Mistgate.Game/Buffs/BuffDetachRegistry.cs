using Mistgate.Game.Combat;
using Mistgate.Game.World;

namespace Mistgate.Game.Buffs;

/// <summary>
/// Removes buffs (GAME_CLIENT_DETACH_BUFF): by id, on death (KeepType_Die 0) and when a monster leaves the simulation.
/// </summary>
public sealed class BuffDetachRegistry(BuffStateRegistry state, BuffBroadcastRegistry broadcast)
{
    /// <summary>Remove a buff (GAME_CLIENT_DETACH_BUFF). Returns false when it was not active.</summary>
    public async Task<bool> DetachAsync(AoiKey key, int buffId)
    {
        if (!state.TryGet(key, out var holder))
        {
            return false;
        }

        ActiveBuff? gone;
        lock (holder)
        {
            if (!holder.Buffs.Remove(buffId, out gone))
            {
                return false;
            }
        }

        await broadcast.SendDetachAsync(key, holder, buffId);
        state.MarkChanged(key, gone);

        return true;
    }

    /// <summary>Death: remove every buff without KeepType_Die (players and monsters).</summary>
    public async Task OnDiedAsync(AoiKey key)
    {
        state.ClearDisable(key);
        if (!state.TryGet(key, out var holder))
        {
            return;
        }

        if (key.EntityType == EntityTypes.Monster)
        {
            // The body goes away with its buffs.
            state.Remove(key);

            return;
        }

        List<ActiveBuff> gone;
        lock (holder)
        {
            gone = holder.Buffs.Values.Where(buff => !buff.Def.KeepOnDie).ToList();

            foreach (var buff in gone)
            {
                holder.Buffs.Remove(buff.Id);
            }
        }

        foreach (var buff in gone)
        {
            await broadcast.SendDetachAsync(key, holder, buff.Id);
            state.MarkChanged(key, buff);
        }
    }

    /// <summary>A monster left the simulation (despawn / instance destroyed).</summary>
    public void ForgetMonster(ulong monsterUid)
    {
        state.Remove(BuffRegistry.Monster(monsterUid));
        state.ClearDisable(BuffRegistry.Monster(monsterUid));
    }
}
