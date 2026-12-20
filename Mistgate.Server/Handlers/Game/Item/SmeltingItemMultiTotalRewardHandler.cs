using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_SMELTING_ITEM_MULTI_TOTAL_REWARD: close the multi-smelting session (clears the success / break totals
/// kept by SMELTING_ITEM_MULTI). The reply id is not received by this client build, so nothing is sent.
/// </summary>
[Packet(PacketType.ClientGameSmeltingItemMultiTotalReward)]
public sealed class SmeltingItemMultiTotalRewardHandler(GrowthService growth)
    : PacketHandler<CLIENT_GAME_SMELTING_ITEM_MULTI_TOTAL_REWARD>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_SMELTING_ITEM_MULTI_TOTAL_REWARD req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var session = await growth.FindAsync(characterId, GrowthKind.SmeltingMulti, 0);
        if (session is null)
        {
            return;
        }

        ctx.Log.LogDebug(
            "multi smelting session closed: {Success} successes, {Broken} broken",
            session.Level,
            session.Exp);

        session.Level = 0;
        session.Exp = 0;
        await growth.SaveAsync();
    }
}
