using Mistgate.Game.Growth;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.DivineDragon;

/// <summary>
/// CLIENT_GAME_DIVINE_DRAGON_OPEN {DivineTid, ItemUseId} -> pays the DIVINE_DRAGON tier, rolls hole level + option ->
/// GAME_CLIENT_DIVINE_DRAGON_OPEN.
/// </summary>
[Packet(PacketType.ClientGameDivineDragonOpen)]
public sealed class DivineDragonOpenHandler(DivineDragonService dragon, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_DIVINE_DRAGON_OPEN>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_DIVINE_DRAGON_OPEN req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var (result, reopen, info, bag) = await dragon.OpenAsync(characterId, req.DivineTid, req.ItemUseId);

        var reply = new GAME_CLIENT_DIVINE_DRAGON_OPEN
        {
            Result = result,
            IsReopen = reopen,
            DivineDragonInfo = info,
            CostInfo = bag.FirstCost,
        };
        reply.DelItemList.AddRange(bag.StackViews);

        await ctx.SendAsync(PacketType.GameClientDivineDragonOpen, reply);

        if (ctx.Session.CharacterId is { } statsCharacterId)
        {
            await stats.PushAsync(ctx, statsCharacterId);
        }
    }
}
