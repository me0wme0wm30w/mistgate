using Mistgate.Game.Instances;
using Mistgate.Game.Rewards;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.BlackdragonDungeon;

/// <summary>
/// CLIENT_GAME_BLACKDRAGON_DUNGEON_INFO -> GAME_CLIENT_BLACKDRAGON_DUNGEON_INFO: shown BLACKDRAGON_DUNGEON lairs,
/// locked by MinLevel, own clear counts.
/// </summary>
[Packet(PacketType.ClientGameBlackdragonDungeonInfo)]
public sealed class BlackdragonDungeonInfoHandler(DungeonService dungeons, RewardService rewards, GameTables data)
    : PacketHandler<CLIENT_GAME_BLACKDRAGON_DUNGEON_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_BLACKDRAGON_DUNGEON_INFO req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var level = await rewards.LevelAsync(characterId);
        var shownDungeons = data.Table("BLACKDRAGON_DUNGEON").Rows.Where(row => row.Int("IsShow") > 0);

        var reply = new GAME_CLIENT_BLACKDRAGON_DUNGEON_INFO();
        long totalClears = 0;
        foreach (var row in shownDungeons)
        {
            var dungeonId = row.Int("BdragonID");
            var clears = await dungeons.ClearsAsync(characterId, DungeonService.BlackDragon, dungeonId);
            totalClears += clears;

            var maxLevel = row.Int("MaxLevel");
            reply.DungeonInfo.Add(new _black_dragon_dungeon_ui_info
            {
                DungeonId = (uint)dungeonId,
                IsLock = level < row.Int("MinLevel") || (maxLevel > 0 && level > maxLevel),
                RoundInfo = (int)clears,
            });
        }

        reply.ConquerRoundInfo = (int)totalClears;

        await ctx.SendAsync(PacketType.GameClientBlackdragonDungeonInfo, reply);
    }
}
