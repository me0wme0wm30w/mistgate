using Mistgate.Game.Dominions;
using Mistgate.Game.GuildWars.Altars;
using Mistgate.Game.GuildWars.StrongPoints;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Dominion;

/// <summary>
/// CLIENT_WORLD_REQ_DOMINION_STRONG_POINT_INFO -> WORLD_CLIENT_ACK_DOMINION_STRONG_POINT_INFO. One strong point: owner,
/// proclamation, reward dominion storage.
/// </summary>
[Packet(PacketType.ClientWorldReqDominionStrongPointInfo)]
public sealed class ReqDominionStrongPointInfoHandler(
    GuildService guilds,
    DominionService dominions,
    StrongPointWarService strongPoints,
    DarkAltarWarService darkAltars) : PacketHandler<CLIENT_WORLD_REQ_DOMINION_STRONG_POINT_INFO>
{
    private const int NoDominion = -1;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_REQ_DOMINION_STRONG_POINT_INFO req)
    {
        var info = await strongPoints.InfoAsync(req.StrongPointTid);
        var site = await dominions.FindAsync(req.StrongPointTid);
        var row = guilds.Data.Table("GUILD_WAR_STRONG_POINT").Find("StrongPointId", req.StrongPointTid);

        var response = new WORLD_CLIENT_ACK_DOMINION_STRONG_POINT_INFO
        {
            StrongPointInfo = info,
            WinTargetOccupyGuildUid = info.OccupationGuildInfo.GuildUid,
            WinTargetOccupyGuildName = info.OccupationGuildInfo.GuildName,
            OccupyGuildProclamation = site?.Proclamation ?? "",
            DarkAltarInfo = new _dark_altar_info(),
        };

        if (row?.Int("Reward_DominionId") is int dominionId && dominionId > 0)
        {
            var storage = await dominions.CurrenciesAsync(dominionId);
            response.DominionStorageCost.AddRange(storage.Select(currency => new _cost_info
            {
                CostSubType = currency.CostType,
                CurrentValue = currency.Amount,
            }));
        }

        var rewardDominionId = row?.Int("Reward_DominionId") ?? NoDominion;
        var altar = guilds.Data.Table("DARKALTAR").Rows
            .FirstOrDefault(altarRow => altarRow.Int("Defender_DominionId") == rewardDominionId);
        if (altar is not null)
        {
            response.DarkAltarInfo = await darkAltars.InfoAsync(altar, ctx.Session.WorldId ?? 0);
        }

        await ctx.SendAsync(PacketType.WorldClientAckDominionStrongPointInfo, response);
    }
}
