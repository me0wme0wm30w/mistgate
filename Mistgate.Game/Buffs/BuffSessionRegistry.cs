using Mistgate.Game.Combat;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.Buffs;

/// <summary>
/// A player's buffs across logins and zone changes: reload on a new session, KeepType_StageOut 0 removal on a warp, the full
/// GAME_CLIENT_BUFF_LIST on every zone enter, save + holder clean-up on leave / disconnect.
/// </summary>
public sealed class BuffSessionRegistry(
    BuffStateRegistry state,
    BuffPersistenceRegistry persistence,
    BuffViewRegistry views,
    BuffClockRegistry clock)
{
    /// <summary>
    /// WorldService.EnterAsync hook. A new session (login) reloads the saved buffs; the same session (warp) drops the buffs that
    /// do not survive a stage change. Then the full GAME_CLIENT_BUFF_LIST goes to the player.
    /// </summary>
    public async Task OnPlayerEnteredAsync(PlayerEntity player, Zone zone)
    {
        var key = BuffRegistry.Player(player.CharacterId);
        var holder = state.Holder(key);

        var newLogin = !ReferenceEquals(holder.Session, player.Session) || !holder.Loaded;
        if (newLogin)
        {
            await BeginSessionAsync(player, key, holder);
        }
        else if (holder.StageId != zone.StageId || holder.ZoneUid != zone.Uid)
        {
            DropStageOut(player, holder);
        }

        holder.ZoneUid = zone.Uid;
        holder.StageId = zone.StageId;
        holder.Left = false;

        await player.SendToAsync(PacketType.GameClientBuffList, views.ListPacket(key));
        clock.StartLoop();
    }

    /// <summary>WorldService.LeaveAsync hook: save the logout-surviving buffs.</summary>
    public async Task OnPlayerLeftAsync(PlayerEntity player)
    {
        await persistence.PersistAsync(player.CharacterId);
        state.ForgetStats(player.CharacterId);

        var key = BuffRegistry.Player(player.CharacterId);
        if (!state.TryGet(key, out var holder) || !ReferenceEquals(holder.Session, player.Session))
        {
            return;
        }

        holder.Left = true;
        if (holder.SessionClosed)
        {
            state.Remove(key, holder);
        }
    }

    /// <summary>
    /// New login: fresh holder state, drop it once the session closed and the player left, reload the saved buffs.
    /// </summary>
    private async Task BeginSessionAsync(PlayerEntity player, AoiKey key, BuffHolder holder)
    {
        lock (holder)
        {
            holder.Buffs.Clear();
        }

        holder.Session = player.Session;
        holder.Loaded = true;
        holder.SessionClosed = false;

        var session = player.Session;
        session.Closed += closed =>
        {
            if (!ReferenceEquals(holder.Session, session))
            {
                return;
            }

            holder.SessionClosed = true;
            if (holder.Left)
            {
                state.Remove(key, holder);
            }
        };

        await persistence.LoadAsync(player.CharacterId, holder);
        state.MarkStatsDirty(player.CharacterId);
    }

    /// <summary>
    /// Same session, other stage / zone: the buffs without KeepType_StageOut go (no detach packets; the list follows).
    /// </summary>
    private void DropStageOut(PlayerEntity player, BuffHolder holder)
    {
        List<ActiveBuff> gone;
        lock (holder)
        {
            gone = holder.Buffs.Values.Where(buff => !buff.Def.KeepOnStageOut).ToList();

            foreach (var buff in gone)
            {
                holder.Buffs.Remove(buff.Id);
            }
        }

        if (gone.Any(buff => buff.Def.HasStats))
        {
            state.MarkStatsDirty(player.CharacterId);
        }
    }
}
