using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Guilds;
using Mistgate.Game.Dominions;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Guild;

/// <summary>
/// CLIENT_WORLD_GUILD_OTHER_GUILD_UI_INFO -> WORLD_CLIENT_GUILD_OTHER_GUILD_UI_INFO. Another guild's page plus our
/// relation to it.
/// </summary>
[Packet(PacketType.ClientWorldGuildOtherGuildUiInfo)]
public sealed class GuildOtherGuildUiInfoHandler(
    GuildService guilds,
    GuildViewService guildViews,
    GuildDiplomacyService diplomacy,
    GuildDevelopService develop,
    DominionService dominions) : PacketHandler<CLIENT_WORLD_GUILD_OTHER_GUILD_UI_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_OTHER_GUILD_UI_INFO req)
    {
        var response = new WORLD_CLIENT_GUILD_OTHER_GUILD_UI_INFO();

        if (await guilds.FindAsync((long)req.GuildUid) is not { } other)
        {
            response.Result = GuildService.ErrorResult(PacketError.GuildNotExistTargetGuild);
        }
        else
        {
            await FillGuildPageAsync(other, response);

            if (ctx.Session.CharacterId is { } characterId)
            {
                await FillRelationAsync(characterId, other, response);
            }
        }

        await ctx.SendAsync(PacketType.WorldClientGuildOtherGuildUiInfo, response);
    }

    private async Task FillGuildPageAsync(Domain.Guilds.Guild other, WORLD_CLIENT_GUILD_OTHER_GUILD_UI_INFO response)
    {
        response.GuildData = await guildViews.InfoAsync(other);
        response.GuildExp = other.Exp;
        response.Tendency = (uint)other.Tendency;
        response.DevelopGroupLevelList.AddRange(await develop.GroupLevelsAsync(other.Id));

        var ownedDominions = await dominions.OwnedByAsync(other.Id);
        response.DominionIndex.AddRange(ownedDominions.Select(dominion => (uint)dominion.Id));

        response.DevelopSkillInfo.AddRange(await develop.ActiveSkillsAsync(other.Id));
        response.SanctumInfo = new _sanctum_info();
    }

    private async Task FillRelationAsync(
        long characterId,
        Domain.Guilds.Guild other,
        WORLD_CLIENT_GUILD_OTHER_GUILD_UI_INFO response)
    {
        var joinRequests = guilds.Db.Set<GuildJoinRequest>();

        response.IsMemberInvite = await joinRequests.AnyAsync(request =>
            request.GuildId == other.Id
            && request.CharacterId == characterId
            && request.Kind == GuildJoinRequestKind.Invite);
        response.IsMemberApplicant = await joinRequests.AnyAsync(request =>
            request.GuildId == other.Id
            && request.CharacterId == characterId
            && request.Kind == GuildJoinRequestKind.Applicant);

        if (await guilds.MineAsync(characterId) is not (var myGuild, _) || myGuild.Id == other.Id) return;

        response.OtherGuildDiplomacyStateType = (uint)await diplomacy.StateAsync(myGuild.Id, other.Id);

        var hostility = await diplomacy.HostilityAsync(myGuild.Id, other.Id);
        response.RemainHostilityTime = GuildDiplomacyService.RemainSeconds(hostility);
        response.IsMyGuildDeclare = hostility?.GuildId == myGuild.Id;

        var exceptAttack = await diplomacy.FindAsync(myGuild.Id, other.Id, GuildRelationKind.ExceptAttack);
        response.IsExceptAttack = exceptAttack is not null;
    }
}
