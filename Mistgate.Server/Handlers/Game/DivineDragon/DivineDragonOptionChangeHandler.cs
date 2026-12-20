using Mistgate.Game.Growth;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.DivineDragon;

/// <summary>
/// CLIENT_GAME_DIVINE_DRAGON_OPTION_CHANGE {HoleId} -> pays DIVINE_DRAGON_OPTION change cost, rolls an undecided option
/// -> GAME_CLIENT_DIVINE_DRAGON_OPTION_CHANGE.
/// </summary>
[Packet(PacketType.ClientGameDivineDragonOptionChange)]
public sealed class DivineDragonOptionChangeHandler(DivineDragonService dragon, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_DIVINE_DRAGON_OPTION_CHANGE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_DIVINE_DRAGON_OPTION_CHANGE req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var (result, info, bag) = await dragon.ChangeAsync(characterId, req.HoleId);

        var reply = new GAME_CLIENT_DIVINE_DRAGON_OPTION_CHANGE { Result = result, DivineDragonInfo = info };
        reply.CostList.AddRange(bag.CostInfos);
        reply.DelItemList.AddRange(bag.StackViews);

        await ctx.SendAsync(PacketType.GameClientDivineDragonOptionChange, reply);

        if (ctx.Session.CharacterId is { } statsCharacterId)
        {
            await stats.PushAsync(ctx, statsCharacterId);
        }
    }
}
