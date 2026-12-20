using Google.Protobuf;
using Mistgate.Game.Combat;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.Bosses;

/// <summary>
/// What players are told about scheduled bosses: GAME_CLIENT_BOSS_SPAWN / BOSS_DESPAWN to everyone playing on the
/// boss's world when it appears / is gone, and for a row with an alarm the WORLD_EVENT_NOTIFY title and message
/// (AlarmRangeValue 1: the boss's world, 2: every world) plus the widget line as a system message.
/// </summary>
public static class BossAnnouncements
{
    public static async Task AppearedAsync(WorldService world, ScheduledBoss boss)
    {
        var schedule = boss.Schedule;
        var sameWorld = SameWorld(world, boss);

        var spawn = new GAME_CLIENT_BOSS_SPAWN { BossTid = (uint)schedule.BossId };
        await SendAsync(sameWorld, PacketType.GameClientBossSpawn, spawn);

        if (schedule.Alarm is not { } alarm)
        {
            return;
        }

        var listeners = alarm.Range == BossAlarm.EveryWorldRange ? world.Online.ToList() : sameWorld;

        var notify = new GAME_CLIENT_WORLD_EVENT_NOTIFY
        {
            EventStageId = schedule.StageId,
            EventType = schedule.TimelineType,
            EventValue = schedule.BossId,
            TitleStingId = alarm.TitleStringId,
            MessageStringId = alarm.MessageStringId,
            EventState = 1,
        };
        await SendAsync(listeners, PacketType.GameClientWorldEventNotify, notify);

        if (alarm.WidgetStringId > 0)
        {
            var widget = new GAME_CLIENT_SYSTEM_MESSAGE { MessageStringId = alarm.WidgetStringId };
            await SendAsync(listeners, PacketType.GameClientSystemMessage, widget);
        }
    }

    public static Task EndedAsync(WorldService world, ScheduledBoss boss)
    {
        var despawn = new GAME_CLIENT_BOSS_DESPAWN { BossTid = (uint)boss.Schedule.BossId };

        return SendAsync(SameWorld(world, boss), PacketType.GameClientBossDespawn, despawn);
    }

    /// <summary>Players whose world shows them this boss's zone for its stage.</summary>
    private static List<PlayerEntity> SameWorld(WorldService world, ScheduledBoss boss) =>
        world.Online
            .Where(player => world.ZoneUidOf(player.PlayWorldId, boss.Schedule.StageId) == boss.Zone.Uid)
            .ToList();

    private static async Task SendAsync(IEnumerable<PlayerEntity> players, PacketType id, IMessage message)
    {
        foreach (var player in players)
        {
            await player.SendToAsync(id, message);
        }
    }
}
