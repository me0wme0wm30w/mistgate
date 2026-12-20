using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Guild;

/// <summary>
/// CLIENT_WORLD_GUILD_MY_APPLICANT_LIST -> no client reply exists (the answer is a server-to-server packet).
/// The client shows its applications through the sort list counters / other-guild UI flags, so this just drops
/// applications whose guild no longer exists, keeping those views consistent.
/// </summary>
[Packet(PacketType.ClientWorldGuildMyApplicantList)]
public sealed class GuildMyApplicantListHandler(GuildMemberService members)
    : PacketHandler<CLIENT_WORLD_GUILD_MY_APPLICANT_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_MY_APPLICANT_LIST req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        await members.PruneRequestsAsync(characterId);
    }
}
