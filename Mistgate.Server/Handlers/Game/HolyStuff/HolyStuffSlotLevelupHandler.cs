using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.HolyStuff;

/// <summary>
/// CLIENT_GAME_HOLY_STUFF_SLOT_LEVELUP {holy_stuff_id}: HOLYSTUFF_LEVEL attempt -> GAME_CLIENT_HOLY_STUFF_SLOT_LEVELUP.
/// </summary>
[Packet(PacketType.ClientGameHolyStuffSlotLevelup)]
public sealed class HolyStuffSlotLevelupHandler(HolyStuffService holy, GrowthService growth, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_HOLY_STUFF_SLOT_LEVELUP>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_HOLY_STUFF_SLOT_LEVELUP req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var changes = new ItemChanges();

        var (result, success) = await holy.LevelUpAsync(characterId, req.HolyStuffId, changes);
        if (result == ItemOpsService.Ok)
        {
            await holy.SaveAsync();
        }

        var holyStuff = await growth.FindAsync(characterId, GrowthKind.HolyStuff, req.HolyStuffId);
        var reply = new GAME_CLIENT_HOLY_STUFF_SLOT_LEVELUP
        {
            Result = result,
            HolyStuffId = req.HolyStuffId,
            IsSuccess = success,
            CostInfos = changes.Costs.FirstOrDefault(),
            HolyStuffSlotInfo = new _holy_stuff_slot_info
            {
                SlotId = HolyStuffService.SlotId,
                SlotLevel = holyStuff?.Level ?? 0,
            },
        };
        reply.DelItemList.AddRange(changes.Stacks);
        await ctx.SendAsync(PacketType.GameClientHolyStuffSlotLevelup, reply);

        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }
}
