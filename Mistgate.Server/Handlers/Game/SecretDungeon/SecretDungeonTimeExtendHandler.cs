using Mistgate.Game.Instances;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.SecretDungeon;

/// <summary>
/// CLIENT_GAME_SECRET_DUNGEON_TIME_EXTEND -> pays one ticket, extends the exit time by SDgnTimer ->
/// GAME_CLIENT_SECRET_DUNGEON_TIME_EXTEND.
/// </summary>
[Packet(PacketType.ClientGameSecretDungeonTimeExtend)]
public sealed class SecretDungeonTimeExtendHandler(DungeonService dungeons, GameTables data)
    : PacketHandler<CLIENT_GAME_SECRET_DUNGEON_TIME_EXTEND>
{
    private const long DefaultTicketType = 1;
    private const int DefaultTimerSeconds = 1800;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_SECRET_DUNGEON_TIME_EXTEND req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var currentStay = await dungeons.StayAsync(characterId, DungeonService.Secret);
        var row = currentStay is null ? null : data.Table("SECRET_DUNGEON").Find("RowId", currentStay.Value);
        var ticket = row?.Long("NeedEnterTypeSub") ?? DefaultTicketType;
        var timerSeconds = row?.Int("SDgnTimer") ?? DefaultTimerSeconds;

        var (result, bag, extendedStay) = await dungeons.ExtendAsync(
            characterId,
            DungeonService.Secret,
            ticket,
            timerSeconds);

        var reply = new GAME_CLIENT_SECRET_DUNGEON_TIME_EXTEND
        {
            Result = (uint)result,
            ExitTime = (ulong)(extendedStay?.Time ?? 0),
            DungeonTicketInfo = await dungeons.TicketViewAsync(characterId, ticket),
        };
        await ctx.SendAsync(PacketType.GameClientSecretDungeonTimeExtend, reply);

        await dungeons.SaveAsync();
    }
}
