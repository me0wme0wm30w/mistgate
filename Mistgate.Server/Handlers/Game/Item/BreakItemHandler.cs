using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_BREAK_ITEM {itemuids}: destroy unequipped, unlocked items -> GAME_CLIENT_BREAK_ITEM {delitemuids}.
/// </summary>
[Packet(PacketType.ClientGameBreakItem)]
public sealed class BreakItemHandler(ItemOpsService itemOps, CharacterStatsService stats) : PacketHandler<_packet_c_breakitem>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_breakitem req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var items = await itemOps.Inv.FindManyAsync(characterId, req.Itemuids.Select(uid => (long)uid));
        var breakable = items.Where(item => !item.IsEquipped && !item.IsLocked);

        var reply = new _packet_s_breakitem();
        foreach (var item in breakable)
        {
            reply.Delitemuids.Add((ulong)item.Id);
            itemOps.Inv.Delete(item);
        }

        await itemOps.SaveAsync();

        await ctx.SendAsync(PacketType.GameClientBreakItem, reply);
        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }
}
