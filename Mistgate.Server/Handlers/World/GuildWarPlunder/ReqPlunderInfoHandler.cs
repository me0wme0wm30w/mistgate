using Mistgate.Game.GuildWars;
using Mistgate.Game.GuildWars.Plunder;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.GuildWarPlunder;

/// <summary>
/// CLIENT_WORLD_REQ_PLUNDER_INFO {plunder_tid} -> WORLD_CLIENT_ACK_PLUNDER_INFO: status, defender (Defender_DominionId
/// owner), darksteel taken by all attackers and by the requester's own guild, run time.
/// </summary>
[Packet(PacketType.ClientWorldReqPlunderInfo)]
public sealed class ReqPlunderInfoHandler(PlunderWarService plunder, GuildWarRegistry registry, GuildService guilds)
    : PacketHandler<CLIENT_WORLD_REQ_PLUNDER_INFO>
{
    private const uint ChannelClosed = 0;
    private const uint ChannelOpen = 1;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_REQ_PLUNDER_INFO req)
    {
        var battle = registry.BattlesOf(GuildWarKind.Plunder, req.PlunderTid).FirstOrDefault();
        var plundered = battle is null ? 0 : PlunderWarService.PlunderedOf(battle);
        var plunderedByMyGuild = battle is null ? 0 : await PlunderedByRequesterAsync(ctx, battle);

        var reply = new WORLD_CLIENT_ACK_PLUNDER_INFO
        {
            PlunderInfo = await plunder.InfoAsync(req.PlunderTid),
            PlunderRunTimeMinute = plunder.Row(req.PlunderTid)?.Int("RunTime_Minute") ?? 0,
            ChannelState = battle is null ? ChannelClosed : ChannelOpen,
            BlackIronPlunderTotalCount = plundered,
            BlackIronPlunderCount = plunderedByMyGuild,
        };

        await ctx.SendAsync(PacketType.WorldClientAckPlunderInfo, reply);
    }

    /// <summary>Darksteel the requester's guild has taken in this plunder (0 without a guild or for the defender).</summary>
    private async Task<long> PlunderedByRequesterAsync(PacketContext ctx, GuildWarBattle battle)
    {
        if (ctx.Session.CharacterId is not { } characterId
            || await guilds.MemberAsync(characterId) is not { } member)
        {
            return 0;
        }

        return battle.GuildScore.GetValueOrDefault(member.GuildId);
    }
}
