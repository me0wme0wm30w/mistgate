using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.HolyStuff;

/// <summary>
/// CLIENT_GAME_HOLY_STUFF_GRADE_UPGRADE {holy_stuff_id}: next HOLYSTUFF_GRADE (slot must be maxed) ->
/// GAME_CLIENT_HOLY_STUFF_GRADE_UPGRADE.
/// </summary>
[Packet(PacketType.ClientGameHolyStuffGradeUpgrade)]
public sealed class HolyStuffGradeUpgradeHandler(HolyStuffService holy, GrowthService growth, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_HOLY_STUFF_GRADE_UPGRADE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_HOLY_STUFF_GRADE_UPGRADE req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var changes = new ItemChanges();

        int result = await holy.GradeUpAsync(characterId, req.HolyStuffId, changes);
        if (result == ItemOpsService.Ok)
        {
            await holy.SaveAsync();
        }

        var holyStuff = await growth.FindAsync(characterId, GrowthKind.HolyStuff, req.HolyStuffId);
        var reply = new GAME_CLIENT_HOLY_STUFF_GRADE_UPGRADE
        {
            Result = result,
            HolyStuffId = req.HolyStuffId,
            HolyStuffGrade = holyStuff?.Grade ?? 0,
            CostInfos = changes.Costs.FirstOrDefault(),
        };
        reply.DelItemList.AddRange(changes.Stacks);
        await ctx.SendAsync(PacketType.GameClientHolyStuffGradeUpgrade, reply);

        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }
}
