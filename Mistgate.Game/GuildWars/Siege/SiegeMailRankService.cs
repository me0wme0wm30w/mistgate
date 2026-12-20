using Mistgate.Domain.GuildWars;
using Mistgate.Game.Dominions;
using Mistgate.Game.Guilds;
using Mistgate.Protocol;

namespace Mistgate.Game.GuildWars.Siege;

/// <summary>
/// The result screen of the last siege fought at a castle (opened from the result mail): winning camp, both guilds, the
/// fighters' ranking and the MVP. While the battlefield is still up the live scores are shown (with who is still on it);
/// afterwards, and after a restart, the stored result. Before any siege only the current defender is known.
/// </summary>
public sealed class SiegeMailRankService(
    GuildWarRegistry registry,
    GuildWarResultService results,
    SiegeInfoService siege,
    SiegeRankingService ranking,
    DominionService dominions,
    GuildService guilds)
{
    public async Task<WORLD_CLIENT_ACK_SIEGE_MAIL_RANK_INFO> InfoAsync(int siegeTid)
    {
        var reply = new WORLD_CLIENT_ACK_SIEGE_MAIL_RANK_INFO();

        if (siege.Siege(siegeTid) is null)
        {
            reply.Result = GuildService.ErrorResult(PacketError.SiegeDoesNotExistSiegeInfo);
        }
        else if (LiveBattle(siegeTid) is { } battle)
        {
            await FillFromBattleAsync(reply, battle);
        }
        else if (await results.LatestAsync(GuildWarKind.Siege, siegeTid) is { } stored)
        {
            await FillFromResultAsync(reply, stored);
        }
        else
        {
            reply.DefenseGuildSimpleInfo = await dominions.OwnerSimpleAsync(siege.DominionOf(siegeTid));
            reply.OffenseGuildSimpleInfo = new _guild_simple_info();
        }

        return reply;
    }

    /// <summary>The settled battle still held in memory (running zone, or the last closed one).</summary>
    private GuildWarBattle? LiveBattle(int siegeTid)
    {
        var settled = registry.BattlesOf(GuildWarKind.Siege, siegeTid).FirstOrDefault(battle => battle.Settled);

        return settled ?? registry.LastOf(GuildWarKind.Siege, siegeTid);
    }

    private async Task FillFromBattleAsync(WORLD_CLIENT_ACK_SIEGE_MAIL_RANK_INFO reply, GuildWarBattle battle)
    {
        var defenseGuildId = battle.Guilds.FirstOrDefault(entry => entry.Value == GuildWarRules.CampDefense).Key;
        var offenseGuildId = battle.Guilds.FirstOrDefault(entry => entry.Value == GuildWarRules.CampOffense).Key;
        var offenseWon = battle.WinnerGuildId == offenseGuildId && offenseGuildId != 0;

        reply.WinType = offenseWon ? GuildWarRules.CampOffense : GuildWarRules.CampDefense;
        reply.DefenseGuildSimpleInfo = GuildService.Simple(await guilds.FindAsync(defenseGuildId));
        reply.OffenseGuildSimpleInfo = GuildService.Simple(await guilds.FindAsync(offenseGuildId));
        reply.RankInfoList.AddRange(await ranking.RankAsync(battle));
        reply.MvpUserName = battle.Mvp()?.Name ?? "";
    }

    private async Task FillFromResultAsync(WORLD_CLIENT_ACK_SIEGE_MAIL_RANK_INFO reply, GuildWarResult result)
    {
        var offenseWon = result.WinnerCamp == GuildWarRules.CampOffense;
        var defenseGuildId = offenseWon ? result.LoserGuildId : result.WinnerGuildId;
        var offenseGuildId = offenseWon ? result.WinnerGuildId : result.LoserGuildId;

        reply.WinType = offenseWon ? GuildWarRules.CampOffense : GuildWarRules.CampDefense;
        reply.DefenseGuildSimpleInfo = GuildService.Simple(await guilds.FindAsync(defenseGuildId));
        reply.OffenseGuildSimpleInfo = GuildService.Simple(await guilds.FindAsync(offenseGuildId));
        reply.RankInfoList.AddRange(await ranking.RankAsync(result.Fighters));
        reply.MvpUserName = result.MvpName;
    }
}
