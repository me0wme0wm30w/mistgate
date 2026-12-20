using Mistgate.Domain.Content;
using Mistgate.Game.Passes;
using Mistgate.Game.Rewards;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.EventPass;

/// <summary>
/// CLIENT_GAME_CHARACTER_EVENT_PASS_MISSION_CLEAR {RequestEventPassIdList} -> marks event pass missions cleared
/// -> GAME_CLIENT_CHARACTER_EVENT_PASS_MISSION_CLEAR_DATA.
/// </summary>
[Packet(PacketType.ClientGameCharacterEventPassMissionClear)]
public sealed class CharacterEventPassMissionClearHandler(PassService passes)
    : PacketHandler<CLIENT_GAME_CHARACTER_EVENT_PASS_MISSION_CLEAR>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_EVENT_PASS_MISSION_CLEAR req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var (result, bag, info) = await passes.ClearAsync(
            characterId,
            PassService.Event,
            req.RequestEventPassIdList,
            direct: false,
            eventPass: true);
        if (result != 0)
        {
            ctx.Log.LogDebug("event pass clear failed: {Result}", result);
        }

        var dates = await passes.EventDatesAsync(characterId);
        var current = dates.FirstOrDefault(date => info is not null && date.EventPassUserEventId == info.Int("Id"))
            ?? dates.FirstOrDefault();
        var week = info is null ? (Order: 1, MissionGroupId: 0, Start: 0L, End: 0L) : passes.Week(info);

        var reply = new GAME_CLIENT_CHARACTER_EVENT_PASS_MISSION_CLEAR_DATA
        {
            Order = week.Order,
            CharacterEventPass = current?.CharacterEventPass ?? 0,
            CharacterEventPass2 = current?.CharacterEventPass2 ?? 0,
            MissionStartTime = (ulong)week.Start,
            MissionEndTime = (ulong)week.End,
        };
        var cleared = await passes.ClearedAsync(characterId, PassService.Event);
        reply.CharacterEventPassCompleteList.AddRange(cleared.Select(CompleteInfo));
        reply.CharacterEventPassDateList.AddRange(dates);

        await ctx.SendAsync(PacketType.GameClientCharacterEventPassMissionClearData, reply);
        await RewardPush.SendAsync(ctx, bag);
    }

    private static _character_event_pass_mission_complete_info CompleteInfo(ContentProgress mission) => new()
    {
        EventPassMissionId = (int)mission.Key,
        EventPassUserEventId = (int)mission.Value2,
        EventPassGroupType = PassService.EventPassGroupType,
    };
}
