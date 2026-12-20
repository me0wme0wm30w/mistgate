using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Mistgate.Domain.Characters;
using Mistgate.Domain.Guilds;
using Mistgate.Game.Achievements;
using Mistgate.Game.Characters;
using Mistgate.Game.Mail;
using Mistgate.GameData;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Guilds;

/// <summary>
/// Guild lifecycle on top of <see cref="GuildService"/>: name checks, creation, joining, leaving / kicks and disbanding,
/// with the notifications and notice mails each step sends. Call GuildService.SaveAsync after. Creating and joining a
/// guild count on the guild play-data counters.
/// </summary>
public sealed class GuildLifecycleService(
    GameDbContext db,
    GameTables data,
    GuildService guilds,
    GuildViewService views,
    MailService mail,
    FieldIdentityService fieldIdentity,
    PlayDataService playData,
    ILogger<GuildLifecycleService> log)
{
    private const int MinNameLength = 2;
    private const int MaxNameLength = 12;

    public static bool ValidName(string name)
    {
        return name.Length is >= MinNameLength and <= MaxNameLength && name.All(char.IsLetterOrDigit);
    }

    public Task<bool> NameTakenAsync(string name, long exceptGuildId = 0)
    {
        return db.Set<Guild>().AnyAsync(guild => guild.Name == name && guild.Id != exceptGuildId);
    }

    public async Task<Guild> CreateAsync(Character master, string name, int mark, int markEdge)
    {
        var guild = new Guild
        {
            WorldId = master.WorldId,
            Name = name,
            Mark = mark,
            MarkEdge = markEdge,
            MasterId = master.Id,
            MasterName = master.Name,
            JoinLimitCombatPoint = 0,
        };
        db.Set<Guild>().Add(guild);

        // Saving here assigns the guild uid the member row needs.
        await db.SaveChangesAsync();

        db.Set<GuildMember>().Add(new GuildMember { CharacterId = master.Id, GuildId = guild.Id, Grade = GuildService.GradeMaster });
        await RemoveRequestsOfAsync(master.Id);
        guilds.History(guild.Id, GuildService.HistoryCreate, master.Id, master.Name);
        await playData.TrackAsync(null, master.Id, PlayDataEvents.GuildCreated());

        log.LogInformation("guild: {Name} ({Id}) created by {Master}", guild.Name, guild.Id, master.Name);

        return guild;
    }

    /// <summary>Removes every pending invite/application of a character and tells the guild managers.</summary>
    public async Task RemoveRequestsOfAsync(long characterId)
    {
        var requests = await db.Set<GuildJoinRequest>()
            .Where(request => request.CharacterId == characterId)
            .ToListAsync();
        db.Set<GuildJoinRequest>().RemoveRange(requests);

        foreach (var request in requests)
        {
            if (request.Kind == GuildJoinRequestKind.Applicant)
            {
                await guilds.BroadcastToManagersAsync(
                    request.GuildId,
                    "Can_Member",
                    PacketType.GameClientGuildMemberJoinApplicantDelNotify,
                    new GAME_CLIENT_GUILD_MEMBER_JOIN_APPLICANT_DEL_NOTIFY { DelUserUid = (ulong)characterId });
            }
            else
            {
                await guilds.BroadcastToManagersAsync(
                    request.GuildId,
                    "Can_Member",
                    PacketType.GameClientGuildMemberJoinInviteDelNotify,
                    new GAME_CLIENT_GUILD_MEMBER_JOIN_INVITE_DEL_NOTIFY { DelUserUid = (ulong)characterId });
            }
        }
    }

    /// <summary>Adds a character to a guild (after accept / free join) and notifies everyone involved. Call SaveAsync after.</summary>
    public async Task<PacketError> JoinAsync(Guild guild, Character character)
    {
        if (await guilds.MemberAsync(character.Id) is not null)
        {
            return PacketError.GuildTargetAlreadyHasGuild;
        }

        // Clans are per world.
        if (guild.WorldId != 0 && character.WorldId != guild.WorldId)
        {
            return PacketError.GuildNotExistGuild;
        }

        if (await guilds.MemberCountAsync(guild.Id) >= guilds.MaxMembers(guild.Level))
        {
            return PacketError.GuildMemberCountIsFull;
        }

        var joined = new GuildMember { CharacterId = character.Id, GuildId = guild.Id, Grade = GuildService.GradeMember };
        db.Set<GuildMember>().Add(joined);
        await RemoveRequestsOfAsync(character.Id);
        guilds.History(guild.Id, GuildService.HistoryJoin, character.Id, character.Name);
        await playData.TrackAsync(null, character.Id, PlayDataEvents.GuildJoined());
        await db.SaveChangesAsync();

        await NotifyJoinAsync(guild, joined, character);

        // "Join Clan Approval" notice.
        await SystemMailAsync(character.Id, "Mail_GUILD_Join");

        return PacketError.None;
    }

    /// <summary>Removes a member (leave / kick). Call SaveAsync after.</summary>
    public async Task RemoveMemberAsync(Guild guild, GuildMember member, bool kicked, string name)
    {
        db.Set<GuildMember>().Remove(member);

        var partners = await db.Set<GuildMember>()
            .Where(other => other.GuildId == guild.Id && other.PartnerMemberId == member.CharacterId)
            .ToListAsync();
        foreach (var partner in partners)
        {
            partner.PartnerMemberId = 0;
        }

        db.Set<GuildGift>().RemoveRange(db.Set<GuildGift>().Where(gift => gift.CharacterId == member.CharacterId));
        guilds.History(
            guild.Id,
            kicked ? GuildService.HistoryKick : GuildService.HistoryLeave,
            member.CharacterId,
            name);
        await db.SaveChangesAsync();

        if (kicked)
        {
            await guilds.SendAsync(
                member.CharacterId,
                PacketType.WorldClientGuildMemberKickNotifyToTarget,
                new WORLD_CLIENT_GUILD_MEMBER_KICK_NOTIFY_TO_TARGET());
        }

        await SystemMailAsync(member.CharacterId, kicked ? "Mail_GUILD_Deport" : "Mail_GUILD_Leave");

        await fieldIdentity.GuildLeftAsync(member.CharacterId);
        await guilds.BroadcastAsync(
            guild.Id,
            PacketType.GameClientGuildMemberLeaveFieldBroadcast,
            new GAME_CLIENT_GUILD_MEMBER_LEAVE_FIELD_BROADCAST { Uid = (ulong)member.CharacterId });

        // the remaining members' member lists lose it
        var removed = new WORLD_CLIENT_GUILD_MEMBER_DEL
        {
            DelUid = (ulong)member.CharacterId,
            MemberCount = (uint)await guilds.MemberCountAsync(guild.Id),
            DelUserName = name,
            IsLeave = !kicked,
        };
        await guilds.BroadcastAsync(guild.Id, PacketType.WorldClientGuildMemberDel, removed);
    }

    /// <summary>Disbands a guild and removes all guild-owned rows.</summary>
    public async Task DeleteAsync(Guild guild)
    {
        var members = await guilds.MembersAsync(guild.Id);
        db.Set<GuildMember>().RemoveRange(members);
        RemoveGuildRows(guild.Id);
        db.Set<Guild>().Remove(guild);
        await db.SaveChangesAsync();

        foreach (var member in members)
        {
            if (member.CharacterId != guild.MasterId)
            {
                await guilds.SendAsync(member.CharacterId, PacketType.WorldClientGuildDelete, new WORLD_CLIENT_GUILD_DELETE());
            }

            await fieldIdentity.GuildLeftAsync(member.CharacterId);
        }

        log.LogInformation("guild: {Name} ({Id}) disbanded", guild.Name, guild.Id);
    }

    private async Task NotifyJoinAsync(Guild guild, GuildMember joined, Character character)
    {
        // the other members' member lists gain the newcomer
        var added = new WORLD_CLIENT_GUILD_MEMBER_ADD
        {
            Member = views.MemberInfo(joined, character),
            MemberCount = (uint)await guilds.MemberCountAsync(guild.Id),
        };
        await guilds.BroadcastAsync(guild.Id, PacketType.WorldClientGuildMemberAdd, added, except: character.Id);

        var agreeNotify = new WORLD_CLIENT_GUILD_MEMBER_INVITE_AGREE_NOTIFY_TO_MEMBER
        {
            GuildUid = (ulong)guild.Id,
            TargetUserUid = (ulong)character.Id,
            Agree = true,
        };
        await guilds.BroadcastAsync(
            guild.Id,
            PacketType.WorldClientGuildMemberInviteAgreeNotifyToMember,
            agreeNotify,
            except: character.Id);

        await guilds.SendAsync(
            character.Id,
            PacketType.GameClientGuildMemberJoinNotifyToTarget,
            new GAME_CLIENT_GUILD_MEMBER_JOIN_NOTIFY_TO_TARGET());
        await guilds.SendAsync(character.Id, PacketType.WorldClientGuildMyGuildInfo, await views.InfoAsync(guild));

        await fieldIdentity.GuildJoinedAsync(character.Id, guild);
    }

    /// <summary>Notice mail named by a SYSTEM_DATA column (MAIL_PRESET id); failures never block the guild action.</summary>
    private async Task SystemMailAsync(long characterId, string systemColumn)
    {
        var preset = data.Table("SYSTEM_DATA").Rows.FirstOrDefault()?.Int(systemColumn) ?? 0;
        if (preset <= 0)
        {
            return;
        }

        try
        {
            await mail.SendPresetAsync(characterId, preset);
        }
        catch (Exception error)
        {
            log.LogWarning(error, "guild: notice mail {Preset} to {Cid} failed", preset, characterId);
        }
    }

    private void RemoveGuildRows(long guildId)
    {
        db.Set<GuildJoinRequest>().RemoveRange(db.Set<GuildJoinRequest>().Where(row => row.GuildId == guildId));
        db.Set<GuildCurrency>().RemoveRange(db.Set<GuildCurrency>().Where(row => row.GuildId == guildId));
        db.Set<GuildGradeName>().RemoveRange(db.Set<GuildGradeName>().Where(row => row.GuildId == guildId));
        db.Set<GuildOption>().RemoveRange(db.Set<GuildOption>().Where(row => row.GuildId == guildId));
        db.Set<GuildDevelop>().RemoveRange(db.Set<GuildDevelop>().Where(row => row.GuildId == guildId));
        db.Set<GuildRelation>().RemoveRange(
            db.Set<GuildRelation>().Where(row => row.GuildId == guildId || row.TargetGuildId == guildId));
        db.Set<GuildHistory>().RemoveRange(db.Set<GuildHistory>().Where(row => row.GuildId == guildId));
        db.Set<GuildDonationLog>().RemoveRange(db.Set<GuildDonationLog>().Where(row => row.GuildId == guildId));
        db.Set<GuildWanted>().RemoveRange(db.Set<GuildWanted>().Where(row => row.GuildId == guildId));
        db.Set<GuildGift>().RemoveRange(db.Set<GuildGift>().Where(row => row.GuildId == guildId));
        db.Set<GuildTranslation>().RemoveRange(db.Set<GuildTranslation>().Where(row => row.GuildId == guildId));
        db.Set<GuildTournamentEntry>().RemoveRange(db.Set<GuildTournamentEntry>().Where(row => row.GuildId == guildId));
    }
}
