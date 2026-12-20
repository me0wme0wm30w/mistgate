using Mistgate.Domain.Characters;
using Mistgate.Domain.Guilds;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;
using GuildRecord = Mistgate.Domain.Guilds.Guild;

namespace Mistgate.Server.Handlers.World.GuildMember;

/// <summary>
/// CLIENT_WORLD_GUILD_MEMBER_JOIN_APPLICANT (60316) -> WORLD_CLIENT_GUILD_MEMBER_JOIN_APPLICANT. Apply to a guild;
/// guilds with the free join type accept immediately (is_free_join), otherwise the guild's managers are notified of the
/// new applicant.
/// </summary>
[Packet(PacketType.ClientWorldGuildMemberJoinApplicant)]
public sealed class GuildMemberJoinApplicantHandler(
    GuildService guilds,
    GuildLifecycleService guildLifecycle,
    GuildMemberService members) : PacketHandler<CLIENT_WORLD_GUILD_MEMBER_JOIN_APPLICANT>
{
    private const int DefaultJoinLevel = 1;
    private const int DefaultMaxApplications = 100;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_MEMBER_JOIN_APPLICANT req)
    {
        var reply = new WORLD_CLIENT_GUILD_MEMBER_JOIN_APPLICANT { GuildUid = req.GuildUid };

        reply.Result = await Apply(ctx, req, reply);

        await ctx.SendAsync(PacketType.WorldClientGuildMemberJoinApplicant, reply);
    }

    private async Task<uint> Apply(
        PacketContext ctx,
        CLIENT_WORLD_GUILD_MEMBER_JOIN_APPLICANT req,
        WORLD_CLIENT_GUILD_MEMBER_JOIN_APPLICANT reply)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return GuildService.ErrorResult(PacketError.GuildNotExistUser);
        }

        var character = await guilds.CharacterAsync(characterId);
        if (character is null)
        {
            return GuildService.ErrorResult(PacketError.GuildNotExistUser);
        }

        if (await guilds.MemberAsync(characterId) is not null)
        {
            return GuildService.ErrorResult(PacketError.GuildAlreadyExistGuild);
        }

        if (await guilds.FindAsync((long)req.GuildUid) is not { } guild)
        {
            return GuildService.ErrorResult(PacketError.GuildNotExistGuild);
        }

        if (await CheckJoinable(guild, character) is { } joinError)
        {
            return GuildService.ErrorResult(joinError);
        }

        if (guild.JoinType == GuildService.JoinTypeFree)
        {
            reply.IsFreeJoin = true;
            return GuildService.ErrorResult(await guildLifecycle.JoinAsync(guild, character));
        }

        if (await CheckApplicable(guild, characterId) is { } applyError)
        {
            return GuildService.ErrorResult(applyError);
        }

        var application = members.AddRequest(guild.Id, characterId, GuildJoinRequestKind.Applicant, characterId);
        await guilds.SaveAsync();

        var applicationAdded = new GAME_CLIENT_GUILD_MEMBER_JOIN_APPLICANT_ADD_NOTIFY
        {
            ApplicantInfo = GuildViewService.JoinInfo(character, application.CreatedAt),
        };
        await guilds.BroadcastToManagersAsync(
            guild.Id,
            "Can_Member",
            PacketType.GameClientGuildMemberJoinApplicantAddNotify,
            applicationAdded);

        return 0;
    }

    private async Task<PacketError?> CheckJoinable(GuildRecord guild, Character character)
    {
        if (character.Level < guilds.Info("GuildJoinLevel", DefaultJoinLevel)) return PacketError.GuildNotEnoughLevel;
        if (character.CombatPoint < guild.JoinLimitCombatPoint) return PacketError.GuildNotEnoughPower;
        var memberCount = await guilds.MemberCountAsync(guild.Id);
        if (memberCount >= guilds.MaxMembers(guild.Level)) return PacketError.GuildMemberCountIsFull;

        return null;
    }

    private async Task<PacketError?> CheckApplicable(GuildRecord guild, long characterId)
    {
        if (await members.FindRequestAsync(guild.Id, characterId, GuildJoinRequestKind.Applicant) is not null)
        {
            return PacketError.GuildNotApplicantAlreadyInvite;
        }

        var myApplications = await members.MyRequestsAsync(characterId, GuildJoinRequestKind.Applicant);
        if (myApplications.Count >= GuildService.MaxApplicationsPerUser)
        {
            return PacketError.GuildUserApplicantCountIsFull;
        }

        var guildApplications = await members.GuildRequestsAsync(guild.Id, GuildJoinRequestKind.Applicant);
        if (guildApplications.Count >= guilds.Info("GuildInviteRecommandFullCount", DefaultMaxApplications))
        {
            return PacketError.GuildApplicantCountIsFull;
        }

        return null;
    }
}
