using Mistgate.Game.GuildWars;
using Mistgate.Game.GuildWars.Tournament;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.GuildTournamentWorldwar;

/// <summary>
/// World-war (cross-server) variant, same tournament: CLIENT_WORLD_REQ_GUILD_TOURNAMENT_SKILL_UPDATE (60721) ->
/// WORLD_CLIENT_ACK_GUILD_TOURNAMENT_SKILL_UPDATE. Save the tournament skill setup (registered guilds, master / vice).
/// </summary>
[Packet(PacketType.ClientWorldReqGuildTournamentWorldwarSkillUpdate)]
public sealed class ReqGuildTournamentWorldwarSkillUpdateHandler(
    GuildService guilds,
    GuildTournamentEntryService entries) : PacketHandler<CLIENT_WORLD_REQ_GUILD_TOURNAMENT_SKILL_UPDATE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_REQ_GUILD_TOURNAMENT_SKILL_UPDATE req)
    {
        var reply = new WORLD_CLIENT_ACK_GUILD_TOURNAMENT_SKILL_UPDATE();
        var skills = req.GuildTournamentSkillInfoList;

        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var member))
        {
            reply.Result = GuildService.ErrorResult(PacketError.GuildNotMember);
        }
        else if (member.Grade > GuildService.GradeVice)
        {
            reply.Result = GuildService.ErrorResult(PacketError.GuildNotAuthority);
        }
        else if (await entries.EntryAsync(guild.Id) is not { } entry)
        {
            reply.Result = GuildService.ErrorResult(PacketError.GuildTournamentFailByInvalidReqOnlyMatchGuild);
        }
        else if (!IsValidSetup(skills))
        {
            reply.Result = GuildService.ErrorResult(PacketError.GuildTournamentInvalidSkillCount);
        }
        else
        {
            entry.Skills = GuildTournamentSkills.Format(skills);
            await guilds.SaveAsync();
        }

        await ctx.SendAsync(PacketType.WorldClientAckGuildTournamentWorldwarSkillUpdate, reply);
    }

    private bool IsValidSetup(IReadOnlyList<_guild_tournament_skill_info> skills)
    {
        var withinLimit = skills.Count <= GuildWarRules.MaxTournamentSkills;
        var allTournamentSkills = skills.All(skill => entries.IsTournamentSkill(skill.GuildTournamentSkillTid));
        var distinctSlots = skills.Select(skill => skill.SkillIndex).Distinct().Count() == skills.Count;

        return withinLimit && allTournamentSkills && distinctSlots;
    }
}
