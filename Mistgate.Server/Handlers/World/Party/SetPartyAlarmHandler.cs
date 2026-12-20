using Mistgate.Game.Party;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Party;

/// <summary>CLIENT_WORLD_SET_PARTY_ALARM -> stores the caller's new-party alarm for a stage type.</summary>
[Packet(PacketType.ClientWorldSetPartyAlarm)]
public sealed class SetPartyAlarmHandler(PartyRegistry parties) : PacketHandler<CLIENT_WORLD_SET_PARTY_ALARM>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_WORLD_SET_PARTY_ALARM req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return Task.CompletedTask;

        var alarms = parties.AlarmsOf(characterId);
        var alarm = alarms.GetOrAdd(
            (req.TargetStageType, req.IsGuild),
            key => new PartyAlarm { TargetStageType = key.StageType, IsGuild = key.Guild });

        alarm.IsOn = req.IsOn;
        if (!req.IsOn)
        {
            alarm.IsNew = false;
        }

        return Task.CompletedTask;
    }
}
