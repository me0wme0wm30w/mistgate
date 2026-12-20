using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.HolyStuff;

/// <summary>
/// CLIENT_GAME_HOLY_STUFF_OPEN {holy_stuff_id}: open at HOLYSTUFF.HolyStuff_ConditionOpenLevel ->
/// GAME_CLIENT_HOLY_STUFF_OPEN.
/// </summary>
[Packet(PacketType.ClientGameHolyStuffOpen)]
public sealed class HolyStuffOpenHandler(HolyStuffService holy, GrowthService growth, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_HOLY_STUFF_OPEN>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_HOLY_STUFF_OPEN req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;

        int result = await holy.OpenAsync(characterId, req.HolyStuffId);
        if (result == ItemOpsService.Ok)
        {
            await holy.SaveAsync();
        }

        var holyStuff = await growth.FindAsync(characterId, GrowthKind.HolyStuff, req.HolyStuffId);
        await ctx.SendAsync(PacketType.GameClientHolyStuffOpen, new GAME_CLIENT_HOLY_STUFF_OPEN
        {
            Result = result,
            HolyStuffId = req.HolyStuffId,
            HolyStuffGrade = holyStuff?.Grade ?? 0,
        });

        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }
}
