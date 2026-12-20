using Mistgate.Game.Dominions;
using Mistgate.Game.GuildWars;
using Mistgate.Game.GuildWars.Siege;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Dominion;

/// <summary>
/// CLIENT_WORLD_REQ_DOMINION_SIEGE_INFO -> WORLD_CLIENT_ACK_DOMINION_SIEGE_INFO_v2. Siege state, auction standings, stakes,
/// defender (owner of Reward_DominionId) and, once the auction closed, the attacker.
/// </summary>
[Packet(PacketType.ClientWorldReqDominionSiegeInfo)]
public sealed class ReqDominionSiegeInfoHandler(
    GuildService guilds,
    DominionService dominions,
    SiegeInfoService siege,
    GuildWarRegistry registry) : PacketHandler<CLIENT_WORLD_REQ_DOMINION_SIEGE_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_REQ_DOMINION_SIEGE_INFO req)
    {
        var myGuild = (await guilds.MineAsync(ctx.Session.CharacterId))?.Guild;
        var siegeRow = siege.Siege(req.SiegeTid);

        // The siege rewards a dominion; without one the siege id doubles as the dominion id.
        var rewardDominionId = siegeRow?.Int("Reward_DominionId") is > 0 and var rewardId ? rewardId : req.SiegeTid;

        var defender = await dominions.OwnerSimpleAsync(rewardDominionId);
        var defenderGuildId = (long)defender.GuildUid;
        var defenderCombatPoint = defenderGuildId == 0 ? 0 : await guilds.TotalCombatPointAsync(defenderGuildId);
        var attacker = await AttackerAsync(req.SiegeTid);

        var response = new WORLD_CLIENT_ACK_DOMINION_SIEGE_INFO_v2
        {
            SiegeInfo = await siege.SiegeInfoAsync(req.SiegeTid),
            GuildTotalCombatPoint = myGuild is null ? 0 : await guilds.TotalCombatPointAsync(myGuild.Id),
            SiegeInfoInNormal = await siege.NormalInfoAsync(req.SiegeTid),
            SiegeInfoInAuction = await siege.AuctionInfoAsync(req.SiegeTid, myGuild?.Id),
            SiegeBattleGuildsInfo = new _dominion_siege_battle_guilds_info
            {
                DefenseGuildSimpleInfo = defender,
                DefenseGuildTotalCombatPoint = defenderCombatPoint,
                OffenseGuildSimpleInfo = GuildService.Simple(attacker),
                OffenseGuildTotalCombatPoint = attacker is null ? 0 : await guilds.TotalCombatPointAsync(attacker.Id),
            },
            SiegeRunTimeMinute = siegeRow?.Int("SiegeRunTimeMinute") ?? 0,
            SiegeOccupyTime = await dominions.OccupyTimeAsync(rewardDominionId),
        };

        await ctx.SendAsync(PacketType.WorldClientAckDominionSiegeInfo, response);
    }

    /// <summary>The attacker is only known once the auction has closed.</summary>
    private async Task<Domain.Guilds.Guild?> AttackerAsync(int siegeTid)
    {
        var phase = registry.Current(GuildWarKind.Siege, siegeTid).Phase;
        if (phase == GuildWarPhase.Idle || GuildWarStatus.IsBidding(phase))
        {
            return null;
        }

        return await guilds.FindAsync(await siege.AttackerAsync(siegeTid));
    }
}
