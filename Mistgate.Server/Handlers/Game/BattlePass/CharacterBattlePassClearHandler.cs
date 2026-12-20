using Mistgate.Game.Passes;
using Mistgate.Game.Rewards;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.BattlePass;

/// <summary>
/// CLIENT_GAME_CHARACTER_BATTLE_PASS_CLEAR {IsDirect, RequestBattlePassIdList} -> marks BATTLE_PASS_MISSION rows
/// cleared (direct = pays the immediate cost) -> GAME_CLIENT_CHARACTER_BATTLE_PASS_CLEAR_DATA.
/// </summary>
[Packet(PacketType.ClientGameCharacterBattlePassClear)]
public sealed class CharacterBattlePassClearHandler(PassService passes)
    : PacketHandler<CLIENT_GAME_CHARACTER_BATTLE_PASS_CLEAR>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_BATTLE_PASS_CLEAR req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var (result, bag, info) = await passes.ClearAsync(
            characterId,
            PassService.Battle,
            req.RequestBattlePassIdList,
            req.IsDirect,
            eventPass: false);
        if (result != 0)
        {
            ctx.Log.LogDebug("battle pass clear failed: {Result}", result);
        }

        var missions = (await passes.ClearedAsync(characterId, PassService.Battle)).ToList();
        var dates = await passes.BattleDatesAsync(characterId);
        var current = dates.FirstOrDefault(date => info is not null && date.BattlePassInfoUid == (ulong)info.Int("Id"))
            ?? dates.FirstOrDefault();

        var reply = new GAME_CLIENT_CHARACTER_BATTLE_PASS_CLEAR_DATA
        {
            Order = current?.Order ?? 1,
            CharacterBattlePass = current?.CharacterBattlePass ?? 0,
            CharacterBattlePass2 = current?.CharacterBattlePass2 ?? 0,
            MissionStartTime = current?.MissionStartTime ?? 0,
            MissionEndTime = current?.MissionEndTime ?? 0,
        };
        reply.CharacterBattlePassCompleteList.AddRange(missions.Select(mission => new _character_battle_pass_complete_info
        {
            BattlePassMissionId = (int)mission.Key,
            BattlePassInfoUid = (ulong)mission.Value2,
            BattlePassGroupType = passes.Info(mission.Value2)?.Int("GroupType") ?? 1,
        }));
        reply.CharacterBattlePassDateList.AddRange(dates);

        await ctx.SendAsync(PacketType.GameClientCharacterBattlePassClearData, reply);
        await RewardPush.SendAsync(ctx, bag);
    }
}
