using Mistgate.Game.Guilds;
using Mistgate.Protocol;

namespace Mistgate.Game.GuildWars.Battlefields;

/// <summary>
/// Watcher trace (siege and sabuk): a guild commander (master, vice master or a grade with the war right) follows one of
/// the fighters of its own side on a running battlefield. The target must be on that battlefield and alive; its position
/// is then pushed until the trace ends (<see cref="GuildWarWatcherRegistry"/>).
/// </summary>
public sealed class GuildWarWatcherService(
    GuildWarRegistry registry,
    GuildWarWatcherRegistry traces,
    GuildService guilds)
{
    /// <summary>Start tracing <paramref name="userName"/> in a <paramref name="kind"/> battle: the error, and the target's view.</summary>
    public async Task<(PacketError Error, _siege_watcher_trace_user_info Info)> TraceAsync(
        long? callerId,
        GuildWarKind kind,
        string userName)
    {
        var target = await guilds.CharacterByNameAsync(userName);
        var info = new _siege_watcher_trace_user_info { UserUid = (ulong)(target?.Id ?? 0) };

        if (target is null)
        {
            return (PacketError.GuildNotExistUser, info);
        }

        if (await guilds.MineAsync(callerId) is not (var guild, var member))
        {
            return (PacketError.GuildNotMember, info);
        }

        if (!guilds.Can(member, "Can_War") && member.Grade > GuildService.GradeVice)
        {
            return (PacketError.SiegeWatcherTraceFailByInvalidGrade, info);
        }

        var battle = registry.BattleOf(target.Id);
        if (battle is null || battle.Kind != kind || !IsRunning(battle)
            || !battle.Zone.Players.TryGetValue(target.Id, out var player)
            || !await SameSideAsync(battle, guild.Id, target.Id))
        {
            return (PacketError.SiegeWatcherTraceFailByTargetNotInZone, info);
        }

        if (player.Hp <= 0)
        {
            return (PacketError.SiegeWatcherTraceFailByTargetIsDie, info);
        }

        info.TraceUserStatus = GuildWarWatcherRegistry.StatusAlive;
        info.CurPos = player.Position;
        traces.Track(callerId!.Value, target.Id, battle);
        traces.Start();

        return (PacketError.None, info);
    }

    /// <summary>The commander stops tracing.</summary>
    public void Stop(long? callerId)
    {
        if (callerId is { } watcherId)
        {
            traces.Stop(watcherId);
        }
    }

    private static bool IsRunning(GuildWarBattle battle) =>
        battle.Phase is GuildWarPhase.Ready or GuildWarPhase.Battle;

    /// <summary>Same guild, or (siege, plunder) the same camp.</summary>
    private async Task<bool> SameSideAsync(GuildWarBattle battle, long callerGuildId, long targetId)
    {
        var targetGuildId = (await guilds.MemberAsync(targetId))?.GuildId ?? 0;
        if (targetGuildId == 0)
        {
            return false;
        }

        if (targetGuildId == callerGuildId)
        {
            return true;
        }

        var camp = battle.CampOf(callerGuildId);

        return camp != 0 && camp == battle.CampOf(targetGuildId);
    }
}
