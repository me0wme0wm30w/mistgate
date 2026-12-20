using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.GuildMember;

/// <summary>
/// CLIENT_WORLD_GUILD_MEMBER_POSITION_SET (60334) -> no client reply (WORLD_CLIENT_GUILD_MEMBER_POSITION_SET is not
/// client-receivable). The master assigns a dominion position number (GUILD_POSITION.Number) to a member; one member
/// per position.
/// </summary>
[Packet(PacketType.ClientWorldGuildMemberPositionSet)]
public sealed class GuildMemberPositionSetHandler(GuildService guilds)
    : PacketHandler<CLIENT_WORLD_GUILD_MEMBER_POSITION_SET>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_MEMBER_POSITION_SET req)
    {
        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var member)) return;
        if (member.Grade != GuildService.GradeMaster) return;

        var target = await guilds.MemberAsync((long)req.TargetMemberUid);
        if (target is null || target.GuildId != guild.Id) return;

        var position = (int)req.TargetPositionNum;
        if (position != 0)
        {
            var guildMembers = await guilds.MembersAsync(guild.Id);
            var previousHolders = guildMembers
                .Where(other => other.PositionNum == position && other.CharacterId != target.CharacterId);

            foreach (var holder in previousHolders)
            {
                holder.PositionNum = 0;
            }
        }

        target.PositionNum = position;
        await guilds.SaveAsync();
    }
}
