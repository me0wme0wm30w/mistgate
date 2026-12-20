using Mistgate.Game.Instances;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.MagicSquare;

/// <summary>
/// CLIENT_GAME_MAGIC_SQUARE_TIME_EXTEND -> pays one ticket, extends the exit time by MDgnTimer ->
/// GAME_CLIENT_MAGIC_SQUARE_TIME_EXTEND.
/// </summary>
[Packet(PacketType.ClientGameMagicSquareTimeExtend)]
public sealed class MagicSquareTimeExtendHandler(DungeonService dungeons, GameTables data)
    : PacketHandler<CLIENT_GAME_MAGIC_SQUARE_TIME_EXTEND>
{
    private const long DefaultTicketType = 2;
    private const int DefaultTimerSeconds = 1800;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_MAGIC_SQUARE_TIME_EXTEND req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var stay = await dungeons.StayAsync(characterId, DungeonService.MagicSquare);
        var row = stay is null ? null : data.Table("MAGICSQUARE").Find("MagicSquareId", stay.Value);
        var ticket = row?.Long("NeedEnterTypeSub") ?? DefaultTicketType;
        var timerSeconds = row?.Int("MDgnTimer") ?? DefaultTimerSeconds;

        var (result, _, extended) = await dungeons.ExtendAsync(
            characterId,
            DungeonService.MagicSquare,
            ticket,
            timerSeconds);

        await ctx.SendAsync(PacketType.GameClientMagicSquareTimeExtend, new GAME_CLIENT_MAGIC_SQUARE_TIME_EXTEND
        {
            Result = result,
            ExitTime = (ulong)(extended?.Time ?? 0),
            DungeonTicketInfo = await dungeons.TicketViewAsync(characterId, ticket),
        });
        await dungeons.SaveAsync();
    }
}
