using Mistgate.Game.Party;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Party;

/// <summary>
/// CLIENT_WORLD_GET_PARTY_ALARM -> WORLD_CLIENT_GET_PARTY_ALARM: the caller's party alarms (new-party flags are cleared
/// once read).
/// </summary>
[Packet(PacketType.ClientWorldGetPartyAlarm)]
public sealed class GetPartyAlarmHandler(PartyRegistry parties) : PacketHandler<CLIENT_WORLD_GET_PARTY_ALARM>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GET_PARTY_ALARM req)
    {
        var reply = new WORLD_CLIENT_GET_PARTY_ALARM();

        if (ctx.Session.CharacterId is { } characterId)
        {
            var activeAlarms = parties.AlarmsOf(characterId).Values.Where(alarm => alarm.IsOn);
            foreach (var alarm in activeAlarms)
            {
                reply.PartyAlarmInfo.Add(new _party_alarm_info
                {
                    TargetStageType = alarm.TargetStageType,
                    LastPartyUid = alarm.LastPartyUid,
                    IsNewAlarm = alarm.IsNew,
                    IsGuildParty = alarm.IsGuild,
                });
                alarm.IsNew = false;
            }
        }

        await ctx.SendAsync(PacketType.WorldClientGetPartyAlarm, reply);
    }
}
