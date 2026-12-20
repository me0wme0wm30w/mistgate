using Mistgate.Domain.Content;
using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Login;

/// <summary>
/// CLIENT_GAME_CHARACTER_BATTLE_PASS_CLEAR_DATA -> cleared battle pass missions and the owned passes
/// (ContentProgress bp / bp.mission).
/// </summary>
[Packet(PacketType.ClientGameCharacterBattlePassClearData)]
public sealed class CharacterBattlePassClearDataHandler(ContentProgressService content)
    : PacketHandler<CLIENT_GAME_CHARACTER_BATTLE_PASS_CLEAR_DATA>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_BATTLE_PASS_CLEAR_DATA req)
    {
        var reply = new GAME_CLIENT_CHARACTER_BATTLE_PASS_CLEAR_DATA();

        if (ctx.Session.CharacterId is { } characterId)
        {
            var passes = await content.ListAsync(characterId, ContentKinds.BattlePass);
            var missions = await content.ListAsync(characterId, ContentKinds.BattlePassMission);

            var clearedMissions = missions
                .Where(mission => mission.Value > 0)
                .Select(mission => new _character_battle_pass_complete_info
                {
                    BattlePassMissionId = (int)mission.Key,
                    BattlePassInfoUid = (ulong)mission.Value2,
                });
            reply.CharacterBattlePassCompleteList.AddRange(clearedMissions);

            foreach (var pass in passes)
            {
                reply.CharacterBattlePassDateList.Add(new _character_battle_pass_date
                {
                    BattlePassInfoUid = (ulong)pass.Key,
                    CharacterBattlePass = (ulong)(pass.Value & 1),
                    CharacterBattlePass2 = (ulong)((pass.Value >> 1) & 1),
                    Order = (int)pass.Value2,
                });
            }

            if (passes.FirstOrDefault() is { } first)
            {
                reply.CharacterBattlePass = (ulong)(first.Value & 1);
                reply.CharacterBattlePass2 = (ulong)((first.Value >> 1) & 1);
                reply.Order = (int)first.Value2;
            }
        }

        await ctx.SendAsync(PacketType.GameClientCharacterBattlePassClearData, reply);
    }
}
