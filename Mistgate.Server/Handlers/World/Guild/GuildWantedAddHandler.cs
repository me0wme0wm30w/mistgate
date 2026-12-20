using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Guilds;
using Mistgate.Game.Guilds;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Guild;

/// <summary>
/// CLIENT_WORLD_GUILD_WANTED_ADD -> WORLD_CLIENT_GUILD_WANTED_ADD. Put a bounty on a player (GUILD_WANTED cost from
/// guild funds).
/// </summary>
[Packet(PacketType.ClientWorldGuildWantedAdd)]
public sealed class GuildWantedAddHandler(GuildService guilds, GuildDiplomacyService diplomacy)
    : PacketHandler<CLIENT_WORLD_GUILD_WANTED_ADD>
{
    private const int DefaultMaxActiveBounties = 2;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_WANTED_ADD req)
    {
        var response = new WORLD_CLIENT_GUILD_WANTED_ADD
        {
            TargetUserUid = req.TargetUserUid,
            WantedGrade = req.WantedGrade,
            KillCountLimit = req.KillCountLimit,
        };
        response.Result = await Add(ctx, req);

        await ctx.SendAsync(PacketType.WorldClientGuildWantedAdd, response);
    }

    private async Task<int> Add(PacketContext ctx, CLIENT_WORLD_GUILD_WANTED_ADD req)
    {
        var targetId = (long)req.TargetUserUid;

        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var me))
        {
            return GuildService.ErrorCode(PacketError.GuildNotMember);
        }

        if (!guilds.Can(me, "Can_War"))
        {
            return GuildService.ErrorCode(PacketError.GuildNotAuthority);
        }

        var error = await ValidateTargetAsync(guild.Id, targetId);
        if (error != PacketError.None)
        {
            return GuildService.ErrorCode(error);
        }

        if (guilds.Data.Table("GUILD_WANTED").Find("WantedGrade", req.WantedGrade) is not { } wantedRow)
        {
            return GuildService.ErrorCode(PacketError.GuildWrongData);
        }

        error = await CheckSlotsAndPayAsync(guild.Id, targetId, wantedRow);
        if (error != PacketError.None)
        {
            return GuildService.ErrorCode(error);
        }

        await PostBountyAsync(guild.Id, targetId, req, wantedRow);

        return 0;
    }

    private async Task<PacketError> ValidateTargetAsync(long guildId, long targetId)
    {
        if (await guilds.CharacterAsync(targetId) is null)
        {
            return PacketError.GuildNotExistUser;
        }

        var targetMember = await guilds.MemberAsync(targetId);
        if (targetMember?.GuildId == guildId)
        {
            return PacketError.GuildWantedTargetIsMember;
        }

        if (targetMember is not null && await diplomacy.IsAlliedAsync(guildId, targetMember.GuildId))
        {
            return PacketError.GuildWantedTargetIsAllienceGuild;
        }

        return PacketError.None;
    }

    /// <summary>Drops expired bounties, checks the active ones, then pays from the guild funds.</summary>
    private async Task<PacketError> CheckSlotsAndPayAsync(long guildId, long targetId, CsvRow wantedRow)
    {
        var wantedSet = guilds.Db.Set<GuildWanted>();

        var expired = await wantedSet
            .Where(wanted => wanted.GuildId == guildId && wanted.EndAt < DateTime.UtcNow)
            .ToListAsync();
        wantedSet.RemoveRange(expired);

        var alreadyWanted = await wantedSet.AnyAsync(wanted =>
            wanted.GuildId == guildId
            && wanted.TargetCharacterId == targetId
            && wanted.EndAt >= DateTime.UtcNow);
        if (alreadyWanted)
        {
            return PacketError.GuildWantedAlreadyExist;
        }

        var activeCount = await wantedSet
            .CountAsync(wanted => wanted.GuildId == guildId && wanted.EndAt >= DateTime.UtcNow);
        if (activeCount >= guilds.Info("GuildWantedCount", DefaultMaxActiveBounties))
        {
            return PacketError.GuildWantedMaxCount;
        }

        var cost = -wantedRow.Long("GuildMoneyValue");
        if (await guilds.AddCurrencyAsync(guildId, wantedRow.Int("GuildMoneyId"), cost) is null)
        {
            return PacketError.GuildNotEnoughCost;
        }

        return PacketError.None;
    }

    private async Task PostBountyAsync(long guildId, long targetId, CLIENT_WORLD_GUILD_WANTED_ADD req, CsvRow wantedRow)
    {
        var minimumKills = Math.Max(1, wantedRow.Int("KillCountLimit"));
        var maximumKills = Math.Max(minimumKills, wantedRow.Int("KillCountLimit2"));
        var killCountLimit = Math.Clamp(req.KillCountLimit, minimumKills, maximumKills);
        var durationMinutes = Math.Max(1, wantedRow.Int("Time"));

        guilds.Db.Set<GuildWanted>().Add(new GuildWanted
        {
            GuildId = guildId,
            TargetCharacterId = targetId,
            Grade = (int)req.WantedGrade,
            KillCountLimit = killCountLimit,
            EndAt = DateTime.UtcNow.AddMinutes(durationMinutes),
        });
        await guilds.SaveAsync();

        var broadcast = new GAME_CLIENT_GUILD_WANTED_ADD_BROADCAST { TargetUserUid = (ulong)targetId };
        await guilds.BroadcastAsync(guildId, PacketType.GameClientGuildWantedAddBroadcast, broadcast);
    }
}
