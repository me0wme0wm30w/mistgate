using Mistgate.Game.GuildWars.Tournament;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.GuildTournament;

/// <summary>
/// CLIENT_WORLD_REQ_GUILD_TOURNAMENT_SKILL_INFO (60720) -> WORLD_CLIENT_ACK_GUILD_TOURNAMENT_SKILL_INFO. The guild's
/// saved tournament skill setup.
/// </summary>
[Packet(PacketType.ClientWorldReqGuildTournamentSkillInfo)]
public sealed class ReqGuildTournamentSkillInfoHandler(GuildService guilds, GuildTournamentEntryService entries)
    : PacketHandler<CLIENT_WORLD_REQ_GUILD_TOURNAMENT_SKILL_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_REQ_GUILD_TOURNAMENT_SKILL_INFO req)
    {
        var reply = new WORLD_CLIENT_ACK_GUILD_TOURNAMENT_SKILL_INFO();

        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, _))
        {
            reply.Result = GuildService.ErrorResult(PacketError.GuildNotMember);
        }
        else if (await entries.EntryAsync(guild.Id) is { } entry)
        {
            reply.GuildTournamentSkillInfoList.AddRange(GuildTournamentSkills.Parse(entry.Skills));
        }

        await ctx.SendAsync(PacketType.WorldClientAckGuildTournamentSkillInfo, reply);
    }
}
