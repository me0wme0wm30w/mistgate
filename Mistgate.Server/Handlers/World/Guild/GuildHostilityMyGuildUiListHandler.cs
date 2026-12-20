using Mistgate.Domain.Guilds;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Guild;

/// <summary>
/// CLIENT_WORLD_GUILD_HOSTILITY_MY_GUILD_UI_LIST -> WORLD_CLIENT_GUILD_HOSTILITY_MY_GUILD_UI_LIST. Hostilities we
/// declared and received.
/// </summary>
[Packet(PacketType.ClientWorldGuildHostilityMyGuildUiList)]
public sealed class GuildHostilityMyGuildUiListHandler(GuildService guilds, GuildDiplomacyService diplomacy)
    : PacketHandler<CLIENT_WORLD_GUILD_HOSTILITY_MY_GUILD_UI_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_HOSTILITY_MY_GUILD_UI_LIST req)
    {
        var response = new WORLD_CLIENT_GUILD_HOSTILITY_MY_GUILD_UI_LIST();

        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, _))
        {
            response.Result = GuildService.ErrorCode(PacketError.GuildNotMember);
        }
        else
        {
            response.DeclareMaxCount = (uint)guilds.MaxDeclaration(guild.Level);
            await AddHostilitiesAsync(guild.Id, response);
            await guilds.SaveAsync();
        }

        await ctx.SendAsync(PacketType.WorldClientGuildHostilityMyGuildUiList, response);
    }

    private async Task AddHostilitiesAsync(long guildId, WORLD_CLIENT_GUILD_HOSTILITY_MY_GUILD_UI_LIST response)
    {
        var declared = (await diplomacy.FromAsync(guildId, GuildRelationKind.Hostility))
            .Select(relation => (relation, otherId: relation.TargetGuildId, isMine: true));
        var received = (await diplomacy.ToAsync(guildId, GuildRelationKind.Hostility))
            .Select(relation => (relation, otherId: relation.GuildId, isMine: false));

        foreach (var (relation, otherId, isMine) in declared.Concat(received))
        {
            // Expired declarations are cleaned up as they are seen.
            if (relation.ExpiresAt is { } expiresAt && expiresAt < DateTime.UtcNow)
            {
                diplomacy.Remove(relation);
                continue;
            }

            if (await guilds.FindAsync(otherId) is not { } other) continue;

            response.HostilityList.Add(await ToUiInfoAsync(relation, other, isMine));
        }
    }

    private async Task<_my_guild_hostility_ui_info> ToUiInfoAsync(
        GuildRelation relation,
        Domain.Guilds.Guild other,
        bool isMine)
    {
        return new _my_guild_hostility_ui_info
        {
            NameUiInfo = GuildService.NameUi(other),
            MasterName = other.MasterName,
            Level = (uint)other.Level,
            MemberCount = (uint)await guilds.MemberCountAsync(other.Id),
            MaxMemberCount = (uint)guilds.MaxMembers(other.Level),
            CombatPoint = await guilds.TotalCombatPointAsync(other.Id),
            RemainHostilityTime = GuildDiplomacyService.RemainSeconds(relation),
            GuildRank = (uint)await guilds.RankAsync(other),
            IsMyDeclear = isMine,
            WorldId = other.WorldId,
        };
    }
}
