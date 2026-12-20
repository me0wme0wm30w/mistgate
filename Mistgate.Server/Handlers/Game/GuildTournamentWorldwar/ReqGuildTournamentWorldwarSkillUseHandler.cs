using Mistgate.Game.GuildWars.Tournament;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.GuildTournamentWorldwar;

/// <summary>
/// World-war (cross-server) variant, same tournament: CLIENT_GAME_REQ_GUILD_TOURNAMENT_SKILL_USE {skill tid} ->
/// GAME_CLIENT_ACK_GUILD_TOURNAMENT_SKILL_USE {result, use time, tactic points left}: a commander uses one of the guild's
/// tournament skills on the battlefield (GuildTournamentService.UseSkillAsync).
/// </summary>
[Packet(PacketType.ClientGameReqGuildTournamentWorldwarSkillUse)]
public sealed class ReqGuildTournamentWorldwarSkillUseHandler(GuildTournamentSkillService skills)
    : PacketHandler<CLIENT_GAME_REQ_GUILD_TOURNAMENT_SKILL_USE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_REQ_GUILD_TOURNAMENT_SKILL_USE req)
    {
        var (error, info) = ctx.Session.CharacterId is { } characterId
            ? await skills.UseAsync(characterId, req.GuildTournamentSkillTid)
            : (PacketError.CommonNotExistsCharacter, NoCharacterInfo(req.GuildTournamentSkillTid));

        await ctx.SendAsync(
            PacketType.GameClientAckGuildTournamentWorldwarSkillUse,
            new GAME_CLIENT_ACK_GUILD_TOURNAMENT_SKILL_USE { Result = (uint)error, SkillUseInfo = info });
    }

    private static _guild_tournament_skill_use_info NoCharacterInfo(int skillTid) =>
        new() { GuildTournamentSkillTid = skillTid };
}
