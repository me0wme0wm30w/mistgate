using Mistgate.Game;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.GuildExpedition;

/// <summary>
/// CLIENT_WORLD_GUILD_EXPEDITION_DETAIL (60370) -> WORLD_CLIENT_GUILD_EXPEDITION_DETAIL. Open state / remaining time of
/// one expedition.
/// </summary>
[Packet(PacketType.ClientWorldGuildExpeditionDetail)]
public sealed class GuildExpeditionDetailHandler(GuildService guilds, GuildExpeditionService expeditions)
    : PacketHandler<CLIENT_WORLD_GUILD_EXPEDITION_DETAIL>
{
    private const int ActiveEventState = 1;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_EXPEDITION_DETAIL req)
    {
        var expeditionId = (int)req.GuildExpedissionId;
        var row = expeditions.Expedition(expeditionId);

        var reply = new WORLD_CLIENT_GUILD_EXPEDITION_DETAIL
        {
            GuildExpedissionId = req.GuildExpedissionId,
            MaxUserCount = row?.Int("PCNum") ?? 0,
            ContributeReward = row?.Int("ContributeRewardCnt") ?? 0,
        };

        var mine = await guilds.MineAsync(ctx.Session.CharacterId);
        if (mine is (var guild, _) && GuildExpeditionService.Active(guild, expeditionId))
        {
            reply.EventState = ActiveEventState;
            reply.RemainingTime = guild.ActiveExpeditionEndAt - UnixTime.Now;
            reply.SummonCount = 1;
        }

        await ctx.SendAsync(PacketType.WorldClientGuildExpeditionDetail, reply);
    }
}
